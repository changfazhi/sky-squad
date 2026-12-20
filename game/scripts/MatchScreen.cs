using System.Globalization;
using Godot;
using SkySquad.Core.Caster;
using SkySquad.Core.Models;
using Side = SkySquad.Core.Models.Side;
using SkySquad.Core.Run;
using SkySquad.Core.Sim;
using SkySquad.Game.Audio;
using SkySquad.Game.Battle;

namespace SkySquad.Game;

/// <summary>
/// Plays the pending match: the sim runs ahead in Core and this screen replays its event log over time
/// (pacing.json minutesPerSecond), with live kills, gold and minute, an event ticker, and a shotcall prompt
/// with two big buttons, the "read" (gold lead, objective, comp curves) and a countdown. A timeout answers with the
/// prompt's TimeoutOption. Boss matches open on the trash-talk tweet prompt instead of the intro banner.
/// Caster lines come from data/caster.json (<see cref="CasterLines"/>).
/// Phase 5 layout: the pixel <see cref="BattleStage"/> fills the top 1920×720 (it animates each event as it is shown),
/// the caster line sits on top of it, and the bottom third holds the scoreboard and five <see cref="PlayerPanel"/>s.
/// A good call fires the <see cref="SkyBurstCutIn"/>. None of it changes playback timing.
/// </summary>
public partial class MatchScreen : Screen
{
    private enum Step { BossIntro, Intro, Tweet, Playing, Shotcall, Chance, Smite, Minigame, Outro, Done }

    /// <summary>After a Sky Burst the next events wait this long (the clock keeps running), so the call's fight plays after the cut-in.</summary>
    private const double BurstHold = 0.55;
    private const string PizzaSkin = "pizza-delivery";

    private MatchSim _sim = null!;
    private MatchSetup _setup = null!;
    private readonly Queue<MatchEvent> _queue = new();
    private readonly int[] _kills = new int[2];
    private Step _step = Step.Intro;
    private double _minute;
    private double _stepStarted;
    private Func<ShotcallPrompt, ShotcallOption>? _botCaller;
    private Func<ShotcallPrompt, bool>? _botSmiter;
    private Control? _smiteOverlay;
    private SmiteRing? _ring;
    private double _smiteResultAt = -1;
    // OUTPLAY / SKILLSHOT (Phase 6b).
    private Func<MinigamePrompt, bool>? _botPlayer;
    private MinigamePrompt? _game;
    private Control? _gameOverlay;
    private ProgressBar? _gameBar;
    private double _gameTimer;
    private readonly List<(PanelContainer Cap, Label Key)> _keycaps = [];
    private int _typed, _botFailAt;
    private bool? _gameResult, _botGameResult;
    private double _gameResultAt;
    private SkillshotArena? _arena;
    private Control? _keyButtons;
    private bool _callTimedOut;
    private CasterLines _caster = null!;
    private int _shownEvents, _enqueued;
    private double _holdUntil;
    private ShotcallPrompt? _lastPrompt;
    /// <summary>Legends who have had their LEGEND BURST this match (once each), and when the last cut-in played.</summary>
    private readonly HashSet<string> _legendBursts = [];
    private double _lastCutIn = -10;

    private BattleStage _stage = null!;
    private Venue _venue;
    private SkyBurstCutIn _burst = null!;
    private readonly Dictionary<string, PlayerPanel> _panels = new();
    private Label _casterLine = null!;
    private Label _blueKills = null!, _redKills = null!, _clock = null!, _gold = null!;
    private ProgressBar _goldBar = null!;
    private Control _banner = null!;
    private Label _bannerText = null!, _bannerSub = null!;
    private Control _callOverlay = null!;
    private Label _callQuestion = null!, _callTimer = null!;
    private Button _optionA = null!, _optionB = null!;
    private Label _callRead = null!, _callHint = null!;
    private Control _tweetOverlay = null!;
    private Control? _bossOverlay;
    private Step _afterBoss;
    private Label _tweetTimer = null!;
    private int _lastTick = -1;
    /// <summary>Playback speed in game minutes per second: pacing.json times the stage's playbackSpeed (fast early games, slower finals).</summary>
    private double _minutesPerSecond;

    public override void Enter()
    {
        var run = Flow.Run!;
        _setup = run.PendingMatch!;
        _sim = new MatchSim(_setup, Flow.Data);
        _botCaller = RunBot.Caller(Flow.BotPolicy, _setup.Seed);
        _botSmiter = RunBot.Smiter(Flow.BotPolicy, _setup.Seed, _setup.MinigameDifficulty);
        _botPlayer = RunBot.Player(Flow.BotPolicy, _setup.Seed);
        _caster = new CasterLines(Flow.Data);
        var stage = Flow.Engine.StageOf(run);
        _minutesPerSecond = BoothTime.MinutesPerSecond(Flow.Pacing, stage);

        bool pizza = run.Unlocks.Contains(PizzaSkin) || Flow.Profiles.Get(run.Username).Cosmetics.Contains(PizzaSkin);

        // Top two-thirds: the pixel battle stage.
        _venue = Backdrop.VenueFor(stage.Id);
        // A crowd from National Finals on, louder at bigger venues (Phase 6b).
        int nationals = Flow.Engine.Stages.ToList().FindIndex(s => s.Id == "nationals");
        Flow.Sound.SetCrowd(nationals >= 0 && run.StageIndex >= nationals ? _venue switch { Venue.WorldStage => 3, Venue.Arena => 2, _ => 1 } : 0);
        _stage = new BattleStage(_setup, Flow.Data, _venue, pizza);
        _stage.SetAnchorsPreset(LayoutPreset.TopWide);
        _stage.OffsetBottom = BattleStage.CanvasH * BattleStage.PixelScale;
        AddChild(_stage);

        // Over the stage: stage line (top left) and the caster line.
        var top = UiStyle.Column(8);
        top.SetAnchorsPreset(LayoutPreset.TopWide);
        top.OffsetLeft = 24;
        top.OffsetRight = -24;
        top.OffsetTop = 16;
        top.MouseFilter = MouseFilterEnum.Ignore;
        AddChild(top);
        string series = run.Series!.BestOf > 1 && !stage.SeriesAsOneMatch ? $"   Game {run.Series.GameIndex + 1}   ({run.Series.Wins}-{run.Series.Losses})" : "";
        var info = UiStyle.PanelBox(new Color(0.03f, 0.05f, 0.12f, 0.78f), UiStyle.PanelLight, 3);
        info.SizeFlagsHorizontal = SizeFlags.ShrinkBegin;
        info.AddChild(UiStyle.Label($"GAME {UiStyle.GameNumber(run)}   |   {stage.Name}   {UiStyle.Format(stage)}{series}   |   {UiStyle.Stakes(stage, run.Lives)}", UiStyle.Small, UiStyle.Text));
        top.AddChild(info);
        if (_setup.PrepEdge > 0)
            top.AddChild(UiStyle.Label($"VOD REVIEW: squad prepared (+{_setup.PrepEdge:0} power this match)", UiStyle.Body, UiStyle.Call, HorizontalAlignment.Left));
        if (_setup.AutoGoodCalls)
            top.AddChild(UiStyle.Label("THE SHOTCALLER CALLED IT: every call this match lands", UiStyle.Body, UiStyle.Gold, HorizontalAlignment.Left));
        _casterLine = UiStyle.Label("", UiStyle.Body + 4, UiStyle.Text);
        _casterLine.AddThemeConstantOverride("outline_size", 10);
        _casterLine.AddThemeColorOverride("font_outline_color", new Color("07080f"));
        _casterLine.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        _casterLine.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        top.AddChild(_casterLine);

        // Bottom third: scoreboard in the centre, then the five Cloud9 player panels.
        var bottomBg = new ColorRect { Color = UiStyle.Background, MouseFilter = MouseFilterEnum.Ignore };
        bottomBg.SetAnchorsPreset(LayoutPreset.BottomWide);
        bottomBg.OffsetTop = -(1080 - BattleStage.CanvasH * BattleStage.PixelScale);
        AddChild(bottomBg);
        var bottom = UiStyle.Column(10);
        bottom.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        bottom.OffsetLeft = 20;
        bottom.OffsetRight = -20;
        bottom.OffsetTop = 0;
        bottom.OffsetBottom = -14;
        bottomBg.AddChild(bottom);

        var score = UiStyle.Row(28);
        score.AddChild(Fixed(UiStyle.Label(_setup.Blue.Name.ToUpperInvariant(), UiStyle.Big, UiStyle.Cloud9, HorizontalAlignment.Right), 560));
        _blueKills = UiStyle.Label("0", UiStyle.Huge - 20, UiStyle.Cloud9);
        score.AddChild(Fixed(_blueKills, 120));
        var mid = UiStyle.Column(2, BoxContainer.AlignmentMode.Center);
        _clock = UiStyle.Label("0'", UiStyle.Big, UiStyle.Text);
        mid.AddChild(_clock);
        _goldBar = new ProgressBar { MinValue = 0, MaxValue = 1, Value = 0.5, ShowPercentage = false, CustomMinimumSize = new Vector2(380, 22) };
        _goldBar.AddThemeStyleboxOverride("background", UiStyle.PixelBox(UiStyle.Rival.Darkened(0.2f), UiStyle.PanelLight, 3, padding: 0, shadow: false));
        _goldBar.AddThemeStyleboxOverride("fill", UiStyle.PixelBox(UiStyle.Cloud9, UiStyle.Cloud9.Lightened(0.3f), 0, padding: 0, shadow: false));
        mid.AddChild(_goldBar);
        _gold = UiStyle.Label("Gold even", UiStyle.Small, UiStyle.Gold);
        mid.AddChild(_gold);
        score.AddChild(Fixed(mid, 400));
        _redKills = UiStyle.Label("0", UiStyle.Huge - 20, UiStyle.Rival);
        score.AddChild(Fixed(_redKills, 120));
        score.AddChild(Fixed(UiStyle.Label(_setup.Red.Name.ToUpperInvariant(), UiStyle.Big, UiStyle.Rival, HorizontalAlignment.Left), 560));
        bottom.AddChild(score);

        var panels = UiStyle.Row(14, BoxContainer.AlignmentMode.Begin);
        panels.SizeFlagsVertical = SizeFlags.ExpandFill;
        bottom.AddChild(panels);
        foreach (var role in Roles.All)
        {
            var player = _setup.Blue[role];
            var hero = _setup.BlueComp[role];
            var portrait = PixelArt.Portrait(hero, PixelArt.Cloud9, player.Handle, pizza && role == Role.Bot);
            var panel = new PlayerPanel(player, hero, portrait, _setup.StartingTilt.GetValueOrDefault(player.Id));
            panels.AddChild(panel);
            _panels[player.Id] = panel;
        }

        _burst = new SkyBurstCutIn { Visible = false };
        AddChild(_burst);

        BuildCallOverlay();
        BuildBanner();
        if (Flow.Engine.CanTweet(run))
        {
            // Boss match: the trash-talk prompt replaces the intro banner (it shows the same matchup).
            Flow.NoteTweetPrompt();
            Flow.Clip("tweet-prompt");
            BuildTweetOverlay(stage);
            _banner.Visible = false;
            Begin(Step.Tweet);
        }
        else
        {
            ShowBanner($"{_setup.Blue.Name.ToUpperInvariant()}  vs  {_setup.Red.Name.ToUpperInvariant()}", stage.Name, UiStyle.Text);
            Begin(Step.Intro);
        }
        if (Flow.Engine.HasBossIntro(run))
        {
            // Grand Final: the boss makes an entrance first (Phase 6b), then the tweet prompt or the banner.
            Flow.NoteBossIntro();
            _afterBoss = _step;
            if (Flow.Engine.CanTweet(run)) _tweetOverlay.Visible = false;
            _banner.Visible = false;
            BuildBossIntro();
            Begin(Step.BossIntro);
        }
        _stage.Intro();
        _sim.Advance();
        PullEvents();
    }

    public override void Tick(double delta)
    {
        switch (_step)
        {
            case Step.BossIntro:
                if (Elapsed - _stepStarted >= Flow.Pacing.BossIntroSeconds) EndBossIntro();
                break;

            case Step.Intro:
                if (Elapsed - _stepStarted >= Flow.Pacing.MatchIntroSeconds)
                {
                    _banner.Visible = false;
                    _step = Step.Playing;
                }
                break;

            case Step.Tweet:
                double tweetLeft = Flow.Pacing.TweetTimer - (Elapsed - _stepStarted);
                _tweetTimer.Text = UiStyle.Seconds(tweetLeft);
                TickSound(tweetLeft);
                if (tweetLeft <= 0) AnswerTweet(post: false); // timeout: stay humble
                break;

            case Step.Playing:
                _minute += delta * _minutesPerSecond;
                while (_queue.Count > 0 && _queue.Peek().Minute <= _minute && Elapsed >= _holdUntil) ShowEvent(_queue.Dequeue());
                if (_queue.Count > 0) break;
                if (_sim.PendingShotcall is { } prompt) OpenCall(prompt);
                else if (_sim.PendingMinigame is { } game)
                    ShowChance(game.Kind == MinigameKind.Outplay ? "CHANCE TO OUTPLAY!" : "SKILLSHOT CHANCE!",
                        game.Kind == MinigameKind.Outplay ? "Get ready on Q  W  E  R..." : "Line up the shot...",
                        icon: null, () => OpenMinigame(game));
                else if (_sim.IsFinished)
                {
                    bool won = _sim.Winner == Side.Blue;
                    ShowBanner(won ? "VICTORY!" : "DEFEAT", won ? "Cloud9 take it!" : "GG. Heads up.", won ? UiStyle.Good : UiStyle.Bad);
                    Begin(Step.Outro);
                }
                break;

            case Step.Shotcall:
                double left = Flow.Pacing.ShotcallTimer - (Elapsed - _stepStarted);
                _callTimer.Text = UiStyle.Seconds(left);
                TickSound(left);
                if (left <= 0) Answer(_sim.PendingShotcall!.TimeoutOption, timedOut: true);
                break;

            case Step.Chance:
                if (Elapsed - _stepStarted >= Flow.Pacing.MinigameIntroSeconds) EndChance();
                break;

            case Step.Smite:
                TickSmite();
                break;

            case Step.Minigame:
                TickMinigame(delta);
                break;

            case Step.Outro:
                if (Elapsed - _stepStarted >= Flow.Pacing.MatchOutroSeconds)
                {
                    _step = Step.Done;
                    Flow.CompleteMatch(_sim.Result);
                }
                break;
        }
    }

    public override void AutoplayTick()
    {
        if (_step == Step.Tweet && Elapsed - _stepStarted >= HumanDelay(Flow.Pacing.TweetTimer))
        {
            if (Flow.BotPolicy.Tweets) AnswerTweet(new RunAdvisor(Flow.Engine).ShouldTweet(Flow.Run!));
            return;
        }
        if (_step == Step.Smite && _ring is { Stopped: false } && Elapsed - _stepStarted >= HumanDelay(Flow.Pacing.SmiteTimer))
        {
            // The bot's timing, seeded like RunBot's, so autoplay plays the same match the balance runner does.
            _ring.StopAs(_botSmiter?.Invoke(_sim.PendingShotcall!) ?? false);
            ResolveSmite();
            return;
        }
        if (_step == Step.Minigame)
        {
            BotMinigame();
            return;
        }
        if (_step != Step.Shotcall || Elapsed - _stepStarted < HumanDelay(Flow.Pacing.ShotcallTimer)) return;
        var prompt = _sim.PendingShotcall!;
        if (_botCaller is null) return; // an idle bot lets the timer run out
        Answer(_botCaller(prompt), timedOut: false);
    }

    private void Begin(Step step)
    {
        _step = step;
        _stepStarted = Elapsed;
        _lastTick = -1;
    }

    /// <summary>A tick on each of a timer's last three seconds.</summary>
    private void TickSound(double left)
    {
        int whole = (int)Math.Ceiling(left);
        if (whole == _lastTick || whole > 3 || whole <= 0) return;
        _lastTick = whole;
        Flow.Sound.Play(Sfx.Tick, whole == 1 ? 1.25f : 1f);
    }

    /// <summary>
    /// Queues every logged event not queued yet. Reads <see cref="MatchSim.Events"/> directly because the call's own
    /// events (ShotcallMade and its fight or trade) are logged by Choose(), before the next Advance().
    /// </summary>
    private void PullEvents()
    {
        while (_enqueued < _sim.Events.Count) _queue.Enqueue(_sim.Events[_enqueued++]);
    }

    private void AnswerTweet(bool post)
    {
        if (_step != Step.Tweet) return;
        Flow.Clip(post ? "tweet-posted" : "tweet-skipped");
        if (post)
        {
            Flow.Update(Flow.Engine.PostTweet(Flow.Run!));
            Flow.Sound.Play(Sfx.Tweet);
        }
        _tweetOverlay.Visible = false;
        Begin(Step.Playing);
        if (post) Say($"Tweet sent: \"{_caster.Tweet(_setup.Red.Name)}\". No pressure.", UiStyle.Gold);
    }

    private void OpenCall(ShotcallPrompt prompt)
    {
        _lastPrompt = prompt;
        _callQuestion.Text = prompt.Question;
        _callRead.Text = prompt.Read;
        _callHint.Text = prompt.Hint + "   No answer = a coin flip!";
        _optionA.Text = prompt.LabelA.ToUpperInvariant();
        _optionB.Text = prompt.LabelB.ToUpperInvariant();
        _callTimer.Text = UiStyle.Seconds(Flow.Pacing.ShotcallTimer);
        _callOverlay.Visible = true;
        Begin(Step.Shotcall);
        Flow.Sound.Play(Sfx.CallOpen);
        Juice.PopIn(_callQuestion, 0.18f);
        Flow.Capture($"shotcall-{_venue}", 0.3);
    }

    private void Answer(ShotcallOption option, bool timedOut)
    {
        if (_step != Step.Shotcall) return;
        _callOverlay.Visible = false;
        if (_sim.PendingShotcall is { SmiteDuel: true } duel && option == ShotcallOption.A)
        {
            _callTimedOut = timedOut;
            ShowChance("CHANCE TO SMITE STEAL!", $"{_setup.Blue[Role.Jungle].Handle} goes for the Leviathan...",
                PixelArt.SmiteIcon(), () => OpenSmite(duel));
            return;
        }
        _sim.Choose(option, timedOut);
        _sim.Advance();
        PullEvents();
        Begin(Step.Playing);
    }

    // ---------------------------------------------------------------- MINI-GAME HEADS-UP

    private ColorRect? _chanceOverlay;
    private Action? _afterChance;

    /// <summary>
    /// A short "CHANCE TO ...!" card before a mini-game (pacing minigameIntroSeconds), so it doesn't start out of
    /// nowhere. The mini-game's own timer only starts when it opens. Pure presentation: no effect on the sim.
    /// </summary>
    private void ShowChance(string title, string subtitle, Texture2D? icon, Action then)
    {
        var overlay = new ColorRect { Color = UiStyle.Overlay };
        overlay.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        overlay.MouseFilter = MouseFilterEnum.Stop;
        var col = UiStyle.Column(18, BoxContainer.AlignmentMode.Center);
        col.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        col.MouseFilter = MouseFilterEnum.Ignore;
        overlay.AddChild(col);
        if (icon is not null)
        {
            var row = UiStyle.Row();
            row.MouseFilter = MouseFilterEnum.Ignore;
            var pic = Icon(icon, 192);
            row.AddChild(pic);
            col.AddChild(row);
            Juice.PopIn(pic, 0.22f);
        }
        var label = UiStyle.Label(title, UiStyle.Huge, UiStyle.Gold);
        label.AddThemeConstantOverride("outline_size", 20);
        label.AddThemeColorOverride("font_outline_color", new Color("07080f"));
        col.AddChild(label);
        col.AddChild(UiStyle.Label(subtitle, UiStyle.Big, UiStyle.Text));
        AddChild(overlay);
        Juice.PopIn(label, 0.2f);
        _chanceOverlay = overlay;
        _afterChance = then;
        _callTimer.Text = "";
        Begin(Step.Chance);
        Flow.Sound.Play(Sfx.CallOpen);
        Flow.Sound.Crowd(Sfx.Roar);
        Flow.Capture($"chance-{_venue}", 0.5);
    }

    private void EndChance()
    {
        _chanceOverlay?.QueueFree();
        _chanceOverlay = null;
        var then = _afterChance;
        _afterChance = null;
        then?.Invoke();
    }

    private static TextureRect Icon(Texture2D texture, float size) => new()
    {
        Texture = texture, TextureFilter = TextureFilterEnum.Nearest, ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
        StretchMode = TextureRect.StretchModeEnum.Scale, CustomMinimumSize = new Vector2(size, size),
        PivotOffset = new Vector2(size / 2, size / 2), MouseFilter = MouseFilterEnum.Ignore,
    };

    // ---------------------------------------------------------------- SMITE DUEL (Phase 6b)

    private void OpenSmite(ShotcallPrompt prompt)
    {
        var jungler = _setup.Blue[Role.Jungle];
        // Narrower segment and a faster needle against better opponents (MinigameRules.Difficulty); a mechanical
        // jungler still widens the segment. Placement varies per duel (cosmetic).
        float size = (float)MinigameRules.SmiteSegmentDegrees(_setup.MinigameDifficulty, jungler.Stats.Mechanics);
        float speed = (float)MinigameRules.SmiteNeedleSpeed(_setup.MinigameDifficulty);
        float start = 60 + PixelArt.Hash($"{_setup.Seed}:{prompt.Index}") % 240;

        var overlay = new ColorRect { Color = UiStyle.Overlay };
        overlay.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        overlay.GuiInput += e =>
        {
            if (e is InputEventMouseButton { Pressed: true } or InputEventScreenTouch { Pressed: true }) Flow.Guard(PressSmite);
        };
        var col = UiStyle.Column(14, BoxContainer.AlignmentMode.Center);
        col.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        col.MouseFilter = MouseFilterEnum.Ignore;
        overlay.AddChild(col);
        var head = UiStyle.Row(24);
        head.MouseFilter = MouseFilterEnum.Ignore;
        head.AddChild(Icon(PixelArt.SmiteIcon(), 112));
        head.AddChild(UiStyle.Label("SMITE DUEL!", UiStyle.Title, UiStyle.Gold));
        col.AddChild(head);
        col.AddChild(UiStyle.Label($"{jungler.Handle} goes for the Leviathan. Stop the needle in the gold zone!", UiStyle.Body, UiStyle.Text));
        _ring = new SmiteRing(start, size, speed);
        var ringRow = UiStyle.Row();
        ringRow.MouseFilter = MouseFilterEnum.Ignore;
        ringRow.AddChild(_ring);
        col.AddChild(ringRow);
        col.AddChild(UiStyle.Label("PRESS SPACE  or  TAP ANYWHERE", UiStyle.Big, UiStyle.Cloud9));
        _callTimer.Text = "";
        AddChild(overlay);
        _smiteOverlay = overlay;
        _smiteResultAt = -1;
        Begin(Step.Smite);
        Flow.Sound.Play(Sfx.Whoosh);
        Flow.Capture($"smite-{_venue}", 0.5);
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (_step == Step.Smite && @event is InputEventKey { Pressed: true, Echo: false, Keycode: Key.Space })
        {
            GetViewport().SetInputAsHandled();
            Flow.Guard(PressSmite);
        }
        if (_step == Step.Minigame && @event is InputEventKey { Pressed: true, Echo: false } key)
        {
            if (_game?.Kind == MinigameKind.Outplay && key.Keycode is Key.Q or Key.W or Key.E or Key.R)
            {
                GetViewport().SetInputAsHandled();
                char k = key.Keycode.ToString()[0];
                Flow.Guard(() => PressKey(k));
            }
            else if (_game?.Kind == MinigameKind.Skillshot && key.Keycode == Key.Space && _arena is not null)
            {
                GetViewport().SetInputAsHandled();
                var at = _arena.GetLocalMousePosition();
                Flow.Guard(() => Cast(at));
            }
        }
    }

    private void PressSmite()
    {
        if (_step != Step.Smite || _ring is null || _ring.Stopped || Flow.BotDriven) return;
        _ring.Stop();
        ResolveSmite();
    }

    /// <summary>Shows the result for a moment, then hands it to the sim (Choose) and plays on.</summary>
    private void ResolveSmite()
    {
        bool hit = _ring!.Hit;
        _smiteResultAt = Elapsed;
        Flow.Clip(hit ? "smite-steal" : "smite-missed");
        Flow.Sound.Play(hit ? Sfx.Kill : Sfx.BadCall, hit ? 0.8f : 1f);
        Flow.Sound.Crowd(hit ? Sfx.Roar : Sfx.Groan);
        var banner = UiStyle.Label(hit ? "SMITE STEAL!" : "SMITE MISSED...", UiStyle.Huge, hit ? UiStyle.Gold : UiStyle.Bad);
        banner.AddThemeConstantOverride("outline_size", 20);
        banner.AddThemeColorOverride("font_outline_color", new Color("07080f"));
        banner.SetAnchorsAndOffsetsPreset(LayoutPreset.TopWide);
        banner.OffsetTop = 380;
        banner.MouseFilter = MouseFilterEnum.Ignore;
        _smiteOverlay!.AddChild(banner);
        Juice.PopIn(banner, 0.2f);
        if (hit)
        {
            var buff = UiStyle.Label("LEVIATHAN BUFF:  EMPOWERED MINIONS  ·  FASTER RECALL  ·  BONUS POWER", UiStyle.Body, UiStyle.Good);
            buff.SetAnchorsAndOffsetsPreset(LayoutPreset.TopWide);
            buff.OffsetTop = 520;
            buff.MouseFilter = MouseFilterEnum.Ignore;
            _smiteOverlay.AddChild(buff);
            _stage.Shake(6f);
        }
    }

    private void TickSmite()
    {
        if (_ring is null) return;
        double left = Flow.Pacing.SmiteTimer - (Elapsed - _stepStarted);
        if (!_ring.Stopped && left <= 0 && !Flow.BotDriven)
        {
            _ring.StopAs(false); // too slow: a miss
            ResolveSmite();
        }
        if (_smiteResultAt >= 0 && Elapsed - _smiteResultAt >= 0.9)
        {
            bool hit = _ring.Hit;
            _smiteOverlay?.QueueFree();
            _smiteOverlay = null;
            _ring = null;
            _smiteResultAt = -1;
            _sim.Choose(ShotcallOption.A, timedOut: _callTimedOut, smiteHit: hit);
            _sim.Advance();
            PullEvents();
            Begin(Step.Playing);
        }
    }

    // ---------------------------------------------------------------- OUTPLAY / SKILLSHOT (Phase 6b)

    /// <summary>
    /// Opens the paused mini-game. OUTPLAY: type the Q/W/E/R combo before the bar drains (a wrong key loses the duel).
    /// SKILLSHOT: one cast at a dodging target. Harder against better opponents (<see cref="MinigameRules"/>).
    /// In autoplay and demos the bot's result is drawn here, once per mini-game in log order, like RunBot does.
    /// </summary>
    private void OpenMinigame(MinigamePrompt game)
    {
        _game = game;
        _typed = 0;
        _gameResult = null;
        _gameResultAt = -1;
        _keycaps.Clear();
        _gameTimer = MinigameRules.TimerSeconds(Flow.Pacing, game.Kind, game.Difficulty);
        _botGameResult = Flow.BotDriven ? _botPlayer?.Invoke(game) ?? false : null;
        _botFailAt = (int)(PixelArt.Hash($"{_setup.Seed}:mg{game.Index}") % (uint)Math.Max(1, game.Combo.Length));
        var us = _setup.CallingSide;
        var ours = _setup.FindPlayer(game.PlayerId)!;
        var theirs = _setup.FindPlayer(game.OpponentId)!;
        var ourHero = _setup.CompOf(us)[ours.Role];
        var theirHero = _setup.CompOf(us.Opponent())[theirs.Role];
        var theirTeam = PixelArt.Rival(_setup.TeamOf(us.Opponent()).Name);
        bool pizza = _stage.HasPizza && ours.Role == Role.Bot;

        var overlay = new ColorRect { Color = UiStyle.Overlay };
        overlay.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        AddChild(overlay);
        _gameOverlay = overlay;
        bool outplay = game.Kind == MinigameKind.Outplay;
        var col = UiStyle.Column(outplay ? 26 : 12, BoxContainer.AlignmentMode.Center);
        col.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        col.MouseFilter = MouseFilterEnum.Ignore;
        overlay.AddChild(col);
        var title = UiStyle.Label(outplay ? "OUTPLAY!" : "SKILLSHOT!", UiStyle.Title, UiStyle.Gold);
        col.AddChild(title);
        Juice.PopIn(title, 0.18f);

        _gameBar = new ProgressBar { MinValue = 0, MaxValue = 1, Value = 1, ShowPercentage = false, CustomMinimumSize = new Vector2(1100, 26) };
        _gameBar.AddThemeStyleboxOverride("background", UiStyle.PixelBox(UiStyle.Panel, UiStyle.PanelLight, 3, padding: 0, shadow: false));
        _gameBar.AddThemeStyleboxOverride("fill", UiStyle.PixelBox(UiStyle.Gold, UiStyle.Gold.Lightened(0.3f), 0, padding: 0, shadow: false));
        var barRow = UiStyle.Row();
        barRow.MouseFilter = MouseFilterEnum.Ignore;
        barRow.AddChild(_gameBar);

        if (outplay)
        {
            // The duel: both laners' portraits, the combo as big keycaps, and four touch buttons.
            var duel = UiStyle.Row(40);
            duel.MouseFilter = MouseFilterEnum.Ignore;
            duel.AddChild(Face(PixelArt.Portrait(ourHero, PixelArt.Cloud9, ours.Handle, pizza), flip: false));
            duel.AddChild(UiStyle.Label($"{ours.Handle}  vs  {theirs.Handle}", UiStyle.Big, UiStyle.Text));
            duel.AddChild(Face(PixelArt.Portrait(theirHero, theirTeam, theirs.Handle), flip: true));
            col.AddChild(duel);
            var caps = UiStyle.Row(18);
            caps.MouseFilter = MouseFilterEnum.Ignore;
            foreach (char k in game.Combo)
            {
                var cap = UiStyle.PanelBox(UiStyle.PanelLight, UiStyle.Dim, 4);
                cap.CustomMinimumSize = new Vector2(124, 124);
                cap.MouseFilter = MouseFilterEnum.Ignore;
                var key = UiStyle.Label(k.ToString(), UiStyle.Title, UiStyle.Text);
                key.VerticalAlignment = VerticalAlignment.Center;
                cap.AddChild(key);
                caps.AddChild(cap);
                _keycaps.Add((cap, key));
            }
            col.AddChild(caps);
            col.AddChild(barRow);
            col.AddChild(UiStyle.Label("TYPE THE COMBO:  Q W E R keys  or  tap the buttons.  One wrong key loses the duel!", UiStyle.Body, UiStyle.Cloud9));
            var buttons = UiStyle.Row(36);
            foreach (char k in "QWER")
            {
                var b = UiStyle.Button(k.ToString(), () => PressKey(k), UiStyle.Huge - 30, new Vector2(220, 170));
                UiStyle.Frame(b, UiStyle.Cloud9, UiStyle.Cloud9.Darkened(0.6f), 6);
                buttons.AddChild(b);
            }
            col.AddChild(buttons);
            _keyButtons = buttons;
            Flow.Sound.Play(Sfx.CallOpen);
            Flow.Capture($"outplay-{_venue}", HumanDelay(_gameTimer) * 0.6);
        }
        else
        {
            col.AddChild(UiStyle.Label($"{ours.Handle} has a shot on {theirs.Handle}!   CLICK or TAP to cast   ·   SPACE casts at the mouse", UiStyle.Body, UiStyle.Text));
            col.AddChild(barRow);
            _arena = new SkillshotArena(
                PixelArt.Unit(ourHero, PixelArt.Cloud9, ours.Handle, attack: true, pizza),
                PixelArt.Unit(theirHero, theirTeam, theirs.Handle, attack: false),
                (float)MinigameRules.TargetRadius(game.Difficulty), (float)MinigameRules.TargetSpeed(game.Difficulty),
                _setup.Seed ^ (ulong)(game.Index + 1) * 0x9E37ul);
            _arena.GuiInput += e =>
            {
                switch (e)
                {
                    case InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left } mb: Flow.Guard(() => Cast(mb.Position)); break;
                    case InputEventScreenTouch { Pressed: true } st: Flow.Guard(() => Cast(st.Position)); break;
                }
            };
            var arenaRow = UiStyle.Row();
            arenaRow.MouseFilter = MouseFilterEnum.Ignore;
            arenaRow.AddChild(_arena);
            col.AddChild(arenaRow);
            Flow.Sound.Play(Sfx.Whoosh);
            Flow.Capture($"skillshot-{_venue}", HumanDelay(_gameTimer) * 0.5);
        }
        _callTimer.Text = "";
        Begin(Step.Minigame);
    }

    private static TextureRect Face(Texture2D texture, bool flip) => new()
    {
        Texture = texture, TextureFilter = TextureFilterEnum.Nearest, ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
        StretchMode = TextureRect.StretchModeEnum.Scale, FlipH = flip, CustomMinimumSize = new Vector2(150, 150),
        MouseFilter = MouseFilterEnum.Ignore,
    };

    /// <summary>A real key press or button tap in OUTPLAY (ignored while the bot plays).</summary>
    private void PressKey(char key)
    {
        if (_step != Step.Minigame || _game is not { Kind: MinigameKind.Outplay } || _gameResult is not null || Flow.BotDriven) return;
        TypeKey(key);
    }

    private void TypeKey(char key)
    {
        string combo = _game!.Combo;
        var (cap, label) = _keycaps[_typed];
        if (key == combo[_typed])
        {
            cap.AddThemeStyleboxOverride("panel", UiStyle.PixelBox(UiStyle.Good.Darkened(0.45f), UiStyle.Good, 4));
            label.AddThemeColorOverride("font_color", UiStyle.Good.Lightened(0.4f));
            Juice.Punch(cap, 1.2f, 0.15f);
            Flow.Sound.Play(Sfx.Hit, 1f + 0.08f * _typed);
            if (++_typed == combo.Length) FinishMinigame(true);
        }
        else
        {
            cap.AddThemeStyleboxOverride("panel", UiStyle.PixelBox(UiStyle.Bad.Darkened(0.4f), UiStyle.Bad, 4));
            label.Text = key.ToString();
            label.AddThemeColorOverride("font_color", UiStyle.Bad.Lightened(0.3f));
            Juice.Punch(cap, 1.3f, 0.2f);
            FinishMinigame(false);
        }
    }

    /// <summary>A real cast in SKILLSHOT, toward <paramref name="at"/> in arena coordinates (ignored while the bot plays).</summary>
    private void Cast(Vector2 at)
    {
        if (_step != Step.Minigame || _arena is null || _arena.Fired || _gameResult is not null || Flow.BotDriven) return;
        _arena.Fire(at);
        Flow.Sound.Play(Sfx.Whoosh, 1.3f);
    }

    /// <summary>Autoplay: types the combo key by key (one wrong key when it loses) or casts, done by the human delay.</summary>
    private void BotMinigame()
    {
        if (_game is null || _gameResult is not null) return;
        bool win = _botGameResult ?? false;
        double done = HumanDelay(_gameTimer);
        double t = Elapsed - _stepStarted;
        if (_game.Kind == MinigameKind.Outplay)
        {
            string combo = _game.Combo;
            int due = Math.Min(combo.Length, (int)(t / (done / combo.Length)));
            while (_gameResult is null && _typed < due)
            {
                if (!win && _typed == _botFailAt) TypeKey("QWER"[("QWER".IndexOf(combo[_typed]) + 1) % 4]);
                else TypeKey(combo[_typed]);
            }
        }
        else if (_arena is { Fired: false } && t >= Math.Max(0.3, done - 0.3))
        {
            _arena.FireAs(win);
            Flow.Sound.Play(Sfx.Whoosh, 1.3f);
        }
    }

    private void TickMinigame(double delta)
    {
        if (_game is null) return;
        _arena?.Step(delta);
        if (_gameResult is null)
        {
            double left = _gameTimer - (Elapsed - _stepStarted);
            _gameBar!.Value = Math.Clamp(left / _gameTimer, 0, 1);
            if (left < 1.0) _gameBar.Modulate = new Color(1, 0.5f, 0.5f);
            TickSound(left);
            if (_arena?.Result is { } hit) FinishMinigame(hit);
            else if (left <= 0 && !Flow.BotDriven && (_game.Kind == MinigameKind.Outplay || _arena is { Fired: false }))
                FinishMinigame(false); // too slow (a skillshot already in flight still lands or misses)
            return;
        }
        if (Elapsed - _gameResultAt >= Flow.Pacing.MinigameResultSeconds) CloseMinigame();
    }

    /// <summary>The result banner (OUTPLAYED! / PICKED OFF! / ...), sounds and the crowd.</summary>
    private void FinishMinigame(bool success)
    {
        if (_gameResult is not null || _game is null) return;
        _gameResult = success;
        _gameResultAt = Elapsed;
        Flow.Clip($"{_game.Kind.ToString().ToLowerInvariant()}-{(success ? "won" : "lost")}");
        Flow.Sound.Play(success ? Sfx.Kill : Sfx.BadCall, success ? 0.8f : 1f);
        Flow.Sound.Crowd(success ? Sfx.Roar : Sfx.Groan);
        string text = (_game.Kind, success) switch
        {
            (MinigameKind.Outplay, true) => "OUTPLAYED!",
            (MinigameKind.Outplay, false) => "DUEL LOST...",
            (MinigameKind.Skillshot, true) => "PICKED OFF!",
            _ => "MISSED...",
        };
        var banner = UiStyle.Label(text, UiStyle.Huge, success ? UiStyle.Gold : UiStyle.Bad);
        banner.AddThemeConstantOverride("outline_size", 20);
        banner.AddThemeColorOverride("font_outline_color", new Color("07080f"));
        banner.SetAnchorsAndOffsetsPreset(LayoutPreset.TopWide);
        // OUTPLAY: the banner takes the buttons' place (they fade out, the keycaps stay readable).
        banner.OffsetTop = _game.Kind == MinigameKind.Outplay ? 750 : 380;
        if (_keyButtons is not null) _keyButtons.Modulate = new Color(1, 1, 1, 0);
        banner.OffsetBottom = banner.OffsetTop + 160;
        banner.MouseFilter = MouseFilterEnum.Ignore;
        _gameOverlay!.AddChild(banner);
        banner.PivotOffset = new Vector2(960, 80);
        Juice.PopIn(banner, 0.2f);
        if (success) _stage.Shake(6f);
        Flow.Capture($"{_game.Kind.ToString().ToLowerInvariant()}-result-{_venue}", 0.15);
    }

    /// <summary>Hands the result to the sim (the kill follows in the log) and plays on.</summary>
    private void CloseMinigame()
    {
        bool success = _gameResult ?? false;
        _gameOverlay?.QueueFree();
        _gameOverlay = null;
        _gameBar = null;
        _arena = null;
        _keyButtons = null;
        _game = null;
        _gameResult = null;
        _keycaps.Clear();
        _sim.PlayMinigame(success);
        _sim.Advance();
        PullEvents();
        Begin(Step.Playing);
    }

    private void ShowEvent(MatchEvent e)
    {
        int index = _shownEvents++; // events are shown in log order, so this is the event's index in _sim.Events
        switch (e)
        {
            case LaneKill k: _kills[(int)k.Side]++; break;
            case TeamFight f:
                _kills[(int)f.Winner] += f.WinnerKills;
                _kills[(int)f.Winner.Opponent()] += f.LoserKills;
                break;
            case MatchEnded m:
                _kills[0] = m.BlueKills;
                _kills[1] = m.RedKills;
                break;
        }
        SetKills(_blueKills, _kills[0]);
        SetKills(_redKills, _kills[1]);
        _clock.Text = $"{e.Minute}'";
        int lead = e.BlueGold - e.RedGold;
        _gold.Text = lead == 0 ? "Gold even" : $"Gold {(lead > 0 ? "+" : "-")}{Math.Abs(lead) / 1000.0:0.0}k {(lead > 0 ? _setup.Blue.Name : _setup.Red.Name)}";
        _goldBar.Value = Math.Clamp(0.5 + lead / 16000.0, 0.02, 0.98);

        _stage.Play(e, index, _sim);
        UpdatePanels(e, index);
        TryLegendBurst();
        switch (e)
        {
            case LaneKill: Flow.Capture($"lanekill-{_venue}", 0.2); break;
            case TeamFight { WinnerKills: 5 }: Flow.Capture($"ace-{_venue}", 0.6); break;
            case TeamFight: Flow.Capture($"teamfight-{_venue}", 0.3); break;
            case TowerDestroyed: Flow.Capture($"tower-{_venue}", 0.1); break;
            case MatchEnded: Flow.Capture($"matchend-{_venue}", 0.5); break;
        }

        if (e is ShotcallOffered) return; // the prompt itself shows it
        var colour = e switch
        {
            ShotcallMade { Auto: true } => UiStyle.Gold,
            ShotcallMade { WasGoodCall: true } => UiStyle.Good,
            ShotcallMade => UiStyle.Call,
            MinigamePlayed { Success: true } => UiStyle.Gold,
            MinigamePlayed => UiStyle.Call,
            MatchEnded m => m.Winner == Side.Blue ? UiStyle.Cloud9 : UiStyle.Rival,
            ObjectiveSpawned => UiStyle.Dim,
            _ => SideOf(e) switch { Side.Blue => new Color("c4ebff"), Side.Red => new Color("ffc4c4"), _ => UiStyle.Text },
        };
        // The kill a mini-game causes keeps the mini-game's line on screen (it says who outplayed whom).
        if (e is LaneKill && index > 0 && _sim.Events[index - 1] is MinigamePlayed) return;
        string text = _caster.Line(_sim.Events, index, _setup);
        if (e is ShotcallMade { WasGoodCall: true }) text += "  GOOD CALL!";
        Say(text, colour);

        if (e is ShotcallMade { WasGoodCall: true } made && made.Side == Side.Blue) FireSkyBurst(made);
        else if (e is ShotcallMade { WasGoodCall: true }) Flow.Sound.Play(Sfx.GoodCall);
    }

    /// <summary>The kill counters punch when they change.</summary>
    private static void SetKills(Label label, int kills)
    {
        string text = kills.ToString(CultureInfo.InvariantCulture);
        if (label.Text == text) return;
        label.Text = text;
        Juice.Punch(label, 1.45f);
    }

    /// <summary>The caster line on top of the battle stage (the latest line only, big enough to read from the queue).</summary>
    private void Say(string text, Color colour)
    {
        _casterLine.Text = text;
        _casterLine.AddThemeColorOverride("font_color", colour);
    }

    /// <summary>Tilt bars follow the sim's tilt at this event; burst gauges fill with kills, fights and objectives.</summary>
    private void UpdatePanels(MatchEvent e, int index)
    {
        foreach (var (id, panel) in _panels) panel.SetTilt(_sim.TiltAt(index, id));
        void Burst(string id, double amount)
        {
            if (_panels.TryGetValue(id, out var p)) p.AddBurst(amount);
        }
        switch (e)
        {
            case LaneKill { Side: Side.Blue } k:
                Burst(k.KillerId, 0.34);
                if (k.IsGank) Burst(_setup.Blue[Role.Jungle].Id, 0.2);
                break;
            case TeamFight f:
                foreach (var id in _panels.Keys) Burst(id, f.Winner == Side.Blue ? 0.2 : 0.1);
                if (f.Winner == Side.Blue) Burst(f.MvpId, 0.3);
                break;
            case ObjectiveTaken { Side: Side.Blue }:
                Burst(_setup.Blue[Role.Jungle].Id, 0.15);
                Burst(_setup.Blue[Role.Support].Id, 0.15);
                break;
        }
    }

    /// <summary>The squad's shotcaller: the best Shotcaller-trait player, else the best macro player.</summary>
    private Player Shotcaller() =>
        _setup.Blue.Players.OrderByDescending(p => p.Has(Trait.Shotcaller)).ThenByDescending(p => p.Stats.Macro).First();

    /// <summary>
    /// LEGEND BURST (Phase 6b): when a Cloud9 legend's burst gauge fills, their chibi tribute in costume cuts in with
    /// their meme quote. Once per legend per match, never on top of another cut-in. Cosmetic; playback keeps running.
    /// </summary>
    private void TryLegendBurst()
    {
        if (Elapsed - _lastCutIn < 2.5) return;
        foreach (var (id, panel) in _panels)
        {
            var p = panel.Player;
            if (!p.IsLegend || panel.BurstValue < 0.999 || !_legendBursts.Add(id)) continue;
            var legend = Flow.Data.Legend(p.Handle);
            string quote = legend?.BurstQuote is { Length: > 0 } q ? q : p.Quip ?? "";
            _burst.Play(PixelArt.Legend(p.Handle, legend?.Outfit ?? "jersey"), p.Handle, "", "LEGEND BURST!",
                $"{p.Handle.ToUpperInvariant()}: \"{quote}\"", new Color("3a2a0a"));
            Flow.Sound.Play(Sfx.SkyBurst, 1.12f);
            _stage.Shake(5f);
            panel.FireBurst();
            _lastCutIn = Elapsed;
            _holdUntil = Elapsed + BurstHold;
            Flow.Capture($"legendburst-{_venue}", 0.4);
            return;
        }
    }

    private void FireSkyBurst(ShotcallMade made)
    {
        var caller = Shotcaller();
        bool pizza = _stage.HasPizza && caller.Role == Role.Bot;
        // A legend shotcaller cuts in wearing their costume (and that counts as their legend burst).
        var portrait = caller.IsLegend && _legendBursts.Add(caller.Id)
            ? PixelArt.Legend(caller.Handle, Flow.Data.Legend(caller.Handle)?.Outfit ?? "jersey")
            : PixelArt.Portrait(_setup.BlueComp[caller.Role], PixelArt.Cloud9, caller.Handle, pizza);
        _lastCutIn = Elapsed;
        string call = _lastPrompt is { } p && p.Index == made.Index
            ? (made.Choice == ShotcallOption.A ? p.LabelA : p.LabelB)
            : (made.Kind, made.Choice) switch
            {
                (ShotcallKind.ContestOrTrade, ShotcallOption.A) => "Contest",
                (ShotcallKind.ContestOrTrade, _) => "Trade across the map",
                (_, ShotcallOption.A) => "Force a fight",
                _ => "Farm and scale",
            };
        _burst.Play(portrait, caller.Handle, call.ToUpperInvariant() + "!");
        Flow.Sound.Play(Sfx.SkyBurst);
        Flow.Sound.Crowd(Sfx.Cheer);
        _stage.Shake(6f);
        _stage.HitStop(0.02f, 0.12f);
        Flow.Capture($"skyburst-{_venue}", 0.35);
        if (_panels.TryGetValue(caller.Id, out var panel)) panel.FireBurst();
        _holdUntil = Elapsed + BurstHold;
    }

    private static Side? SideOf(MatchEvent e) => e switch
    {
        LaneKill k => k.Side,
        TeamFight f => f.Winner,
        ObjectiveTaken o => o.Side,
        TowerDestroyed t => t.Side,
        CoreDestroyed c => c.Side,
        _ => null,
    };

    private void BuildCallOverlay()
    {
        _callOverlay = new ColorRect { Color = UiStyle.Overlay, Visible = false };
        _callOverlay.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        AddChild(_callOverlay);
        var col = UiStyle.Column(30, BoxContainer.AlignmentMode.Center);
        col.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        _callOverlay.AddChild(col);
        col.AddChild(UiStyle.Label("SHOTCALL!", UiStyle.Title, UiStyle.Gold));
        _callQuestion = UiStyle.Label("", UiStyle.Title, UiStyle.Text);
        col.AddChild(_callQuestion);
        // The read: what a sharp caller looks at. The hint is a rule of thumb, right most of the time.
        _callRead = UiStyle.Label("", UiStyle.Body, UiStyle.Gold);
        col.AddChild(_callRead);
        _callHint = UiStyle.Label("", UiStyle.Small, UiStyle.Dim);
        col.AddChild(_callHint);
        _callTimer = UiStyle.Label("", UiStyle.Huge, UiStyle.Gold);
        col.AddChild(_callTimer);
        var row = UiStyle.Row(60);
        _optionA = UiStyle.Button("A", () => Answer(ShotcallOption.A, false), UiStyle.Big, new Vector2(720, 200));
        _optionB = UiStyle.Button("B", () => Answer(ShotcallOption.B, false), UiStyle.Big, new Vector2(720, 200));
        UiStyle.Frame(_optionA, UiStyle.Cloud9, UiStyle.Cloud9.Darkened(0.5f), 6);
        UiStyle.Frame(_optionB, UiStyle.Gold, UiStyle.Gold.Darkened(0.65f), 6);
        row.AddChild(_optionA);
        row.AddChild(_optionB);
        col.AddChild(row);
    }

    private void BuildTweetOverlay(StageDefinition stage)
    {
        _tweetOverlay = new ColorRect { Color = UiStyle.Overlay };
        _tweetOverlay.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        AddChild(_tweetOverlay);
        var col = UiStyle.Column(26, BoxContainer.AlignmentMode.Center);
        col.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        _tweetOverlay.AddChild(col);
        col.AddChild(UiStyle.Label($"BOSS MATCH: {_setup.Blue.Name.ToUpperInvariant()}  vs  {_setup.Red.Name.ToUpperInvariant()}", UiStyle.Title, UiStyle.Rival));
        col.AddChild(UiStyle.Label(stage.Name, UiStyle.Body, UiStyle.Dim));
        col.AddChild(UiStyle.Label(_caster.TweetPrompt, UiStyle.Big, UiStyle.Text));

        // The tweet as it would look.
        var card = UiStyle.PanelBox(UiStyle.PanelLight, UiStyle.Cloud9, 3);
        var tweet = UiStyle.Column(6);
        tweet.AddChild(UiStyle.Label("@Cloud9", UiStyle.Small, UiStyle.Cloud9, HorizontalAlignment.Left));
        tweet.AddChild(UiStyle.Label(_caster.Tweet(_setup.Red.Name), UiStyle.Big, UiStyle.Text, HorizontalAlignment.Left));
        card.AddChild(tweet);
        var cardRow = UiStyle.Row();
        cardRow.AddChild(card);
        col.AddChild(cardRow);

        string stakes = string.Create(CultureInfo.InvariantCulture,
            $"Win: score x{Flow.Data.Scoring.TweetMultiplier:0.00}.   Lose: your Mid reads the replies (tilt) and the internet remembers.");
        col.AddChild(UiStyle.Label(stakes, UiStyle.Small, UiStyle.Dim));
        _tweetTimer = UiStyle.Label(UiStyle.Seconds(Flow.Pacing.TweetTimer), UiStyle.Title, UiStyle.Gold);
        col.AddChild(_tweetTimer);
        var row = UiStyle.Row(60);
        var post = UiStyle.Button("POST IT", () => AnswerTweet(post: true), UiStyle.Big, new Vector2(560, 150));
        UiStyle.Frame(post, UiStyle.Gold, UiStyle.Gold.Darkened(0.65f), 6);
        var humble = UiStyle.Button("STAY HUMBLE", () => AnswerTweet(post: false), UiStyle.Big, new Vector2(560, 150));
        row.AddChild(post);
        row.AddChild(humble);
        col.AddChild(row);
    }

    /// <summary>
    /// The Grand Final entrance (Phase 6b): the lights drop, a spotlight, the boss (Tea One's mid, the parody
    /// DemonKing) rolls in across the stage, and the banner THE UNKILLABLE DEMON KING. Tap to skip. A parody: never a
    /// real player's name or face.
    /// </summary>
    private void BuildBossIntro()
    {
        var overlay = new ColorRect { Color = new Color(0, 0, 0, 0) };
        overlay.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        overlay.GuiInput += e =>
        {
            if (e is InputEventMouseButton { Pressed: true } or InputEventScreenTouch { Pressed: true }) Flow.Guard(EndBossIntro);
        };
        AddChild(overlay);
        _bossOverlay = overlay;

        var boss = _setup.Red[Role.Mid];
        var spot = new Polygon2D
        {
            Polygon = [new Vector2(900, -20), new Vector2(1020, -20), new Vector2(1240, 700), new Vector2(680, 700)],
            Color = new Color(1f, 0.95f, 0.75f, 0f),
        };
        overlay.AddChild(spot);
        var sprite = new TextureRect
        {
            Texture = PixelArt.Unit(_setup.RedComp[Role.Mid], PixelArt.Rival(_setup.Red.Name), boss.Handle, attack: false),
            TextureFilter = TextureFilterEnum.Nearest, ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.Scale, FlipH = true,
            Size = new Vector2(PixelArt.UnitW, PixelArt.UnitH) * 7, Position = new Vector2(2000, 300), MouseFilter = MouseFilterEnum.Ignore,
        };
        sprite.PivotOffset = sprite.Size / 2;
        overlay.AddChild(sprite);
        var title = UiStyle.Label("THE UNKILLABLE DEMON KING", UiStyle.Huge - 10, UiStyle.Rival);
        title.AddThemeConstantOverride("outline_size", 22);
        title.AddThemeColorOverride("font_outline_color", new Color("07080f"));
        title.SetAnchorsPreset(LayoutPreset.TopWide);
        title.OffsetTop = 40;
        title.Modulate = new Color(1, 1, 1, 0);
        overlay.AddChild(title);
        var sub = UiStyle.Label($"{boss.Handle.ToUpperInvariant()} OF {_setup.Red.Name.ToUpperInvariant()} HAS ENTERED THE STAGE", UiStyle.Big, UiStyle.Gold);
        sub.AddThemeConstantOverride("outline_size", 12);
        sub.AddThemeColorOverride("font_outline_color", new Color("07080f"));
        sub.SetAnchorsPreset(LayoutPreset.BottomWide);
        sub.OffsetTop = -330;
        sub.OffsetBottom = -260;
        sub.Modulate = new Color(1, 1, 1, 0);
        overlay.AddChild(sub);

        float total = (float)Flow.Pacing.BossIntroSeconds;
        var t = overlay.CreateTween();
        t.TweenProperty(overlay, "color:a", 0.85f, 0.35f); // lights down
        t.TweenProperty(spot, "color:a", 0.22f, 0.15f);
        // The roll: two somersaults across the stage, then a stop in the spotlight.
        t.TweenProperty(sprite, "position:x", 960 - sprite.Size.X / 2, 0.9f).SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.Out);
        t.Parallel().TweenProperty(sprite, "rotation", -Mathf.Tau * 2, 0.9f).SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.Out);
        t.TweenCallback(Callable.From(() =>
        {
            Flow.Sound.Play(Sfx.Core, 0.7f);
            Flow.Sound.Crowd(Sfx.Roar);
            _stage.Shake(6f);
        }));
        t.TweenProperty(title, "modulate:a", 1f, 0.1f);
        t.Parallel().TweenProperty(title, "scale", Vector2.One, 0.25f).From(new Vector2(1.6f, 1.6f)).SetTrans(Tween.TransitionType.Back).SetEase(Tween.EaseType.Out);
        t.TweenProperty(sub, "modulate:a", 1f, 0.2f);
        t.TweenInterval(Math.Max(0.2f, total - 1.9f));
        t.TweenProperty(overlay, "modulate:a", 0f, 0.25f);
        title.PivotOffset = new Vector2(960, 60);
        Flow.Capture("bossintro", 1.6);
    }

    private void EndBossIntro()
    {
        if (_step != Step.BossIntro) return;
        _bossOverlay?.QueueFree();
        _bossOverlay = null;
        if (_afterBoss == Step.Tweet) _tweetOverlay.Visible = true;
        else _banner.Visible = true;
        Begin(_afterBoss);
    }

    /// <summary>Intro/outro banner: a dark band across the battle stage, so the squads stay visible around it.</summary>
    private void BuildBanner()
    {
        _banner = new Control { MouseFilter = MouseFilterEnum.Ignore };
        _banner.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        AddChild(_banner);
        var band = new PanelContainer { MouseFilter = MouseFilterEnum.Ignore };
        band.AddThemeStyleboxOverride("panel", UiStyle.Box(UiStyle.Overlay, UiStyle.Gold, 0, 0, 16));
        band.SetAnchorsPreset(LayoutPreset.TopWide);
        band.OffsetTop = 220;
        band.OffsetBottom = 500;
        _banner.AddChild(band);
        var col = UiStyle.Column(10, BoxContainer.AlignmentMode.Center);
        col.MouseFilter = MouseFilterEnum.Ignore;
        band.AddChild(col);
        _bannerText = UiStyle.Label("", UiStyle.Huge);
        _bannerText.AddThemeConstantOverride("outline_size", 16);
        _bannerText.AddThemeColorOverride("font_outline_color", new Color("07080f"));
        _bannerSub = UiStyle.Label("", UiStyle.Big, UiStyle.Dim);
        col.AddChild(_bannerText);
        col.AddChild(_bannerSub);
    }

    private void ShowBanner(string text, string sub, Color colour)
    {
        _bannerText.Text = text;
        _bannerText.AddThemeColorOverride("font_color", colour);
        _bannerSub.Text = sub;
        _banner.Visible = true;
    }

    private static Control Fixed(Control c, float width)
    {
        c.CustomMinimumSize = new Vector2(width, 0);
        return c;
    }
}
