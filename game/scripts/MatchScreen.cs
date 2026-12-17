using System.Globalization;
using Godot;
using SkySquad.Core.Caster;
using SkySquad.Core.Models;
using Side = SkySquad.Core.Models.Side;
using SkySquad.Core.Run;
using SkySquad.Core.Sim;

namespace SkySquad.Game;

/// <summary>
/// Plays the pending match: the sim runs ahead in Core and this screen replays its event log over time
/// (pacing.json minutesPerSecond), with live kills, gold and minute, an event ticker, and a shotcall prompt
/// with two big buttons, the "read" (gold lead, objective, comp curves) and a countdown. A timeout answers with the
/// prompt's TimeoutOption. Boss matches open on the trash-talk tweet prompt instead of the intro banner.
/// Caster lines come from data/caster.json (<see cref="CasterLines"/>).
/// Phase 5 replaces the ticker and boxes with the pixel battle stage; the flow stays the same.
/// </summary>
public partial class MatchScreen : Screen
{
    private enum Step { Intro, Tweet, Playing, Shotcall, Outro, Done }

    private const int TickerLines = 12;

    private MatchSim _sim = null!;
    private MatchSetup _setup = null!;
    private readonly Queue<MatchEvent> _queue = new();
    private readonly List<string> _ticker = [];
    private readonly int[] _kills = new int[2];
    private Step _step = Step.Intro;
    private double _minute;
    private double _stepStarted;
    private Func<ShotcallPrompt, ShotcallOption>? _botCaller;
    private CasterLines _caster = null!;
    private int _shownEvents;

    private Label _blueKills = null!, _redKills = null!, _clock = null!, _gold = null!;
    private ProgressBar _goldBar = null!;
    private RichTextLabel _log = null!;
    private Control _banner = null!;
    private Label _bannerText = null!, _bannerSub = null!;
    private Control _callOverlay = null!;
    private Label _callQuestion = null!, _callTimer = null!;
    private Button _optionA = null!, _optionB = null!;
    private Label _callRead = null!, _callHint = null!;
    private Control _tweetOverlay = null!;
    private Label _tweetTimer = null!;

    public override void Enter()
    {
        var run = Flow.Run!;
        _setup = run.PendingMatch!;
        _sim = new MatchSim(_setup, Flow.Data);
        _botCaller = RunBot.Caller(Flow.BotPolicy, _setup.Seed);
        _caster = new CasterLines(Flow.Data);
        var stage = Flow.Engine.StageOf(run);

        var root = UiStyle.Column(14);
        UiStyle.Margins(this, 36).AddChild(root);

        string series = run.Series!.BestOf > 1 && !stage.SeriesAsOneMatch ? $"   Game {run.Series.GameIndex + 1}   ({run.Series.Wins}-{run.Series.Losses})" : "";
        root.AddChild(UiStyle.Label($"{stage.Name}   {UiStyle.Format(stage)}{series}   |   {UiStyle.Stakes(stage, run.Lives)}", UiStyle.Body, UiStyle.Dim));
        if (_setup.AutoGoodCalls)
            root.AddChild(UiStyle.Label("THE SHOTCALLER CALLED IT: every call this match lands", UiStyle.Body, UiStyle.Gold));

        var score = UiStyle.Row(40);
        score.AddChild(Fixed(UiStyle.Label(_setup.Blue.Name.ToUpperInvariant(), UiStyle.Title, UiStyle.Cloud9, HorizontalAlignment.Right), 620));
        _blueKills = UiStyle.Label("0", UiStyle.Huge, UiStyle.Cloud9);
        score.AddChild(Fixed(_blueKills, 180));
        score.AddChild(UiStyle.Label("-", UiStyle.Huge, UiStyle.Dim));
        _redKills = UiStyle.Label("0", UiStyle.Huge, UiStyle.Rival);
        score.AddChild(Fixed(_redKills, 180));
        score.AddChild(Fixed(UiStyle.Label(_setup.Red.Name.ToUpperInvariant(), UiStyle.Title, UiStyle.Rival, HorizontalAlignment.Left), 620));
        root.AddChild(score);

        var info = UiStyle.Row(40);
        _clock = UiStyle.Label("0'", UiStyle.Big, UiStyle.Text);
        info.AddChild(_clock);
        _goldBar = new ProgressBar { MinValue = 0, MaxValue = 1, Value = 0.5, ShowPercentage = false, CustomMinimumSize = new Vector2(700, 34) };
        _goldBar.AddThemeStyleboxOverride("background", UiStyle.Box(UiStyle.Rival.Darkened(0.2f), UiStyle.PanelLight, 2, 6, 0));
        _goldBar.AddThemeStyleboxOverride("fill", UiStyle.Box(UiStyle.Cloud9, UiStyle.Cloud9, 0, 6, 0));
        var barWrap = new CenterContainer();
        barWrap.AddChild(_goldBar);
        info.AddChild(barWrap);
        _gold = UiStyle.Label("Gold even", UiStyle.Body, UiStyle.Gold);
        info.AddChild(Fixed(_gold, 420));
        root.AddChild(info);

        var middle = UiStyle.Row(24, BoxContainer.AlignmentMode.Begin);
        middle.SizeFlagsVertical = SizeFlags.ExpandFill;
        root.AddChild(middle);
        middle.AddChild(Roster(_setup.Blue, _setup.BlueComp, UiStyle.Cloud9));
        _log = new RichTextLabel { BbcodeEnabled = true, FitContent = false, ScrollActive = false, SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsVertical = SizeFlags.ExpandFill };
        _log.AddThemeFontSizeOverride("normal_font_size", UiStyle.Body);
        var logPanel = UiStyle.PanelBox(UiStyle.Panel, UiStyle.PanelLight);
        logPanel.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        logPanel.AddChild(_log);
        middle.AddChild(logPanel);
        middle.AddChild(Roster(_setup.Red, _setup.RedComp, UiStyle.Rival));

        BuildCallOverlay();
        BuildBanner();
        if (Flow.Engine.CanTweet(run))
        {
            // Boss match: the trash-talk prompt replaces the intro banner (it shows the same matchup).
            Flow.NoteTweetPrompt();
            BuildTweetOverlay(stage);
            _banner.Visible = false;
            Begin(Step.Tweet);
        }
        else ShowBanner($"{_setup.Blue.Name.ToUpperInvariant()}  vs  {_setup.Red.Name.ToUpperInvariant()}", stage.Name, UiStyle.Text);
        Enqueue(_sim.Advance());
    }

    public override void Tick(double delta)
    {
        switch (_step)
        {
            case Step.Intro:
                if (Elapsed >= Flow.Pacing.MatchIntroSeconds)
                {
                    _banner.Visible = false;
                    _step = Step.Playing;
                }
                break;

            case Step.Tweet:
                double tweetLeft = Flow.Pacing.TweetTimer - (Elapsed - _stepStarted);
                _tweetTimer.Text = UiStyle.Seconds(tweetLeft);
                if (tweetLeft <= 0) AnswerTweet(post: false); // timeout: stay humble
                break;

            case Step.Playing:
                _minute += delta * Flow.Pacing.MinutesPerSecond;
                while (_queue.Count > 0 && _queue.Peek().Minute <= _minute) ShowEvent(_queue.Dequeue());
                if (_queue.Count > 0) break;
                if (_sim.PendingShotcall is { } prompt) OpenCall(prompt);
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
                if (left <= 0) Answer(_sim.PendingShotcall!.TimeoutOption, timedOut: true);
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
        if (_step != Step.Shotcall || Elapsed - _stepStarted < HumanDelay(Flow.Pacing.ShotcallTimer)) return;
        var prompt = _sim.PendingShotcall!;
        if (_botCaller is null) return; // an idle bot lets the timer run out
        Answer(_botCaller(prompt), timedOut: false);
    }

    private void Begin(Step step)
    {
        _step = step;
        _stepStarted = Elapsed;
    }

    private void Enqueue(IEnumerable<MatchEvent> events)
    {
        foreach (var e in events) _queue.Enqueue(e);
    }

    private void AnswerTweet(bool post)
    {
        if (_step != Step.Tweet) return;
        if (post) Flow.Update(Flow.Engine.PostTweet(Flow.Run!));
        _tweetOverlay.Visible = false;
        Begin(Step.Playing);
        if (post) _ticker.Add($"[color=#ffd04d]Tweet sent: \"{_caster.Tweet(_setup.Red.Name)}\". No pressure.[/color]");
    }

    private void OpenCall(ShotcallPrompt prompt)
    {
        _callQuestion.Text = prompt.Question;
        _callRead.Text = prompt.Read;
        _callHint.Text = prompt.Hint;
        _optionA.Text = prompt.LabelA.ToUpperInvariant();
        _optionB.Text = prompt.LabelB.ToUpperInvariant();
        _callTimer.Text = UiStyle.Seconds(Flow.Pacing.ShotcallTimer);
        _callOverlay.Visible = true;
        Begin(Step.Shotcall);
    }

    private void Answer(ShotcallOption option, bool timedOut)
    {
        if (_step != Step.Shotcall) return;
        _callOverlay.Visible = false;
        _sim.Choose(option, timedOut);
        Enqueue(_sim.Advance());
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
        _blueKills.Text = _kills[0].ToString(CultureInfo.InvariantCulture);
        _redKills.Text = _kills[1].ToString(CultureInfo.InvariantCulture);
        _clock.Text = $"{e.Minute}'";
        int lead = e.BlueGold - e.RedGold;
        _gold.Text = lead == 0 ? "Gold even" : $"Gold {(lead > 0 ? "+" : "-")}{Math.Abs(lead) / 1000.0:0.0}k {(lead > 0 ? _setup.Blue.Name : _setup.Red.Name)}";
        _goldBar.Value = Math.Clamp(0.5 + lead / 16000.0, 0.02, 0.98);

        if (e is ShotcallOffered) return; // the prompt itself shows it
        string colour = e switch
        {
            ShotcallMade { Auto: true } => "#ffd04d",
            ShotcallMade { WasGoodCall: true } => "#5ee08a",
            ShotcallMade => "#b48cff",
            MatchEnded m => m.Winner == Side.Blue ? "#3fb6ff" : "#ff6b6b",
            ObjectiveSpawned => "#8fa6c8",
            _ => SideOf(e) switch { Side.Blue => "#9fdcff", Side.Red => "#ffb0b0", _ => "#f2f6ff" },
        };
        string text = _caster.Line(_sim.Events, index, _setup);
        if (e is ShotcallMade { WasGoodCall: true }) text += "  GOOD CALL!";
        _ticker.Add($"[color={colour}]{e.Minute,2}'  {text}[/color]");
        if (_ticker.Count > TickerLines) _ticker.RemoveAt(0);
        _log.Text = string.Join("\n", _ticker);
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

    private static Control Roster(Team team, TeamComp comp, Color colour)
    {
        var panel = UiStyle.PanelBox(UiStyle.Panel, colour, 3);
        panel.CustomMinimumSize = new Vector2(360, 0);
        var col = UiStyle.Column(4);
        panel.AddChild(col);
        foreach (var role in Roles.All)
        {
            col.AddChild(UiStyle.Label(team[role].Handle, UiStyle.Body, colour, HorizontalAlignment.Left));
            col.AddChild(UiStyle.Label($"{UiStyle.RoleName(role)}  {comp[role].Name}", UiStyle.Small, UiStyle.Dim, HorizontalAlignment.Left));
        }
        return panel;
    }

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

    private void BuildBanner()
    {
        _banner = new ColorRect { Color = UiStyle.Overlay, MouseFilter = MouseFilterEnum.Ignore };
        _banner.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        AddChild(_banner);
        var col = UiStyle.Column(20, BoxContainer.AlignmentMode.Center);
        col.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        col.MouseFilter = MouseFilterEnum.Ignore;
        _banner.AddChild(col);
        _bannerText = UiStyle.Label("", UiStyle.Huge);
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
