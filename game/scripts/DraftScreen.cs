using Godot;
using SkySquad.Core.Draft;
using SkySquad.Core.Models;
using Side = SkySquad.Core.Models.Side;
using SkySquad.Core.Run;

namespace SkySquad.Game;

/// <summary>
/// Draft, for the run's first match only (pick a hero per role from the legal options; the AI answers for the
/// opponent). Later matches keep the comp without a prompt (GameFlow.Route). A timeout auto-picks the rest.
/// Phase 6b: a draining timer bar (red and ticking in the last 5 s), a "YOUR PICK" banner, and on every hero button
/// what it beats and loses to, plus COUNTER! / RISKY / synergy badges and a BEST PICK star (<see cref="DraftHints"/>).
/// </summary>
public partial class DraftScreen : Screen
{
    private bool _done;
    private readonly Dictionary<string, Button> _heroButtons = new();
    private int _cursorFor = -1;
    private double _fullStartedAt;
    private Label _timer = null!;
    private ProgressBar _timerBar = null!;
    private int _lastTick = -1;
    private VBoxContainer _body = null!;

    public override void Enter()
    {
        Flow.NoteFullDraft();

        var root = UiStyle.Column(16);
        UiStyle.Margins(this, 40).AddChild(root);
        var run = Flow.Run!;
        var stage = Flow.Engine.StageOf(run);

        var header = UiStyle.Row(24, BoxContainer.AlignmentMode.Begin);
        var title = UiStyle.Label($"GAME {UiStyle.GameNumber(run)}   {stage.Name.ToUpperInvariant()}   vs   {run.Series!.Opponent.Name.ToUpperInvariant()}", UiStyle.Big, UiStyle.Text, HorizontalAlignment.Left);
        title.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        header.AddChild(title);
        _timer = UiStyle.Label("", UiStyle.Title, UiStyle.Gold, HorizontalAlignment.Right);
        header.AddChild(_timer);
        root.AddChild(header);
        _timerBar = new ProgressBar { MinValue = 0, MaxValue = 1, Value = 1, ShowPercentage = false, CustomMinimumSize = new Vector2(0, 26) };
        _timerBar.AddThemeStyleboxOverride("fill", UiStyle.PixelBox(UiStyle.Gold, UiStyle.Gold, 0, padding: 0, shadow: false));
        root.AddChild(_timerBar);
        root.AddChild(UiStyle.Label($"{UiStyle.Format(stage)}    {UiStyle.Stakes(stage, run.Lives)}", UiStyle.Body,
            stage.LossRule == LossRule.EndRun ? UiStyle.Bad : UiStyle.Dim, HorizontalAlignment.Left));

        _body = UiStyle.Column(16);
        _body.SizeFlagsVertical = SizeFlags.ExpandFill;
        root.AddChild(_body);
        Rebuild();
        ShowSynergyFlash();
    }

    private Control? _flash;

    /// <summary>The card just picked completed a tag synergy: flash its name over this screen (input still goes through).</summary>
    private void ShowSynergyFlash()
    {
        var tags = Flow.SynergyFlash;
        Flow.SynergyFlash = [];
        if (tags.Count == 0) return;
        var col = UiStyle.Column(10, BoxContainer.AlignmentMode.Center);
        col.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        col.MouseFilter = MouseFilterEnum.Ignore;
        foreach (var syn in Flow.Data.TagSynergies.Where(s => tags.Contains(s.Tag)))
        {
            var panel = UiStyle.PanelBox(UiStyle.Panel, UiStyle.Gold, 6);
            panel.MouseFilter = MouseFilterEnum.Ignore;
            var inner = UiStyle.Column(6);
            inner.MouseFilter = MouseFilterEnum.Ignore;
            inner.AddChild(UiStyle.Label($"SYNERGY! {syn.Name.ToUpperInvariant()}", UiStyle.Title, UiStyle.Gold));
            inner.AddChild(UiStyle.Label($"{syn.Count}x {syn.Tag} cards:  {syn.Description}", UiStyle.Body, UiStyle.Text));
            panel.AddChild(inner);
            var row = UiStyle.Row();
            row.MouseFilter = MouseFilterEnum.Ignore;
            row.AddChild(panel);
            col.AddChild(row);
        }
        AddChild(col);
        _flash = col;
        Flow.Sound.Play(Audio.Sfx.Synergy);
        Juice.PopIn(col, 0.3f);
    }

    public override void Tick(double delta)
    {
        if (_flash is not null)
        {
            // Pulse for a moment, then fade out.
            float t = (float)Elapsed;
            _flash.Modulate = new Color(1, 1, 1, t < 1.2f ? 0.75f + 0.25f * Mathf.Sin(t * 14f) : Math.Max(0, 1 - (t - 1.2f) / 0.4f));
            if (t > 1.6f) { _flash.QueueFree(); _flash = null; }
        }
        if (_done) return;
        double total = Flow.Pacing.DraftTimer;
        double left = total - (Elapsed - _fullStartedAt);
        _timer.Text = UiStyle.Seconds(left);
        _timerBar.Value = Math.Clamp(left / total, 0, 1);
        bool hurry = left <= 5;
        var colour = hurry ? UiStyle.Bad : UiStyle.Gold;
        _timer.AddThemeColorOverride("font_color", colour);
        _timerBar.AddThemeStyleboxOverride("fill", UiStyle.PixelBox(colour, colour, 0, padding: 0, shadow: false));
        int whole = (int)Math.Ceiling(left);
        if (hurry && whole != _lastTick && whole > 0)
        {
            _lastTick = whole;
            Flow.Sound.Play(Audio.Sfx.Tick, whole <= 2 ? 1.25f : 1f);
            Juice.Punch(_timer, 1.25f, 0.18f);
        }
        if (left > 0) return;
        _done = true;
        Flow.Set(Flow.Engine.AutoDraft(Flow.Run!));
    }

    public override void AutoplayTick()
    {
        if (_done) return;
        var run = Flow.Run!;
        // Video (--showcase): one visible pick every 0.9 s instead of waiting out most of the timer.
        // One pick at a time through the pick buttons' code path, choosing what RunBot's auto-pick would.
        var after = Flow.Engine.AutoDraftPick(run, Flow.BotPolicy.DraftSkill);
        string heroId = after.Draft?.Picks[run.Draft!.Picks.Count].Hero.Id ?? after.PendingMatch!.BlueComp[Flow.Engine.DraftRole(run)!.Value].Id;
        if (Flow.Showcase)
        {
            // Video: the drawn cursor glides to the hero and taps it, one pick every 0.9 s.
            int n = run.Draft!.Picks.Count(p => p.Side == Side.Blue);
            double at = 1.0 + 0.9 * n, t = Elapsed - _fullStartedAt;
            if (_cursorFor != n && t >= at - 0.5 && _heroButtons.TryGetValue(heroId, out var target))
            {
                _cursorFor = n;
                Flow.Cursor.MoveTo(ShowcaseCursor.CentreOf(target), 0.42);
            }
            if (t < at) return;
            Flow.Cursor.Click();
        }
        else if (Elapsed - _fullStartedAt < HumanDelay(Flow.Pacing.DraftTimer)) return;
        Pick(heroId);
    }

    private void Pick(string heroId)
    {
        if (_done) return;
        var next = Flow.Engine.DraftPick(Flow.Run!, heroId);
        _done = next.Phase != RunPhase.Draft;
        Flow.Set(next);
        if (!_done) Rebuild();
    }

    private void AutoRest()
    {
        if (_done) return;
        _done = true;
        Flow.Set(Flow.Engine.AutoDraft(Flow.Run!));
    }

    private void Rebuild()
    {
        _heroButtons.Clear();
        foreach (var child in _body.GetChildren())
        {
            _body.RemoveChild(child);
            child.QueueFree();
        }
        var run = Flow.Run!;
        var draft = run.Draft!;

        var columns = UiStyle.Row(28, BoxContainer.AlignmentMode.Begin);
        columns.SizeFlagsVertical = SizeFlags.ExpandFill;
        _body.AddChild(columns);
        columns.AddChild(TeamColumn("CLOUD9", Side.Blue, UiStyle.Cloud9));

        var centre = UiStyle.Column(14);
        centre.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        columns.AddChild(centre);
        if (Flow.Engine.DraftRole(run) is { } role)
        {
            int pickNo = draft.Picks.Count(p => p.Side == Side.Blue) + 1;
            var banner = UiStyle.PanelBox(UiStyle.Cloud9.Darkened(0.45f), UiStyle.Gold, 4);
            banner.AddChild(UiStyle.Label($"YOUR PICK {pickNo}/5:  {UiStyle.RoleName(role)}  for  {run.Squad[role].Handle}", UiStyle.Big, UiStyle.Gold));
            centre.AddChild(banner);
            Juice.PopIn(banner, 0.2f);
            centre.AddChild(UiStyle.Label("Green COUNTER! beats what they've picked. The star is the best pick right now.", UiStyle.Small, UiStyle.Dim));
            var grid = new GridContainer { Columns = 2 };
            grid.AddThemeConstantOverride("h_separation", 14);
            grid.AddThemeConstantOverride("v_separation", 12);
            foreach (var hint in Flow.Engine.DraftHintsFor(run))
                grid.AddChild(HeroButton(hint));
            var wrap = UiStyle.Row();
            wrap.AddChild(grid);
            centre.AddChild(wrap);
            if (run.Series!.LockedHeroIds.Count > 0)
                centre.AddChild(UiStyle.Label($"Fearless: {run.Series.LockedHeroIds.Count} hero(es) locked", UiStyle.Small, UiStyle.Dim));
        }
        centre.AddChild(UiStyle.Spacer(expand: true));
        var auto = UiStyle.Row();
        auto.AddChild(UiStyle.Button("AUTO-FILL REST", AutoRest, UiStyle.Body, new Vector2(420, 90)));
        centre.AddChild(auto);

        columns.AddChild(TeamColumn(run.Series!.Opponent.Name.ToUpperInvariant(), Side.Red, UiStyle.Rival));
    }

    /// <summary>A hero button: name, class and curve; what it beats and loses to; COUNTER!/RISKY/synergy badges; a star for the best pick.</summary>
    private Button HeroButton(HeroHint hint)
    {
        var hero = hint.Hero;
        var button = UiStyle.Button("", () => Pick(hero.Id), UiStyle.Body, new Vector2(500, 128));
        _heroButtons[hero.Id] = button;
        var border = hint.Verdict switch { HintVerdict.Counter => UiStyle.Good, HintVerdict.Risky => UiStyle.Bad, _ => hint.Best ? UiStyle.Gold : UiStyle.Cloud9 };
        UiStyle.Frame(button, border, hint.Best ? UiStyle.Cloud9.Darkened(0.4f) : UiStyle.PanelLight, hint.Best || hint.Verdict != HintVerdict.Neutral ? 6 : 4);
        var col = UiStyle.Column(2);
        col.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        col.OffsetLeft = 14;
        col.OffsetRight = -10;
        col.OffsetTop = 8;
        col.MouseFilter = MouseFilterEnum.Ignore;
        button.AddChild(col);
        var title = UiStyle.Row(10, BoxContainer.AlignmentMode.Begin);
        title.MouseFilter = MouseFilterEnum.Ignore;
        title.AddChild(UiStyle.Label((hint.Best ? "★ " : "") + hero.Name, UiStyle.Body, hint.Best ? UiStyle.Gold : UiStyle.Text, HorizontalAlignment.Left));
        if (hero.Nickname.Length > 0) title.AddChild(UiStyle.Label($"\"{hero.Nickname}\"", UiStyle.Small, UiStyle.Gold.Darkened(0.15f), HorizontalAlignment.Left));
        col.AddChild(title);
        string strong = hint.StrongVs.Count > 0 ? string.Join(", ", hint.StrongVs) : "-";
        string weak = hint.WeakVs.Count > 0 ? string.Join(", ", hint.WeakVs) : "-";
        col.AddChild(UiStyle.Label($"{hero.Class} · {hero.Curve.ToString().ToUpperInvariant()}   Beats {strong} · Weak to {weak}", UiStyle.Small - 4, UiStyle.Dim, HorizontalAlignment.Left));
        string badge = hint.Verdict switch
        {
            HintVerdict.Counter => $"COUNTER! +{hint.Edge} into their picks",
            HintVerdict.Risky => $"RISKY: {hint.Edge} into their picks",
            _ => "",
        };
        if (hint.Synergy is { } syn) badge = (badge.Length > 0 ? badge + "   " : "") + $"SYNERGY: {syn}";
        if (badge.Length == 0 && hero.Catchphrase.Length > 0)
            col.AddChild(UiStyle.Label(hero.Catchphrase, UiStyle.Small - 4, UiStyle.Text.Darkened(0.2f), HorizontalAlignment.Left));
        else if (badge.Length > 0)
            col.AddChild(UiStyle.Label(badge, UiStyle.Small - 4, hint.Verdict == HintVerdict.Risky ? UiStyle.Bad : hint.Verdict == HintVerdict.Counter ? UiStyle.Good : UiStyle.Gold, HorizontalAlignment.Left));
        foreach (var child in col.GetChildren()) if (child is Control c) c.MouseFilter = MouseFilterEnum.Ignore;
        foreach (var child in title.GetChildren()) if (child is Control c) c.MouseFilter = MouseFilterEnum.Ignore;
        return button;
    }

    private Control TeamColumn(string name, Side side, Color colour)
    {
        var run = Flow.Run!;
        var team = side == Side.Blue ? run.Squad : run.Series!.Opponent;
        var draft = run.Draft!;
        var panel = UiStyle.PanelBox(UiStyle.Panel, colour, 3);
        panel.CustomMinimumSize = new Vector2(330, 0);
        var col = UiStyle.Column(10);
        panel.AddChild(col);
        col.AddChild(UiStyle.Label(name, UiStyle.Big, colour));
        foreach (var role in Roles.All)
        {
            var pick = draft.Picks.FirstOrDefault(p => p.Side == side && p.Role == role);
            string hero = pick?.Hero.Name ?? (side == Side.Red && draft.Revealed is { } rev && rev.Role == role ? $"VOD: {rev.Hero.Name}?" : "...");
            col.AddChild(UiStyle.Label($"{UiStyle.RoleName(role)}  {team[role].Handle}", UiStyle.Small, UiStyle.Dim, HorizontalAlignment.Left));
            col.AddChild(UiStyle.Label(hero, UiStyle.Body, pick is null ? UiStyle.Dim : UiStyle.Text, HorizontalAlignment.Left));
        }
        return panel;
    }
}
