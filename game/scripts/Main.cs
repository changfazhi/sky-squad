using Godot;
using SkySquad.Core;
using SkySquad.Core.Caster;
using SkySquad.Core.Data;
using SkySquad.Core.Models;
using SkySquad.Core.Sim;
using Side = SkySquad.Core.Models.Side;

namespace SkySquad.Game;

/// <summary>
/// M0/M1 vertical slice: simulates a match with SkySquad.Core, plays the event log back over ~20 seconds,
/// and pauses for each shotcall with a 5-second timer. All UI is built in code with placeholder styling.
/// </summary>
public partial class Main : Control
{
    private const double MinutesPerSecond = 1.6; // ~30 game minutes in ~20 seconds
    private const double ShotcallSeconds = 5.0;

    private readonly GameData _data = GameData.Default;
    private MatchSim? _sim;
    private MatchSetup? _setup;
    private readonly Queue<MatchEvent> _pending = new();
    private double _playbackMinute;
    private double _shotcallTimer;
    private readonly int[] _kills = new int[2]; // [Blue, Red]

    private Label _title = null!;
    private Label _score = null!;
    private RichTextLabel _log = null!;
    private Label _question = null!;
    private Button _optionA = null!;
    private Button _optionB = null!;
    private Button _newMatch = null!;

    public override void _Ready()
    {
        BuildUi();
        StartMatch();
    }

    public override void _Process(double delta)
    {
        if (_sim is null || _setup is null) return;

        if (_sim.PendingShotcall is { } prompt && _pending.Count == 0)
        {
            _shotcallTimer -= delta;
            _question.Text = $"{prompt.Question}   {Math.Ceiling(_shotcallTimer)}";
            if (_shotcallTimer <= 0) Answer(prompt.TimeoutOption, timedOut: true);
            return;
        }

        _playbackMinute += delta * MinutesPerSecond;
        while (_pending.Count > 0 && _pending.Peek().Minute <= _playbackMinute)
            Show(_pending.Dequeue());

        if (_pending.Count == 0 && _sim.PendingShotcall is { } next)
        {
            _shotcallTimer = ShotcallSeconds;
            _optionA.Text = $"A: {next.LabelA}";
            _optionB.Text = $"B: {next.LabelB}";
            SetShotcallVisible(true);
        }
    }

    private void StartMatch()
    {
        ulong seed = (ulong)DateTime.UtcNow.Ticks;
        _setup = QuickMatch.Create(_data, seed, _data.Stage("promotion"));
        _sim = new MatchSim(_setup, _data);
        _pending.Clear();
        _playbackMinute = 0;
        _kills[0] = _kills[1] = 0;
        _log.Clear();
        _title.Text = $"{_setup.Blue.Name}  vs  {_setup.Red.Name}";
        _log.AppendText($"[color=gray]Seed {seed}[/color]\n");
        AppendComp(_setup.Blue, _setup.BlueComp);
        AppendComp(_setup.Red, _setup.RedComp);
        SetShotcallVisible(false);
        _newMatch.Visible = false;
        Enqueue(_sim.Advance());
    }

    private void Answer(ShotcallOption option, bool timedOut)
    {
        if (_sim is null) return;
        SetShotcallVisible(false);
        _sim.Choose(option, timedOut);
        Enqueue(_sim.Advance());
    }

    private void Enqueue(IEnumerable<MatchEvent> events)
    {
        foreach (var e in events) _pending.Enqueue(e);
    }

    private void Show(MatchEvent e)
    {
        switch (e)
        {
            case LaneKill k: _kills[(int)k.Side]++; break;
            case TeamFight f:
                _kills[(int)f.Winner] += f.WinnerKills;
                _kills[(int)f.Winner.Opponent()] += f.LoserKills;
                break;
        }
        _score.Text = $"{_setup!.Blue.Name} {_kills[0]} - {_kills[1]} {_setup.Red.Name}  |  Gold {e.BlueGold:N0} - {e.RedGold:N0}  |  {e.Minute}'";
        string color = e switch
        {
            MatchEnded m => m.Winner == Side.Blue ? "#6fd3ff" : "#ff7a7a",
            TeamFight or ObjectiveTaken or CoreDestroyed => "#ffd36f",
            ShotcallMade => "#b48cff",
            _ => "white",
        };
        _log.AppendText($"[color={color}]{e.Minute,2}'  {EventText.Describe(e, _setup!)}[/color]\n");
        if (e is MatchEnded end)
        {
            _score.Text = $"{_setup.TeamOf(end.Winner).Name} WIN!   Kills {end.BlueKills} - {end.RedKills}";
            _newMatch.Visible = true;
        }
    }

    private void AppendComp(Team team, TeamComp comp)
    {
        _log.AppendText($"[b]{team.Name}[/b]: {string.Join(", ", Roles.All.Select(r => $"{team[r].Handle} ({comp[r].Name})"))}\n");
    }

    private void SetShotcallVisible(bool visible)
    {
        _question.Visible = _optionA.Visible = _optionB.Visible = visible;
    }

    private void BuildUi()
    {
        var bg = new ColorRect { Color = new Color("0b1d33") };
        bg.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        AddChild(bg);

        var root = new VBoxContainer();
        root.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        root.AddThemeConstantOverride("separation", 16);
        AddChild(root);

        var margin = new MarginContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
        foreach (var side in new[] { "left", "right", "top", "bottom" }) margin.AddThemeConstantOverride($"margin_{side}", 48);
        root.AddChild(margin);

        var column = new VBoxContainer();
        column.AddThemeConstantOverride("separation", 16);
        margin.AddChild(column);

        _title = BigLabel(56);
        _score = BigLabel(36);
        column.AddChild(_title);
        column.AddChild(_score);

        _log = new RichTextLabel { BbcodeEnabled = true, ScrollFollowing = true, SizeFlagsVertical = SizeFlags.ExpandFill };
        _log.AddThemeFontSizeOverride("normal_font_size", 28);
        _log.AddThemeFontSizeOverride("bold_font_size", 28);
        column.AddChild(_log);

        _question = BigLabel(44);
        column.AddChild(_question);

        var buttons = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        buttons.AddThemeConstantOverride("separation", 48);
        column.AddChild(buttons);
        _optionA = BigButton(buttons, () => Answer(ShotcallOption.A, false));
        _optionB = BigButton(buttons, () => Answer(ShotcallOption.B, false));
        _newMatch = BigButton(buttons, StartMatch);
        _newMatch.Text = "New match";
    }

    private static Label BigLabel(int size)
    {
        var label = new Label { HorizontalAlignment = HorizontalAlignment.Center };
        label.AddThemeFontSizeOverride("font_size", size);
        return label;
    }

    private static Button BigButton(Container parent, Action onPressed)
    {
        var button = new Button { CustomMinimumSize = new Vector2(520, 110) };
        button.AddThemeFontSizeOverride("font_size", 40);
        button.Pressed += onPressed;
        parent.AddChild(button);
        return button;
    }
}
