using Godot;
using SkySquad.Core.Draft;
using SkySquad.Core.Models;
using Side = SkySquad.Core.Models.Side;
using SkySquad.Core.Run;

namespace SkySquad.Game;

/// <summary>
/// Draft. The run's first match gets a full draft (pick a hero per role from the legal options; the AI answers for
/// the opponent). Later matches open on a "Keep comp?" prompt that keeps last match's heroes after a few seconds
/// (a time lever); REDRAFT opens the full draft. A timeout auto-picks the rest.
/// Phase 6b: a draining timer bar (red and ticking in the last 5 s), a "YOUR PICK" banner, and on every hero button
/// what it beats and loses to, plus COUNTER! / RISKY / synergy badges and a BEST PICK star (<see cref="DraftHints"/>).
/// </summary>
public partial class DraftScreen : Screen
{
    private bool _keepMode;
    private bool _done;
    private double _fullStartedAt;
    private Label _timer = null!;
    private ProgressBar _timerBar = null!;
    private int _lastTick = -1;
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
        double total = _keepMode ? Flow.Pacing.KeepCompWindow : Flow.Pacing.DraftTimer;
        double left = _keepMode ? total - Elapsed : total - (Elapsed - _fullStartedAt);
        _timer.Text = UiStyle.Seconds(left);
        _timerBar.Value = Math.Clamp(left / total, 0, 1);
        bool hurry = left <= 5;
        var colour = hurry ? UiStyle.Bad : UiStyle.Gold;
        _timer.AddThemeColorOverride("font_color", colour);
        _timerBar.AddThemeStyleboxOverride("fill", UiStyle.PixelBox(colour, colour, 0, padding: 0, shadow: false));
        int whole = (int)Math.Ceiling(left);
        if (hurry && !_keepMode && whole != _lastTick && whole > 0)
        {
            _lastTick = whole;
            Flow.Sound.Play(Audio.Sfx.Tick, whole <= 2 ? 1.25f : 1f);
            Juice.Punch(_timer, 1.25f, 0.18f);
        }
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
            int game = UiStyle.GameNumber(run);
            var stage = Flow.Engine.StageOf(run);
            // Say why this prompt is here: the last game just ended, a new one (maybe a new opponent) is next.
            if (run.History.LastOrDefault() is { } last && run.Series!.GameIndex == 0)
            {
                string how = last.Won ? $"You beat {last.OpponentName} {last.SeriesWins}-{last.SeriesLosses}!" : $"You lost to {last.OpponentName} {last.SeriesWins}-{last.SeriesLosses}.";
                _body.AddChild(UiStyle.Label($"GAME {game - 1} DONE:  {how}", UiStyle.Big, last.Won ? UiStyle.Good : UiStyle.Bad));
            }
            else if (run.LastMatch is { } lm)
                _body.AddChild(UiStyle.Label($"GAME {game - 1} DONE:  {(lm.BlueWon ? "won" : "lost")}. Series {run.Series!.Wins}-{run.Series.Losses}.", UiStyle.Big, lm.BlueWon ? UiStyle.Good : UiStyle.Bad));
            string replay = run.Series!.Attempt > 0 ? "  (replay: you lost a life)" : "";
            _body.AddChild(UiStyle.Label($"UP NEXT: GAME {game}  ·  {stage.Name}  vs  {run.Series.Opponent.Name}{replay}", UiStyle.Body, UiStyle.Gold));
            _body.AddChild(UiStyle.Label("KEEP YOUR COMP?", UiStyle.Title, UiStyle.Cloud9));
            _body.AddChild(UiStyle.Label("Your five heroes from last game carry over. Keep them, or REDRAFT to counter the new opponent.", UiStyle.Small, UiStyle.Dim));
            var list = UiStyle.Column(6);
            foreach (var r in Roles.All)
                list.AddChild(UiStyle.Label($"{UiStyle.RoleName(r),-8} {run.Squad[r].Handle}  on  {prev[r].Name} ({prev[r].Class})", UiStyle.Body));
            if (draft.Revealed is null) _body.AddChild(list); // with a VOD Review the lane-by-lane plan below shows your heroes
            if (draft.Revealed is not null && Flow.Engine.KeepComp(run).PendingMatch is { } plan)
            {
                // VOD Review (Phase 6b): their whole planned comp against yours, lane by lane, so REDRAFT is a real choice.
                _body.AddChild(UiStyle.Label($"VOD REVIEW: their plan vs your comp  (+{Flow.Data.Run.VodReviewEdge:0} prep next match)", UiStyle.Body, UiStyle.Call));
                var lanes = UiStyle.Column(2);
                foreach (var r in Roles.All)
                {
                    var mine = plan.BlueComp[r];
                    var theirs = plan.RedComp[r];
                    int edge = Flow.Data.Matchups.Counter(mine.Class, theirs.Class);
                    string verdict = edge >= 3 ? "you counter" : edge <= -3 ? "they counter" : "even";
                    lanes.AddChild(UiStyle.Label($"{UiStyle.RoleName(r),-8} {mine.Name} vs {theirs.Name} ({theirs.Class}): {verdict}", UiStyle.Small,
                        edge >= 3 ? UiStyle.Good : edge <= -3 ? UiStyle.Bad : UiStyle.Dim));
                }
                _body.AddChild(lanes);
            }
            _body.AddChild(UiStyle.Label(run.LastMatch is { BlueWon: false }
                ? "You lost last game: a redraft might help. (If they take one of your heroes, we pick the next best.)"
                : "If they take one of your heroes, we pick the next best.", UiStyle.Small, UiStyle.Dim));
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
