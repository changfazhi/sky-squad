using System.Globalization;
using Godot;
using SkySquad.Core.Data;
using SkySquad.Core.Meta;
using SkySquad.Core.Run;
using SkySquad.Core.Sim;

namespace SkySquad.Game;

/// <summary>
/// The root of the game (main.tscn). Owns the <see cref="RunState"/>, the leaderboard and the Org profiles, and
/// switches between screen scenes: Title → Username → Scouting → (Draft → Match → Result/Cards)… → Run end → Title.
/// All rules live in SkySquad.Core (<see cref="RunEngine"/>); this class only routes on <see cref="RunState.Phase"/>.
/// <para>
/// User args (after <c>--</c>): <c>--autoplay</c> bot-plays full runs through every screen and quits (exit code 0 = ok,
/// 1 = an exception); <c>--runs N</c> (default 1), <c>--seed S</c>, <c>--speed X</c> (time scale, default 8).
/// <c>--capture DIR</c> (windowed runs only) saves screenshots of key moments (battle effects, card gate, each screen) for art checks.
/// <c>--sprite-sheet out.png</c> writes every hero sprite (Cloud9, a rival, Pizza Delivery) to a PNG and quits (art check, works headless).
/// <c>--music-dump DIR</c> writes the chill, tense and final music loops to DIR as WAV files and quits (listen check, works headless).
/// Headless check: <c>Godot --headless --path game --fixed-fps 60 -- --autoplay --seed 1</c>.
/// <c>--demo-check N</c> checks attract mode instead: waits on the title, plays N demo matches, quits (exit 0 = ok).
/// <c>--user A,B</c> are the names the bot types (one per run, in turn); <c>--keep-saves</c> keeps the autoplay
/// leaderboard from earlier autoplay sessions (it is still separate from the booth's); <c>--clean</c> hides the debug overlay (video recording). <c>--sound</c> keeps sound on in autoplay (muted by default); <c>--fullscreen</c> / <c>--windowed</c> override the
/// default (exported builds start fullscreen; F11 toggles, M mutes).
/// Video clips: <c>--clip-log</c> prints "[clip] name f=FRAME t=SECONDS" at key moments (frame count / 60 = the
/// Movie Maker time, so tools/record-clips.sh can cut clips exactly); <c>--showcase</c> lingers on the title and has the
/// bot poke a few legend chibis before it presses TAP TO PLAY. Both are presentation only: the run is unchanged.
/// </para>
/// <para>Attract mode (Phase 6): no input on the title for pacing.json attractIdleSeconds plays a demo match of a bot
/// squad at a random stage (never recorded), then the title and leaderboard, then the next demo. Any tap during a demo
/// goes straight to name entry. An abandoned name entry is cleared after usernameIdleSeconds.</para>
/// </summary>
public partial class GameFlow : Control
{
    public static GameFlow Instance { get; private set; } = null!;

    public const string TitleScene = "res://scenes/title.tscn";
    public const string UsernameScene = "res://scenes/username.tscn";
    public const string ScoutingScene = "res://scenes/scouting.tscn";
    public const string DraftScene = "res://scenes/draft.tscn";
    public const string MatchScene = "res://scenes/match.tscn";
    public const string ResultScene = "res://scenes/result.tscn";
    public const string RunEndScene = "res://scenes/run_end.tscn";

    public GameData Data { get; private set; } = null!;
    public RunEngine Engine { get; private set; } = null!;
    public PacingConfig Pacing => Data.Pacing;
    public Leaderboard Board { get; private set; } = null!;
    public OrgProfiles Profiles { get; private set; } = null!;
    public Audio.Sound Sound { get; private set; } = null!;

    /// <summary>The run in progress (null on the title and username screens).</summary>
    public RunState? Run { get; private set; }
    /// <summary>Set when a run ends, for the run-end screen.</summary>
    public Placement? FinalPlacement { get; private set; }
    public XpGain? FinalXp { get; private set; }
    /// <summary>The series result the result screen shows (the run's last finished series).</summary>
    public RunState? StateBeforeLastMatch { get; private set; }

    /// <summary>Tag synergies the card just picked fired; the next screen flashes them once, then clears this.</summary>
    public IReadOnlyList<string> SynergyFlash { get; set; } = [];

    // ---- autoplay and attract mode
    public bool Autoplay { get; private set; }
    /// <summary>A demo match is playing (attract mode): the bot plays it, nothing is recorded, any tap ends it.</summary>
    public bool Demo { get; private set; }
    /// <summary>Screens let the bot make their decisions (autoplay checks and attract-mode demos).</summary>
    public bool BotDriven => Autoplay || Demo;
    private int _demoCheck, _demosDone;
    /// <summary>Names the autoplay bot types, one per run in turn (<c>--user A,B,C</c>; default BOT), e.g. for the demo video.</summary>
    private string[] _autoplayUsers = ["BOT"];
    public string AutoplayUser => _autoplayUsers[_runsDone % _autoplayUsers.Length];
    private bool _keepSaves, _clipLog;
    /// <summary>Autoplay lingers on the title and pokes legend chibis first (<c>--showcase</c>, for the video).</summary>
    public bool Showcase { get; private set; }
    private ShowcaseCursor? _cursor;
    /// <summary>The drawn pointer the showcase bot "taps" with (video only; created on first use, on top of every screen).</summary>
    public ShowcaseCursor Cursor
    {
        get
        {
            if (_cursor is not null) return _cursor;
            var layer = new CanvasLayer { Layer = 50 };
            AddChild(layer);
            _cursor = new ShowcaseCursor();
            layer.AddChild(_cursor);
            return _cursor;
        }
    }
    /// <summary>How long the showcase lingers on the title (<c>--title-seconds S</c>, default 15).</summary>
    public double ShowcaseTitleSeconds { get; private set; } = 15;
    private bool _afterDemo, _soundArg, _clean;
    private bool? _fullscreenArg;
    private double _idle;
    private Control _demoBadge = null!;
    public BotPolicy BotPolicy { get; } = BotPolicy.Decent;
    private int _autoplayRuns = 1;
    private int _runsDone;
    private ulong? _seedArg;
    private ulong _seedCounter;
    private bool _failed;
    private string? _spriteSheet, _sceneSheet, _musicDump;
    private string? _captureDir;
    private readonly Dictionary<string, int> _captures = new();

    /// <summary>Booth seconds since scouting started (scaled time, so autoplay measures booth time too).</summary>
    public double RunSeconds { get; private set; }
    private bool _runClockOn;
    private int _matches, _gameMinutes, _shotcalls, _cardPicks, _fullDrafts, _tweetPrompts, _bossIntros, _smites, _outplays, _skillshots;
    private double _minigameSeconds;

    private Screen? _screen;
    private Label _debug = null!;

    public override void _Ready()
    {
        Instance = this;
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        ParseArgs();
        Guard(() =>
        {
            Data = GameData.Default;
            Engine = new RunEngine(Data);
            if (_musicDump is not null)
            {
                Audio.Sound.DumpMusic(_musicDump);
                GetTree().Quit(0);
                _failed = true; // stop _Process: nothing else runs
                return;
            }
            if (_spriteSheet is not null || _sceneSheet is not null)
            {
                if (_spriteSheet is not null) Battle.SpriteSheet.Write(Data, _spriteSheet);
                if (_sceneSheet is not null) Battle.SpriteSheet.WriteScenes(_sceneSheet);
                GetTree().Quit(0);
                _failed = true; // stop _Process: nothing else runs
                return;
            }
            string dir = ProjectSettings.GlobalizePath(Autoplay ? "user://autoplay" : "user://");
            Directory.CreateDirectory(dir);
            if (Autoplay && !_keepSaves)
            {
                // Each autoplay check starts from a clean slate and never touches the booth leaderboard.
                foreach (var f in new[] { "leaderboard.json", "profiles.json" }) File.Delete(Path.Combine(dir, f));
            }
            Board = Leaderboard.Load(Path.Combine(dir, "leaderboard.json"));
            Profiles = OrgProfiles.Load(Data, Path.Combine(dir, "profiles.json"));

            Sound = new Audio.Sound();
            AddChild(Sound);
            Sound.SetMuted((Autoplay || _demoCheck > 0) && !_soundArg);
            bool fullscreen = _fullscreenArg ?? (OS.HasFeature("template") && !Autoplay && _demoCheck == 0);
            if (fullscreen && DisplayServer.GetName() != "headless") DisplayServer.WindowSetMode(DisplayServer.WindowMode.Fullscreen);

            Theme = UiStyle.BuildTheme();
            var bg = new ColorRect { Color = UiStyle.Background, MouseFilter = MouseFilterEnum.Ignore };
            bg.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
            AddChild(bg);

            _debug = UiStyle.Label("", UiStyle.Small, UiStyle.Dim, HorizontalAlignment.Right);
            _debug.SetAnchorsAndOffsetsPreset(LayoutPreset.BottomRight);
            _debug.OffsetLeft = -420;
            _debug.OffsetTop = -40;
            _debug.OffsetRight = -12;
            _debug.OffsetBottom = -4;
            _debug.Visible = OS.IsDebugBuild() && !_clean;
            _debug.ZIndex = 100;
            AddChild(_debug);

            _demoBadge = BuildDemoBadge();
            AddChild(_demoBadge);

            if (!Autoplay) Sound.StartMusic();
            GoToTitle();
        });
    }

    public override void _Process(double delta)
    {
        if (_failed) return;
        Guard(() =>
        {
            if (_runClockOn) RunSeconds += delta;
            if (_screen is null) return;
            _screen.Elapsed += delta;
            _screen.Tick(delta);
            if (BotDriven && IsInstanceValid(_screen) && !_screen.IsQueuedForDeletion()) _screen.AutoplayTick();
            Attract(delta);
            if (_debug.Visible)
                _debug.Text = (Run is null ? "" : $"run {RunSeconds.ToString("0.0", CultureInfo.InvariantCulture)} s")
                              + (Autoplay ? "  [autoplay]" : "");
        });
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (@event is not InputEventKey { Pressed: true, Echo: false } key) return;
        switch (key.Keycode)
        {
            case Key.F3: _debug.Visible = !_debug.Visible; break;
            case Key.F11:
                bool full = DisplayServer.WindowGetMode() is DisplayServer.WindowMode.Fullscreen or DisplayServer.WindowMode.ExclusiveFullscreen;
                DisplayServer.WindowSetMode(full ? DisplayServer.WindowMode.Windowed : DisplayServer.WindowMode.Fullscreen);
                break;
            case Key.M: if (_screen is not UsernameScreen) Sound.ToggleMute(); break;
        }
    }

    /// <summary>Any press resets the idle timer; during a demo it ends the demo and opens name entry.</summary>
    public override void _Input(InputEvent @event)
    {
        bool press = @event switch
        {
            InputEventMouseButton { Pressed: true } => true,
            InputEventScreenTouch { Pressed: true } => true,
            InputEventKey { Pressed: true, Echo: false } k => k.Keycode is not (Key.F3 or Key.F11 or Key.M),
            InputEventJoypadButton { Pressed: true } => true,
            _ => false,
        };
        if (!press) return;
        if (Autoplay)
        {
            // The bot plays alone: a stray click on the window would change the run (and a recorded video).
            GetViewport().SetInputAsHandled();
            return;
        }
        _idle = 0;
        _afterDemo = false;
        if (!Demo) return;
        GetViewport().SetInputAsHandled();
        Guard(() =>
        {
            EndDemo();
            GoToUsername();
        });
    }

    // ------------------------------------------------------------------ attract mode

    private void Attract(double delta)
    {
        if (Autoplay) return;
        _idle += delta;
        if (Demo || _screen is null) return;
        if (_screen is TitleScreen)
        {
            double wait = _afterDemo ? Pacing.AttractTitleSeconds : Pacing.AttractIdleSeconds;
            if (_demoCheck > 0) wait = Showcase ? 6 : 1.5; // --showcase: a longer idle title for the video
            if (_idle >= wait && _screen.Elapsed >= wait) StartDemo();
        }
        else if (_screen is UsernameScreen && _idle >= Pacing.UsernameIdleSeconds) GoToTitle();
    }

    /// <summary>
    /// A demo match: a bot run is played headlessly to a random stage (so demos show every venue and real card-built
    /// squads), and its next match is shown with the bot making the calls. Nothing is recorded.
    /// </summary>
    private void StartDemo()
    {
        ulong seed = (ulong)DateTime.UtcNow.Ticks ^ (ulong)_demosDone * 0x9E3779B97F4A7C15UL;
        int target = 1 + (int)(seed % (ulong)(Engine.Stages.Count - 1));
        RunState? pick = null;
        new RunBot(Engine).Play(seed, BotPolicy.Good, "DEMO", s =>
        {
            if (s.StageIndex <= target && !Engine.CanTweet(s)) pick = s;
        });
        if (pick is null) return;
        Demo = true;
        _demoBadge.Visible = true;
        Run = pick;
        _runClockOn = false;
        ShowScreen(MatchScene);
        Capture("demo", 4);
    }

    private void EndDemo()
    {
        Demo = false;
        _demoBadge.Visible = false;
        Run = null;
    }

    private Control BuildDemoBadge()
    {
        var panel = UiStyle.PanelBox(new Color(0.03f, 0.05f, 0.12f, 0.85f), UiStyle.Gold, 4);
        panel.MouseFilter = MouseFilterEnum.Ignore;
        panel.SetAnchorsPreset(LayoutPreset.CenterTop);
        panel.GrowHorizontal = GrowDirection.Both;
        panel.OffsetTop = 600;
        panel.ZIndex = 90;
        panel.AddChild(UiStyle.Label("DEMO   |   TAP ANYWHERE TO PLAY", UiStyle.Big, UiStyle.Gold));
        panel.Visible = false;
        var t = panel.CreateTween().SetLoops();
        t.TweenProperty(panel, "modulate:a", 0.55f, 0.7f);
        t.TweenProperty(panel, "modulate:a", 1f, 0.7f);
        return panel;
    }

    // ------------------------------------------------------------------ navigation

    public void GoToTitle()
    {
        if (Demo) EndDemo();
        Run = null;
        _runClockOn = false;
        ShowScreen(TitleScene);
    }

    public void GoToUsername() => ShowScreen(UsernameScene);

    /// <summary>Starts a new run for a validated username.</summary>
    public void StartRun(string username)
    {
        ulong seed = _seedArg is { } s ? s + _seedCounter++ : (ulong)DateTime.UtcNow.Ticks;
        Run = Engine.Start(seed, username);
        FinalPlacement = null;
        FinalXp = null;
        StateBeforeLastMatch = null;
        RunSeconds = 0;
        _runClockOn = true;
        _matches = _gameMinutes = _shotcalls = _cardPicks = _fullDrafts = _tweetPrompts = _bossIntros = _smites = _outplays = _skillshots = 0;
        _minigameSeconds = 0;
        if (Autoplay) GD.Print($"[autoplay] run {_runsDone + 1}: seed {seed}, user {username}");
        Route();
    }

    /// <summary>
    /// Hands the screen a new run state. A phase change switches screens; otherwise the current screen
    /// keeps going (e.g. one draft pick after another).
    /// </summary>
    public void Set(RunState state)
    {
        var before = Run!.Phase;
        if (before == RunPhase.CardPick && state.Phase != RunPhase.CardPick)
        {
            _cardPicks++;
            SynergyFlash = state.NewSynergies;
        }
        Run = state;
        if (state.Phase != before) Route();
    }

    /// <summary>Counts a full draft (vs Keep comp), for the autoplay time check.</summary>
    public void NoteFullDraft() => _fullDrafts++;

    /// <summary>Counts a Grand Final entrance cutscene, for the autoplay time check.</summary>
    public void NoteBossIntro() => _bossIntros++;

    /// <summary>Counts a boss-match tweet prompt, for the autoplay time check.</summary>
    public void NoteTweetPrompt() => _tweetPrompts++;

    /// <summary>
    /// Updates the run without leaving the current screen (e.g. posting the tweet during the match intro).
    /// Only for inputs that keep the phase.
    /// </summary>
    public void Update(RunState state)
    {
        if (state.Phase != Run!.Phase) throw new InvalidOperationException("Update() can't change the phase; use Set().");
        Run = state;
    }

    /// <summary>The match screen hands back a finished match. Shows the result (with cards after a win) or the run end.</summary>
    public void CompleteMatch(MatchResult result)
    {
        if (Demo)
        {
            // Attract mode: back to the title and leaderboard, then the next demo.
            EndDemo();
            _demosDone++;
            if (_demoCheck > 0 && _demosDone >= _demoCheck)
            {
                GD.Print($"[demo-check] OK: {_demosDone} demo match(es) played.");
                GetTree().Quit(0);
                _failed = true;
                return;
            }
            if (_demoCheck > 0) GD.Print($"[demo-check] demo {_demosDone} done ({result.Setup.Blue.Name} vs {result.Setup.Red.Name}).");
            GoToTitle();
            _afterDemo = true;
            _idle = 0;
            return;
        }
        _matches++;
        _gameMinutes += result.DurationMinutes;
        _shotcalls += RunBot.PromptedCalls(result);
        _smites += RunBot.PromptedSmites(result);
        foreach (var g in result.Events.OfType<MinigamePlayed>())
        {
            if (g.Kind == MinigameKind.Outplay) _outplays++;
            else _skillshots++;
            _minigameSeconds += MinigameRules.TimerSeconds(Pacing, g.Kind, result.Setup.MinigameDifficulty);
        }
        StateBeforeLastMatch = Run;
        Run = Engine.CompleteMatch(Run!, result);
        if (Run.Lives < StateBeforeLastMatch!.Lives) Clip($"life-lost-{Engine.StageOf(StateBeforeLastMatch).Id}-lives{Run.Lives}");
        if (Run.Phase == RunPhase.Ended) FinishRun();
        else ShowScreen(ResultScene); // card pick after a won series; a short result after a lost life (then Draft)
    }

    /// <summary>Leaves the result screen after a lost life: the replay's draft.</summary>
    public void ContinueAfterResult() => Route();

    private void Route()
    {
        switch (Run!.Phase)
        {
            case RunPhase.Scouting: ShowScreen(ScoutingScene); break;
            // Only a run's first match is drafted; after that the comp carries over with no prompt (Fa Zhi: changing
            // comp between games had no real strategy in it, so the KEEP COMP / REDRAFT screen was removed).
            case RunPhase.Draft when Engine.PreviousComp(Run) is not null: Set(Engine.KeepComp(Run)); break;
            case RunPhase.Draft: ShowScreen(DraftScene); break;
            case RunPhase.Match: ShowScreen(MatchScene); break;
            case RunPhase.CardPick: ShowScreen(ResultScene); break;
            case RunPhase.Ended: FinishRun(); break;
        }
    }

    private void FinishRun()
    {
        _runClockOn = false;
        Run = RunEngine.WithRunSeconds(Run!, Math.Round(RunSeconds, 1));
        var entry = Engine.ToLeaderboardEntry(Run, DateTime.UtcNow);
        FinalPlacement = Board.Add(entry);
        FinalXp = Profiles.RecordRun(Run.Username, entry.Score, Run.Unlocks);
        if (Autoplay)
        {
            var stats = new BotRunStats(_matches, _gameMinutes, _shotcalls, _cardPicks, _fullDrafts, _tweetPrompts, _bossIntros, _smites, _outplays, _skillshots, _minigameSeconds);
            double estimate = BoothTime.Estimate(stats, Pacing);
            GD.Print(string.Create(CultureInfo.InvariantCulture,
                $"[autoplay] run {_runsDone + 1} ended: {Run.Status} at {Engine.StageOf(Run).Name}, score {entry.Score}, rank {FinalPlacement.Rank}/{FinalPlacement.Total}, " +
                $"{_matches} matches, {_shotcalls} calls, {_outplays + _skillshots} mini-games, {_cardPicks} cards, {_tweetPrompts} tweet prompts ({Run.History.Count(h => h.Tweeted)} posted), " +
                $"synergies [{string.Join(", ", Run.ActiveSynergies)}], unlocks [{string.Join(", ", Run.Unlocks)}]; measured {RunSeconds + Pacing.RunEndLock:0.0} s incl. run-end lock (model {estimate:0.0} s)"));
        }
        ShowScreen(RunEndScene);
    }

    /// <summary>The run-end screen is done: next player (or, in autoplay, the next run or quit).</summary>
    public void RunEndDone()
    {
        _runsDone++;
        if (Autoplay && _runsDone >= _autoplayRuns)
        {
            GD.Print($"[autoplay] OK: {_runsDone} run(s) completed.");
            GetTree().Quit(0);
            _screen?.QueueFree();
            _screen = null;
            return;
        }
        GoToTitle();
    }

    private void ShowScreen(string scenePath)
    {
        if (_screen is not null)
        {
            RemoveChild(_screen);
            _screen.QueueFree();
        }
        Sound.SetCrowd(0); // the match screen turns the crowd back on
        // Music by stage (stages.json "music"): chill in menus and early stages, tense from National Finals, the final
        // loop for the Semifinal and Grand Final. The run-end screen keeps whatever was playing.
        if (scenePath != RunEndScene) Sound.SetMusic(Run is { IsOver: false } run ? Engine.StageOf(run).Music : "chill");
        _screen = GD.Load<PackedScene>(scenePath).Instantiate<Screen>();
        _screen.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        AddChild(_screen);
        MoveChild(_debug, -1);
        _screen.Enter();
        MoveChild(_demoBadge, -1);
        Sound.Duck(scenePath == MatchScene);
        Capture(System.IO.Path.GetFileNameWithoutExtension(scenePath), 1.2);
    }

    /// <summary>
    /// Dev art check (<c>--capture DIR</c>): saves a screenshot <paramref name="after"/> seconds from now (scaled time),
    /// at most twice per name per session. Does nothing otherwise, and never in headless runs (nothing is rendered).
    /// </summary>
    public void Capture(string name, double after = 0)
    {
        Clip(name);
        if (_captureDir is null || DisplayServer.GetName() == "headless") return;
        int n = _captures.GetValueOrDefault(name);
        if (n >= 2) return;
        _captures[name] = n + 1;
        string path = Path.Combine(_captureDir, $"{name}-{n + 1}.png");
        GetTree().CreateTimer(after).Timeout += () =>
        {
            Directory.CreateDirectory(_captureDir);
            GetViewport().GetTexture().GetImage().SavePng(path);
        };
    }

    /// <summary>
    /// Video clip marker (<c>--clip-log</c>): prints the moment's frame number and movie time. With <c>--fixed-fps 60</c>
    /// and <c>--write-movie</c>, every process frame is one movie frame, so t is exact in the recording.
    /// </summary>
    public void Clip(string name)
    {
        if (!_clipLog) return;
        ulong f = Godot.Engine.GetProcessFrames();
        GD.Print(string.Create(CultureInfo.InvariantCulture, $"[clip] {name} f={f} t={f / 60.0:0.000}"));
    }

    // ------------------------------------------------------------------ errors and args

    /// <summary>
    /// Runs UI code. An exception never leaves the booth stuck: it's logged and the game returns to the title.
    /// In autoplay it fails the check with exit code 1.
    /// </summary>
    public void Guard(Action action)
    {
        if (_failed) return;
        try
        {
            action();
        }
        catch (Exception ex)
        {
            GD.PrintErr($"[GameFlow] {ex}");
            if (Autoplay || _demoCheck > 0)
            {
                _failed = true;
                GD.PrintErr("[autoplay] FAILED");
                GetTree().Quit(1);
                return;
            }
            try { GoToTitle(); }
            catch (Exception inner) { GD.PrintErr($"[GameFlow] could not recover: {inner}"); }
        }
    }

    private void ParseArgs()
    {
        var args = OS.GetCmdlineUserArgs();
        double speed = 8;
        for (int i = 0; i < args.Length; i++)
        {
            switch (args[i])
            {
                case "--autoplay": Autoplay = true; break;
                case "--runs" when i + 1 < args.Length: _autoplayRuns = Math.Max(1, int.Parse(args[++i], CultureInfo.InvariantCulture)); break;
                case "--seed" when i + 1 < args.Length: _seedArg = ulong.Parse(args[++i], CultureInfo.InvariantCulture); break;
                case "--capture" when i + 1 < args.Length: _captureDir = args[++i]; break;
                case "--sprite-sheet" when i + 1 < args.Length: _spriteSheet = args[++i]; break;
                case "--music-dump" when i + 1 < args.Length: _musicDump = args[++i]; break;
                case "--scene-sheet" when i + 1 < args.Length: _sceneSheet = args[++i]; break;
                case "--speed" when i + 1 < args.Length: speed = double.Parse(args[++i], CultureInfo.InvariantCulture); break;
                case "--demo-check" when i + 1 < args.Length: _demoCheck = Math.Max(1, int.Parse(args[++i], CultureInfo.InvariantCulture)); break;
                case "--sound": _soundArg = true; break;
                case "--clean": _clean = true; break;
                case "--clip-log": _clipLog = true; break;
                case "--showcase": Showcase = true; break;
                case "--title-seconds" when i + 1 < args.Length: ShowcaseTitleSeconds = double.Parse(args[++i], CultureInfo.InvariantCulture); break;
                case "--user" when i + 1 < args.Length:
                    _autoplayUsers = args[++i].ToUpperInvariant().Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
                    break;
                case "--keep-saves": _keepSaves = true; break;
                case "--fullscreen": _fullscreenArg = true; break;
                case "--windowed": _fullscreenArg = false; break;
            }
        }
        if (_demoCheck > 0)
        {
            Godot.Engine.TimeScale = speed;
            GD.Print($"[demo-check] {_demoCheck} demo(s), speed x{speed.ToString(CultureInfo.InvariantCulture)}");
        }
        if (Autoplay)
        {
            Godot.Engine.TimeScale = speed;
            GD.Print($"[autoplay] {_autoplayRuns} run(s), seed {(_seedArg?.ToString(CultureInfo.InvariantCulture) ?? "clock")}, speed x{speed.ToString(CultureInfo.InvariantCulture)}");
        }
    }
}
