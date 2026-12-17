using Godot;
using SkySquad.Core.Models;
using Side = SkySquad.Core.Models.Side;
using SkySquad.Core.Run;

namespace SkySquad.Game;

/// <summary>
/// Draft. The run's first match gets a full draft (pick a hero per role from the legal options; the AI answers for
/// the opponent). Later matches open on a "Keep comp?" prompt that keeps last match's heroes after a few seconds
/// (a time lever); REDRAFT opens the full draft. A timeout auto-picks the rest.
/// </summary>
public partial class DraftScreen : Screen
{
    private bool _keepMode;
    private bool _done;
    private double _fullStartedAt;
    private Label _timer = null!;
    private VBoxContainer _body = null!;

    public override void Enter()
    {
        _keepMode = Flow.Engine.PreviousComp(Flow.Run!) is not null;
        if (!_keepMode) Flow.NoteFullDraft();

        var root = UiStyle.Column(16);
        UiStyle.Margins(this, 40).AddChild(root);
        var run = Flow.Run!;
        var stage = Flow.Engine.StageOf(run);

        var header = UiStyle.Row(24, BoxContainer.AlignmentMode.Begin);
        var title = UiStyle.Label($"{stage.Name.ToUpperInvariant()}   vs   {run.Series!.Opponent.Name.ToUpperInvariant()}", UiStyle.Big, UiStyle.Text, HorizontalAlignment.Left);
        title.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        header.AddChild(title);
        _timer = UiStyle.Label("", UiStyle.Title, UiStyle.Gold, HorizontalAlignment.Right);
        header.AddChild(_timer);
        root.AddChild(header);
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
        double left = _keepMode ? Flow.Pacing.KeepCompWindow - Elapsed : Flow.Pacing.DraftTimer - (Elapsed - _fullStartedAt);
        _timer.Text = UiStyle.Seconds(left);
        if (left > 0) return;
        _done = true;
        Flow.Set(_keepMode ? Flow.Engine.KeepComp(Flow.Run!) : Flow.Engine.AutoDraft(Flow.Run!));
    }

    public override void AutoplayTick()
    {
        if (_done) return;
        var run = Flow.Run!;
        if (_keepMode)
        {
            // Mostly let the prompt keep the comp (like RunBot); press REDRAFT at the Promotion Match to exercise that path.
            if (run.StageIndex == 3 && run.Series!.Attempt == 0 && Elapsed > 1) Redraft();
            return;
        }
        if (Elapsed - _fullStartedAt < HumanDelay(Flow.Pacing.DraftTimer)) return;
        // One pick per frame through the pick buttons' code path, choosing what RunBot's auto-pick would.
        var after = Flow.Engine.AutoDraftPick(run, Flow.BotPolicy.DraftSkill);
        Pick(after.Draft?.Picks[run.Draft!.Picks.Count].Hero.Id ?? after.PendingMatch!.BlueComp[Flow.Engine.DraftRole(run)!.Value].Id);
    }

    private void Redraft()
    {
        if (_done || !_keepMode) return;
        _keepMode = false;
        _fullStartedAt = Elapsed;
        Flow.NoteFullDraft();
        Rebuild();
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
        foreach (var child in _body.GetChildren())
        {
            _body.RemoveChild(child);
            child.QueueFree();
        }
        var run = Flow.Run!;
        var draft = run.Draft!;

        if (_keepMode)
        {
            var prev = Flow.Engine.PreviousComp(run)!;
            _body.AddChild(UiStyle.Label("KEEP YOUR COMP?", UiStyle.Title, UiStyle.Cloud9));
            var list = UiStyle.Column(6);
            foreach (var r in Roles.All)
                list.AddChild(UiStyle.Label($"{UiStyle.RoleName(r),-8} {run.Squad[r].Handle}  on  {prev[r].Name} ({prev[r].Class})", UiStyle.Body));
            _body.AddChild(list);
            if (draft.Revealed is { } rev)
                _body.AddChild(UiStyle.Label($"VOD REVIEW: they're planning {rev.Hero.Name} ({UiStyle.RoleName(rev.Role)})", UiStyle.Body, UiStyle.Call));
            _body.AddChild(UiStyle.Label("If they take one of your heroes, we pick the next best.", UiStyle.Small, UiStyle.Dim));
            var buttons = UiStyle.Row(48);
            var keep = UiStyle.Button("KEEP COMP", () => { if (!_done) { _done = true; Flow.Set(Flow.Engine.KeepComp(Flow.Run!)); } }, UiStyle.Big, new Vector2(560, 140));
            UiStyle.Frame(keep, UiStyle.Gold, UiStyle.Cloud9.Darkened(0.35f), 6);
            buttons.AddChild(keep);
            buttons.AddChild(UiStyle.Button("REDRAFT", Redraft, UiStyle.Big, new Vector2(420, 140)));
            _body.AddChild(buttons);
            return;
        }

        var columns = UiStyle.Row(28, BoxContainer.AlignmentMode.Begin);
        columns.SizeFlagsVertical = SizeFlags.ExpandFill;
        _body.AddChild(columns);
        columns.AddChild(TeamColumn("CLOUD9", Side.Blue, UiStyle.Cloud9));

        var centre = UiStyle.Column(14);
        centre.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        columns.AddChild(centre);
        if (Flow.Engine.DraftRole(run) is { } role)
        {
            centre.AddChild(UiStyle.Label($"PICK FOR {UiStyle.RoleName(role)}: {run.Squad[role].Handle}", UiStyle.Big, UiStyle.Gold));
            var grid = new GridContainer { Columns = 2 };
            grid.AddThemeConstantOverride("h_separation", 16);
            grid.AddThemeConstantOverride("v_separation", 16);
            foreach (var hero in Flow.Engine.LegalPicks(run))
                grid.AddChild(UiStyle.Button($"{hero.Name}  ({hero.Class}, {hero.Curve})", () => Pick(hero.Id), UiStyle.Body, new Vector2(420, 100)));
            var wrap = UiStyle.Row();
            wrap.AddChild(grid);
            centre.AddChild(wrap);
            if (run.Series!.LockedHeroIds.Count > 0)
                centre.AddChild(UiStyle.Label($"Fearless: {run.Series.LockedHeroIds.Count} hero(es) locked", UiStyle.Small, UiStyle.Dim));
        }
        centre.AddChild(UiStyle.Spacer(expand: true));
        var auto = UiStyle.Row();
        auto.AddChild(UiStyle.Button("AUTO-DRAFT", AutoRest, UiStyle.Body, new Vector2(380, 100)));
        centre.AddChild(auto);

        columns.AddChild(TeamColumn(run.Series!.Opponent.Name.ToUpperInvariant(), Side.Red, UiStyle.Rival));
    }

    private Control TeamColumn(string name, Side side, Color colour)
    {
        var run = Flow.Run!;
        var team = side == Side.Blue ? run.Squad : run.Series!.Opponent;
        var draft = run.Draft!;
        var panel = UiStyle.PanelBox(UiStyle.Panel, colour, 3);
        panel.CustomMinimumSize = new Vector2(400, 0);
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
