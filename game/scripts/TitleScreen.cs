using Godot;
using SkySquad.Core.Meta;
using SkySquad.Game.Battle;

namespace SkySquad.Game;

/// <summary>
/// Title: the game name, one big "tap to play" button and the booth leaderboard, which flips between ALL-TIME and
/// TODAY'S BEST by itself (tap a tab to choose). Today's board gives late visitors a fair shot at the top.
/// Left idle, <see cref="GameFlow"/> starts attract-mode demo matches from here.
/// Phase 6b: an original pixel CLOUD9 wordmark, and legend chibi tributes (Jensen, Hai, Sneaky in a rotating cosplay,
/// and a rotating fourth legend) hopping on both sides with speech bubbles of their quips. Tap a legend and they
/// jump, spin and say one of their own lines (rosters.json pokeLines).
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
    private int _speaker, _sneakyLook, _guestIndex, _pokes;
    private readonly Dictionary<TextureRect, double> _pokedAt = new();
    private Button _clear = null!;
    private Button _play = null!;
    private int _cursorMovedFor = -1;
    private bool _cursorToPlay;
    private double _clearArmedUntil = -1;
    private const double ClearConfirmSeconds = 3;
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
        _play = play;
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
        // Staff button: small, in the corner, and it needs a second tap within 3 s, so a player can't wipe it by accident.
        _clear = UiStyle.Button("CLEAR LEADERBOARD", ArmOrClear, UiStyle.Small, new Vector2(330, 60));
        _clear.SetAnchorsAndOffsetsPreset(LayoutPreset.BottomRight);
        _clear.OffsetLeft = -330 - 24;
        _clear.OffsetTop = -60 - 24;
        _clear.OffsetRight = -24;
        _clear.OffsetBottom = -24;
        _clear.Modulate = new Color(1, 1, 1, 0.55f);
        AddChild(_clear);
        Flow.Capture("title", 2.2);
    }

    /// <summary>First tap arms the button (TAP AGAIN TO CLEAR); a second tap within 3 s empties the leaderboard.</summary>
    private void ArmOrClear()
    {
        if (Elapsed > _clearArmedUntil)
        {
            _clearArmedUntil = Elapsed + ClearConfirmSeconds;
            _clear.Text = "TAP AGAIN TO CLEAR";
            _clear.Modulate = Colors.White;
            UiStyle.Frame(_clear, UiStyle.Bad, UiStyle.Bad.Darkened(0.6f), 4);
            Juice.Punch(_clear, 1.1f);
            return;
        }
        Flow.Board.Clear();
        DisarmClear();
        _clear.Text = "LEADERBOARD CLEARED";
        Flow.Sound.Play(Audio.Sfx.BadCall);
        ShowTab(_today);
    }

    private void DisarmClear()
    {
        _clearArmedUntil = -1;
        _clear.Modulate = new Color(1, 1, 1, 0.55f);
        UiStyle.Frame(_clear, UiStyle.PanelLight, UiStyle.Panel, 4);
    }

    private void AddBuddy(string handle, string outfit, float x, float y)
    {
        var sprite = new TextureRect
        {
            Texture = PixelArt.Legend(handle, outfit), TextureFilter = TextureFilterEnum.Nearest,
            StretchMode = TextureRect.StretchModeEnum.Scale, ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            Size = new Vector2(PixelArt.UnitW, PixelArt.UnitH) * ChibiScale, Position = new Vector2(x, y), MouseFilter = MouseFilterEnum.Stop,
            MouseDefaultCursorShape = CursorShape.PointingHand,
        };
        sprite.PivotOffset = sprite.Size / 2;
        sprite.GuiInput += e =>
        {
            if (e is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left } or InputEventScreenTouch { Pressed: true })
                Flow.Guard(() => Poke(sprite));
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

    /// <summary>
    /// A tap on a legend: a big jump with a spin and a squash on landing, a "!" pop, a sound, and one of their own
    /// lines in their bubble (held a little longer than the idle chatter). Taps also count as activity for attract mode.
    /// </summary>
    private void Poke(TextureRect sprite)
    {
        int i = _buddies.FindIndex(b => b.Sprite == sprite);
        if (i < 0 || (_pokedAt.TryGetValue(sprite, out var at) && Elapsed - at < 0.45)) return;
        _pokedAt[sprite] = Elapsed;
        var who = _buddies[i];
        var legend = Flow.Data.Legend(who.Handle);
        var lines = legend?.PokeLines is { Count: > 0 } own ? own : legend is null ? [] : [legend.Quip, legend.BurstQuote];
        string line = lines.Count == 0 ? "Hi coach!" : lines[_pokes++ % lines.Count];

        foreach (var b in _buddies) b.Bubble.Visible = false;
        who.Text.Text = line;
        who.Bubble.Visible = true;
        Juice.PopIn(who.Bubble, 0.18f);
        _nextLine = Elapsed + 3.5; // the idle chatter waits so the reply stays up

        // Spin and squash (the jump height comes from TickBuddies via _pokedAt).
        var t = sprite.CreateTween();
        t.TweenProperty(sprite, "rotation", Mathf.Tau * (i % 2 == 0 ? 1 : -1), 0.45f).From(0f).SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.Out);
        t.TweenProperty(sprite, "scale", new Vector2(1.25f, 0.8f), 0.08f);
        t.TweenProperty(sprite, "scale", Vector2.One, 0.18f).SetTrans(Tween.TransitionType.Back).SetEase(Tween.EaseType.Out);
        t.TweenCallback(Callable.From(() => sprite.Rotation = 0));

        var bang = UiStyle.Label("!", UiStyle.Title, UiStyle.Gold);
        bang.AddThemeConstantOverride("outline_size", 10);
        bang.AddThemeColorOverride("font_outline_color", new Color("07080f"));
        bang.MouseFilter = MouseFilterEnum.Ignore;
        bang.Position = sprite.Position + new Vector2(sprite.Size.X - 30, -10);
        AddChild(bang);
        var bt = bang.CreateTween();
        bt.TweenProperty(bang, "position:y", bang.Position.Y - 60, 0.6f).SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.Out);
        bt.Parallel().TweenProperty(bang, "modulate:a", 0f, 0.6f).SetDelay(0.2f);
        bt.TweenCallback(Callable.From(bang.QueueFree));
        Flow.Sound.Play(Audio.Sfx.Hit, 1.3f + 0.1f * (i % 3));
    }

    /// <summary>Hop, talk in turn, and swap Sneaky's cosplay and the guest legend now and then.</summary>
    private void TickBuddies()
    {
        float t = (float)Elapsed;
        for (int i = 0; i < _buddies.Count; i++)
        {
            var b = _buddies[i];
            float hop = Mathf.Max(0, Mathf.Sin(t * 3.2f + i * 1.7f)) * 14f;
            if (_pokedAt.TryGetValue(b.Sprite, out var poked) && Elapsed - poked < 0.5)
                hop = Mathf.Sin((float)(Elapsed - poked) / 0.5f * Mathf.Pi) * 90f; // the tap's big jump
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
        if (_clearArmedUntil > 0 && Elapsed > _clearArmedUntil)
        {
            DisarmClear();
            _clear.Text = "CLEAR LEADERBOARD";
        }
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

    /// <summary>
    /// Video showcase: Jensen, Sneaky and Hai get a tap in turn (the real Poke path), then TAP TO PLAY. A longer title
    /// (<c>--title-seconds</c>) keeps tapping a legend every 5 s.
    /// </summary>
    private static readonly (double At, int Buddy)[] ShowcasePokes = [(4.5, 0), (8.0, 2), (11.5, 1)];
    private static readonly int[] LaterPokes = [3, 0, 2, 1];
    private int _showcasePoke;

    public override void AutoplayTick()
    {
        if (!Flow.Showcase)
        {
            if (Elapsed > 0.5) Flow.GoToUsername();
            return;
        }
        int n = _showcasePoke;
        var (at, buddy) = n < ShowcasePokes.Length ? ShowcasePokes[n] : (16.5 + 5.0 * (n - ShowcasePokes.Length), LaterPokes[(n - ShowcasePokes.Length) % LaterPokes.Length]);
        if (n != _cursorMovedFor && Elapsed >= at - 0.6 && at <= Flow.ShowcaseTitleSeconds - 2.5)
        {
            _cursorMovedFor = n;
            Flow.Cursor.MoveTo(ShowcaseCursor.CentreOf(_buddies[buddy].Sprite), 0.5);
        }
        if (Elapsed >= at && at <= Flow.ShowcaseTitleSeconds - 2.5)
        {
            _showcasePoke++;
            Flow.Cursor.Click();
            Flow.Clip($"title-poke-{_buddies[buddy].Handle}");
            Poke(_buddies[buddy].Sprite);
        }
        if (!_cursorToPlay && Elapsed > Flow.ShowcaseTitleSeconds - 0.7)
        {
            _cursorToPlay = true;
            Flow.Cursor.MoveTo(ShowcaseCursor.CentreOf(_play), 0.55);
        }
        if (Elapsed > Flow.ShowcaseTitleSeconds)
        {
            Flow.Cursor.Click();
            Juice.Punch(_play, 1.08f);
            Flow.GoToUsername();
        }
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
