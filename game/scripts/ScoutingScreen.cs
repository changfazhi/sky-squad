using Godot;
using SkySquad.Core.Models;

namespace SkySquad.Game;

/// <summary>
/// Solo Queue Scouting: 3 candidates per role, pick one per role, then LOCK IN. Cloud9 legends get a gold frame
/// and their quip. When the timer runs out every empty role gets its strongest candidate.
/// </summary>
public partial class ScoutingScreen : Screen
{
    private readonly Dictionary<string, Button> _cards = new();
    private int _showcasePicks;
    private int _cursorFor = -1;
    private Label _timer = null!;
    private Label _count = null!;
    private Button _lockIn = null!;
    private bool _done;

    public override void Enter()
    {
        var root = UiStyle.Column(14);
        UiStyle.Margins(this, 32).AddChild(root);

        root.AddChild(UiStyle.Label("SCOUTING: pick one player per role", UiStyle.Big, UiStyle.Cloud9));

        var columns = UiStyle.Row(18);
        columns.SizeFlagsVertical = SizeFlags.ExpandFill;
        root.AddChild(columns);
        foreach (var role in Roles.All)
        {
            var col = UiStyle.Column(12);
            col.AddChild(UiStyle.Label(UiStyle.RoleName(role), UiStyle.Body, UiStyle.Text));
            foreach (var p in Flow.Run!.ScoutingPool.Where(p => p.Role == role))
                col.AddChild(_cards[p.Id] = PlayerCard(p));
            columns.AddChild(col);
        }

        var footer = UiStyle.Row(48);
        _timer = UiStyle.Label("", UiStyle.Title, UiStyle.Gold);
        _timer.CustomMinimumSize = new Vector2(120, 0);
        footer.AddChild(_timer);
        _count = UiStyle.Label("", UiStyle.Body, UiStyle.Dim);
        footer.AddChild(_count);
        _lockIn = UiStyle.Button("LOCK IN", LockIn, UiStyle.Big, new Vector2(480, 96));
        UiStyle.Frame(_lockIn, UiStyle.Gold, UiStyle.Cloud9.Darkened(0.35f), 5);
        footer.AddChild(_lockIn);
        root.AddChild(footer);
        Refresh();
    }

    public override void Tick(double delta)
    {
        double left = Flow.Pacing.ScoutingTimer - Elapsed;
        _timer.Text = UiStyle.Seconds(left);
        if (left <= 0 && !_done)
        {
            _done = true;
            Flow.Set(Flow.Engine.AutoScout(Flow.Run!));
        }
    }

    public override void AutoplayTick()
    {
        if (_done) return;
        if (Flow.Showcase)
        {
            // Video: pick one role at a time with a visible press, then LOCK IN.
            // The drawn cursor glides to each card and taps it, then taps LOCK IN.
            int i = _showcasePicks;
            if (i < Roles.All.Length)
            {
                double at = 1.0 + 0.7 * i;
                var id = Flow.Run!.ScoutingPool.Where(p => p.Role == Roles.All[i]).MaxBy(p => p.Stats.Overall)!.Id;
                if (_cursorFor != i && Elapsed >= at - 0.45 && _cards.TryGetValue(id, out var target))
                {
                    _cursorFor = i;
                    Flow.Cursor.MoveTo(ShowcaseCursor.CentreOf(target), 0.38);
                }
                if (Elapsed >= at)
                {
                    Flow.Cursor.Click();
                    Pick(id);
                    if (_cards.TryGetValue(id, out var card)) Juice.Punch(card, 1.12f);
                    _showcasePicks++;
                }
                return;
            }
            double lockAt = 1.0 + Roles.All.Length * 0.7 + 0.6;
            if (_cursorFor != -2 && Elapsed >= lockAt - 0.5)
            {
                _cursorFor = -2;
                Flow.Cursor.MoveTo(ShowcaseCursor.CentreOf(_lockIn), 0.42);
            }
            if (Elapsed >= lockAt)
            {
                Flow.Cursor.Click();
                Juice.Punch(_lockIn, 1.15f);
                LockIn();
            }
            return;
        }
        if (Elapsed < HumanDelay(Flow.Pacing.ScoutingTimer)) return;
        foreach (var role in Roles.All)
            Pick(Flow.Run!.ScoutingPool.Where(p => p.Role == role).MaxBy(p => p.Stats.Overall)!.Id);
        LockIn();
    }

    private void Pick(string playerId)
    {
        if (_done) return;
        Flow.Set(Flow.Engine.PickScout(Flow.Run!, playerId));
        Refresh();
    }

    private void LockIn()
    {
        if (_done || !Flow.Engine.ScoutingComplete(Flow.Run!)) return;
        _done = true;
        Flow.Set(Flow.Engine.FinishScouting(Flow.Run!));
    }

    private void Refresh()
    {
        var run = Flow.Run!;
        foreach (var p in run.ScoutingPool)
        {
            bool picked = run.ScoutPicks.Contains(p.Id);
            var border = p.IsLegend ? UiStyle.Gold : picked ? UiStyle.Text : UiStyle.TierColour(p.Tier).Darkened(0.3f);
            UiStyle.Frame(_cards[p.Id], border, picked ? UiStyle.Cloud9.Darkened(0.25f) : UiStyle.Panel, picked || p.IsLegend ? 6 : 3);
        }
        _count.Text = $"{run.ScoutPicks.Count}/5 picked";
        _lockIn.Disabled = !Flow.Engine.ScoutingComplete(run);
    }

    private Button PlayerCard(Player p)
    {
        var card = UiStyle.Button("", () => Pick(p.Id), UiStyle.Body, new Vector2(345, 250));
        var box = UiStyle.Column(2);
        box.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        box.OffsetLeft = box.OffsetTop = 14;
        box.OffsetRight = box.OffsetBottom = -14;
        box.MouseFilter = MouseFilterEnum.Ignore;
        card.AddChild(box);

        Add(UiStyle.Label(p.Handle, UiStyle.Body + 4, p.IsLegend ? UiStyle.Gold : UiStyle.Text, HorizontalAlignment.Left));
        Add(UiStyle.Label($"{(p.IsLegend ? "C9 LEGEND" : p.Tier.ToString().ToUpperInvariant())}   OVR {p.Stats.Overall:0}", UiStyle.Small,
            p.IsLegend ? UiStyle.Gold : UiStyle.TierColour(p.Tier), HorizontalAlignment.Left));
        Add(UiStyle.Label($"MEC {p.Stats.Mechanics} MAC {p.Stats.Macro} TM {p.Stats.Teamwork} MEN {p.Stats.Mentality}", UiStyle.Small - 4, UiStyle.Dim, HorizontalAlignment.Left));
        if (p.Traits.Count > 0)
            Add(UiStyle.Label(string.Join(", ", p.Traits), UiStyle.Small, UiStyle.Text, HorizontalAlignment.Left));
        if (p.Quip is { } quip)
            Add(UiStyle.Wrapped($"\"{quip}\"", UiStyle.Small - 4, UiStyle.Gold, HorizontalAlignment.Left));
        return card;

        void Add(Label label)
        {
            label.MouseFilter = MouseFilterEnum.Ignore;
            label.ClipText = label.AutowrapMode == TextServer.AutowrapMode.Off;
            box.AddChild(label);
        }
    }
}
