using Godot;
using SkySquad.Core.Meta;

namespace SkySquad.Game;

/// <summary>
/// Title: the game name, one big "tap to play" button and the booth leaderboard, which flips between ALL-TIME and
/// TODAY'S BEST by itself (tap a tab to choose). Today's board gives late visitors a fair shot at the top.
/// Left idle, <see cref="GameFlow"/> starts attract-mode demo matches from here.
/// </summary>
public partial class TitleScreen : Screen
{
    private const double TabSeconds = 6;
    private const int Rows = 5;
    private VBoxContainer _board = null!;
    private Button _allTab = null!, _todayTab = null!;
    private bool _today;
    private double _tabSince;
    private Label _logo = null!;

    public override void Enter()
    {
        var root = UiStyle.Column(24, BoxContainer.AlignmentMode.Center);
        UiStyle.Margins(this, 56).AddChild(root);

        _logo = UiStyle.Label("SKY SQUAD", UiStyle.Huge, UiStyle.Cloud9);
        _logo.AddThemeConstantOverride("outline_size", 14);
        _logo.AddThemeColorOverride("font_outline_color", new Color("07080f"));
        root.AddChild(_logo);
        root.AddChild(UiStyle.Label("You're the coach. Scout, draft, make the call. Take Cloud9 to the trophy.", UiStyle.Body, UiStyle.Dim));
        root.AddChild(UiStyle.Spacer(8));

        var play = UiStyle.Button("TAP TO PLAY", () => Flow.GoToUsername(), UiStyle.Title, new Vector2(720, 170));
        UiStyle.Frame(play, UiStyle.Gold, UiStyle.Cloud9.Darkened(0.35f), 6);
        var row = UiStyle.Row();
        row.AddChild(play);
        root.AddChild(row);
        var pulse = play.CreateTween().SetLoops();
        pulse.TweenProperty(play, "modulate", new Color(1.2f, 1.2f, 1.2f), 0.6f);
        pulse.TweenProperty(play, "modulate", Colors.White, 0.6f);
        root.AddChild(UiStyle.Spacer(8));

        var tabs = UiStyle.Row(20);
        _allTab = UiStyle.Button("ALL-TIME TOP 5", () => ShowTab(false), UiStyle.Body, new Vector2(420, 76));
        _todayTab = UiStyle.Button("TODAY'S BEST", () => ShowTab(true), UiStyle.Body, new Vector2(420, 76));
        tabs.AddChild(_allTab);
        tabs.AddChild(_todayTab);
        root.AddChild(tabs);
        _board = UiStyle.Column(10);
        _board.CustomMinimumSize = new Vector2(0, Rows * 72);
        root.AddChild(_board);
        ShowTab(false);
    }

    public override void Tick(double delta)
    {
        _logo.PivotOffset = _logo.Size / 2;
        _logo.Rotation = Mathf.Sin((float)Elapsed * 1.3f) * 0.015f;
        _logo.Scale = Vector2.One * (1 + 0.025f * Mathf.Sin((float)Elapsed * 2.1f));
        if (Elapsed - _tabSince >= TabSeconds) ShowTab(!_today);
    }

    private void ShowTab(bool today)
    {
        _today = today;
        _tabSince = Elapsed;
        UiStyle.Frame(_allTab, today ? UiStyle.PanelLight : UiStyle.Gold, today ? UiStyle.Panel : UiStyle.Cloud9.Darkened(0.4f), 4);
        UiStyle.Frame(_todayTab, today ? UiStyle.Gold : UiStyle.PanelLight, today ? UiStyle.Cloud9.Darkened(0.4f) : UiStyle.Panel, 4);
        foreach (var child in _board.GetChildren())
        {
            _board.RemoveChild(child);
            child.QueueFree();
        }
        var entries = today ? Flow.Board.TopOn(DateOnly.FromDateTime(DateTime.UtcNow), Rows) : Flow.Board.Top(Rows);
        if (entries.Count == 0)
            _board.AddChild(UiStyle.Label(today ? "No runs today yet. Set the bar!" : "No runs yet. Be the first!", UiStyle.Body, UiStyle.Dim));
        for (int i = 0; i < entries.Count; i++)
        {
            var line = LeaderboardRow(i + 1, entries[i], highlight: false, 1100);
            _board.AddChild(line);
            Juice.PopIn(line, 0.2f, 0.05f * i);
        }
    }

    public override void AutoplayTick()
    {
        if (Elapsed > 0.5) Flow.GoToUsername();
    }

    /// <summary>One leaderboard line: rank, name, furthest stage, score. Shared with the run-end screen.</summary>
    public static Control LeaderboardRow(int rank, LeaderboardEntry e, bool highlight, float width)
    {
        var colour = highlight ? UiStyle.Gold : UiStyle.Text;
        var panel = UiStyle.PanelBox(highlight ? UiStyle.PanelLight : UiStyle.Panel, highlight ? UiStyle.Gold : UiStyle.PanelLight, highlight ? 4 : 2);
        panel.CustomMinimumSize = new Vector2(width, 0);
        panel.SizeFlagsHorizontal = SizeFlags.ShrinkCenter;
        var row = UiStyle.Row(24, BoxContainer.AlignmentMode.Begin);
        panel.AddChild(row);
        Add(row, $"#{rank}", 90, colour);
        Add(row, e.Name, 260, colour);
        Add(row, e.Champion ? "CHAMPION" : e.FurthestStageName, width - 640, e.Champion ? UiStyle.Gold : UiStyle.Dim);
        Add(row, e.Score.ToString("N0", System.Globalization.CultureInfo.InvariantCulture), 160, colour, HorizontalAlignment.Right);
        return panel;

        static void Add(HBoxContainer row, string text, float width, Color c, HorizontalAlignment align = HorizontalAlignment.Left)
        {
            var label = UiStyle.Label(text, UiStyle.Body, c, align);
            label.CustomMinimumSize = new Vector2(width, 0);
            label.ClipText = true;
            row.AddChild(label);
        }
    }
}
