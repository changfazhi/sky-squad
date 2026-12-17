using Godot;
using SkySquad.Core.Meta;
using SkySquad.Game.Battle;

namespace SkySquad.Game;

/// <summary>
/// Title: the game name, one big "tap to play" button and the booth leaderboard, which flips between ALL-TIME and
/// TODAY'S BEST by itself (tap a tab to choose). Today's board gives late visitors a fair shot at the top.
/// Left idle, <see cref="GameFlow"/> starts attract-mode demo matches from here.
/// Phase 6b: an original pixel CLOUD9 wordmark, and legend chibi tributes (Jensen, Hai, Sneaky in a rotating cosplay,
/// and a rotating fourth legend) hopping on both sides with speech bubbles of their quips.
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
    private const float ChibiScale = 4;
    private readonly List<(TextureRect Sprite, Label Name, PanelContainer Bubble, Label Text, string Handle)> _buddies = [];
    private double _nextLine = 1.0, _nextOutfit = 3.0;
    private int _speaker, _sneakyLook, _guestIndex;
    private static readonly string[] Guests = ["Meteos", "Svenskeren", "LemonNation", "Fudge", "Nisqy", "Blaber", "Zven"];

    public override void Enter()
    {
        var root = UiStyle.Column(14, BoxContainer.AlignmentMode.Center);
        UiStyle.Margins(this, 32).AddChild(root);

        // Original pixel wordmark: a cloud and CLOUD9 in team blue (not the real logo file).
        var mark = UiStyle.Row(18);
        var cloud = new TextureRect { Texture = PixelArt.CloudMark(), TextureFilter = TextureFilterEnum.Nearest,
            CustomMinimumSize = new Vector2(64 * 2.5f, 34 * 2.5f), StretchMode = TextureRect.StretchModeEnum.Scale, ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize };
        mark.AddChild(cloud);
        var word = UiStyle.Label("CLOUD9", UiStyle.Title + 8, UiStyle.Cloud9);
        word.AddThemeConstantOverride("outline_size", 12);
        word.AddThemeColorOverride("font_outline_color", new Color("07080f"));
        mark.AddChild(word);
        root.AddChild(mark);
        _logo = UiStyle.Label("SKY SQUAD", UiStyle.Huge - 20, UiStyle.Gold);
        _logo.AddThemeConstantOverride("outline_size", 14);
        _logo.AddThemeColorOverride("font_outline_color", new Color("07080f"));
        root.AddChild(_logo);
        root.AddChild(UiStyle.Label("You're the coach. Scout, draft, make the call. Take Cloud9 to the trophy.", UiStyle.Body, UiStyle.Dim));
        var play = UiStyle.Button("TAP TO PLAY", () => Flow.GoToUsername(), UiStyle.Title, new Vector2(720, 140));
        UiStyle.Frame(play, UiStyle.Gold, UiStyle.Cloud9.Darkened(0.35f), 6);
        var row = UiStyle.Row();
        row.AddChild(play);
        root.AddChild(row);
        var pulse = play.CreateTween().SetLoops();
        pulse.TweenProperty(play, "modulate", new Color(1.2f, 1.2f, 1.2f), 0.6f);
        pulse.TweenProperty(play, "modulate", Colors.White, 0.6f);

        var tabs = UiStyle.Row(20);
        _allTab = UiStyle.Button("ALL-TIME TOP 5", () => ShowTab(false), UiStyle.Body, new Vector2(420, 76));
        _todayTab = UiStyle.Button("TODAY'S BEST", () => ShowTab(true), UiStyle.Body, new Vector2(420, 76));
        tabs.AddChild(_allTab);
        tabs.AddChild(_todayTab);
        root.AddChild(tabs);
        _board = UiStyle.Column(10);
        _board.CustomMinimumSize = new Vector2(0, Rows * 70);
        root.AddChild(_board);
        ShowTab(false);

        // Legend chibis: two on each side of the leaderboard.
        AddBuddy("Jensen", "jersey", 60, 560);
        AddBuddy("Hai", "captain", 230, 640);
        AddBuddy("Sneaky", PixelArt.CosplayRotation[0], 1520, 640);
        AddBuddy(Guests[0], Flow.Data.Legend(Guests[0])?.Outfit ?? "jersey", 1690, 560);
    }

    private void AddBuddy(string handle, string outfit, float x, float y)
    {
        var sprite = new TextureRect
        {
            Texture = PixelArt.Legend(handle, outfit), TextureFilter = TextureFilterEnum.Nearest,
            StretchMode = TextureRect.StretchModeEnum.Scale, ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            Size = new Vector2(PixelArt.UnitW, PixelArt.UnitH) * ChibiScale, Position = new Vector2(x, y), MouseFilter = MouseFilterEnum.Ignore,
        };
        AddChild(sprite);
        var name = UiStyle.Label(handle, UiStyle.Small, UiStyle.Gold);
        name.AddThemeConstantOverride("outline_size", 8);
        name.AddThemeColorOverride("font_outline_color", new Color("07080f"));
        name.Size = new Vector2(sprite.Size.X, 30);
        name.Position = new Vector2(x, y + sprite.Size.Y - 6);
        AddChild(name);
        var bubble = new PanelContainer { MouseFilter = MouseFilterEnum.Ignore, Visible = false };
        bubble.AddThemeStyleboxOverride("panel", UiStyle.Box(new Color("f2f6ff"), new Color("0b0b16"), 3, 0, 8));
        var text = UiStyle.Wrapped("", UiStyle.Small - 4, new Color("0b0b16"));
        text.CustomMinimumSize = new Vector2(230, 0);
        bubble.AddChild(text);
        AddChild(bubble);
        _buddies.Add((sprite, name, bubble, text, handle));
    }

    /// <summary>Hop, talk in turn, and swap Sneaky's cosplay and the guest legend now and then.</summary>
    private void TickBuddies()
    {
        float t = (float)Elapsed;
        for (int i = 0; i < _buddies.Count; i++)
        {
            var b = _buddies[i];
            float hop = Mathf.Max(0, Mathf.Sin(t * 3.2f + i * 1.7f)) * 14f;
            var baseY = b.Name.Position.Y - b.Sprite.Size.Y + 6;
            b.Sprite.Position = new Vector2(b.Sprite.Position.X, baseY - hop);
            b.Bubble.ResetSize();
            b.Bubble.Position = new Vector2(b.Sprite.Position.X + b.Sprite.Size.X / 2 - b.Bubble.Size.X / 2, baseY - b.Bubble.Size.Y - 4);
        }
        if (Elapsed >= _nextLine)
        {
            _nextLine = Elapsed + 3.2;
            foreach (var b in _buddies) b.Bubble.Visible = false;
            var who = _buddies[_speaker++ % _buddies.Count];
            var legend = Flow.Data.Legend(who.Handle);
            who.Text.Text = legend is null ? "" : (_speaker / _buddies.Count % 2 == 0 ? legend.BurstQuote : legend.Quip);
            who.Bubble.Visible = who.Text.Text.Length > 0;
            if (who.Bubble.Visible) Juice.PopIn(who.Bubble, 0.18f);
        }
        if (Elapsed >= _nextOutfit)
        {
            _nextOutfit = Elapsed + 3.0;
            var sneaky = _buddies[2];
            sneaky.Sprite.Texture = PixelArt.Legend("Sneaky", PixelArt.CosplayRotation[++_sneakyLook % PixelArt.CosplayRotation.Length]);
            Juice.Punch(sneaky.Sprite, 1.15f);
            if (_sneakyLook % 2 == 0)
            {
                // Every other swap, a different legend drops by on the far right.
                string guest = Guests[++_guestIndex % Guests.Length];
                var g = _buddies[3];
                g.Sprite.Texture = PixelArt.Legend(guest, Flow.Data.Legend(guest)?.Outfit ?? "jersey");
                g.Name.Text = guest;
                _buddies[3] = g with { Handle = guest };
            }
        }
    }

    public override void Tick(double delta)
    {
        _logo.PivotOffset = _logo.Size / 2;
        _logo.Rotation = Mathf.Sin((float)Elapsed * 1.3f) * 0.015f;
        _logo.Scale = Vector2.One * (1 + 0.025f * Mathf.Sin((float)Elapsed * 2.1f));
        if (Elapsed - _tabSince >= TabSeconds) ShowTab(!_today);
        TickBuddies();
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
        // Names saved before a blocklist update are hidden on the public screen.
        Add(row, PlayerName.TryNormalize(e.Name, out _, out _) ? e.Name : "[hidden]", 260, colour);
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
