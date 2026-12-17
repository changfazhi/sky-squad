using System.Globalization;
using Godot;
using SkySquad.Core.Meta;
using SkySquad.Core.Models;
using SkySquad.Core.Run;

namespace SkySquad.Game;

/// <summary>
/// Result and card pick on one screen (a time lever). After a won series: series score, score chips,
/// leaderboard placement so far, and 1 of 3 training cards (rarity colours; a player or role pair to pick when the
/// card needs one), revealed through a summon gate that glows in the rarity colour first (<see cref="Battle.SummonGate"/>,
/// under a second, inside the card timer). The timer takes the first card. After a lost life (or a game inside a multi-game series):
/// a short result, then the next draft.
/// </summary>
public partial class ResultScreen : Screen
{
    private bool _cardMode;
    private bool _done;
    private CardDefinition? _selected;
    private readonly List<Role> _roles = [];
    private Label _timer = null!;
    private VBoxContainer _targets = null!;
    private readonly Dictionary<string, Button> _cardButtons = new();

    public override void Enter()
    {
        var run = Flow.Run!;
        _cardMode = run.Phase == RunPhase.CardPick;
        var before = Flow.StateBeforeLastMatch;
        bool seriesFinished = before is null || run.SeriesLog.Count > before.SeriesLog.Count;
        var lastStage = before is null ? Flow.Engine.StageOf(run) : Flow.Engine.StageOf(before);
        string opponent = before?.Series?.Opponent.Name ?? "";

        var root = UiStyle.Column(14);
        UiStyle.Margins(this, 40).AddChild(root);

        var header = UiStyle.Row(24, BoxContainer.AlignmentMode.Begin);
        bool won = run.LastMatch?.BlueWon ?? false;
        string gameTag = before is null ? "" : $"GAME {UiStyle.GameNumber(before)}: ";
        string headline = gameTag + (seriesFinished
            ? (run.LastSeries!.Won ? (lastStage.BestOf == 1 ? "VICTORY!" : "SERIES WON!") : $"DEFEAT: -1 LIFE ({run.Lives} left)")
            : (won ? "WON!" : "LOST"));
        var title = UiStyle.Label(headline, UiStyle.Title, (seriesFinished ? run.LastSeries!.Won : won) ? UiStyle.Good : UiStyle.Bad, HorizontalAlignment.Left);
        title.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        header.AddChild(title);
        Juice.PopIn(title, 0.3f);
        _timer = UiStyle.Label("", UiStyle.Title, UiStyle.Gold, HorizontalAlignment.Right);
        header.AddChild(_timer);
        root.AddChild(header);

        if (seriesFinished)
        {
            var s = run.LastSeries!;
            root.AddChild(UiStyle.Label($"{lastStage.Name}:  CLOUD9  {s.Wins} - {s.Losses}  {opponent.ToUpperInvariant()}", UiStyle.Big, UiStyle.Text, HorizontalAlignment.Left));
            var chips = new HFlowContainer();
            chips.AddThemeConstantOverride("h_separation", 16);
            chips.AddThemeConstantOverride("v_separation", 10);
            int n = 0;
            foreach (var chip in Flow.Engine.ChipsOf(s))
            {
                var c = Chip(chip);
                chips.AddChild(c);
                Juice.PopIn(c, 0.22f, 0.15f + 0.12f * n++);
            }
            if (chips.GetChildCount() == 0) chips.AddChild(UiStyle.Label("No points this time.", UiStyle.Body, UiStyle.Dim));
            foreach (var meme in MemeChips(run))
            {
                var c = Chip(meme, UiStyle.Call);
                chips.AddChild(c);
                Juice.PopIn(c, 0.22f, 0.15f + 0.12f * n++);
            }
            root.AddChild(chips);
        }
        else
        {
            var series = run.Series!;
            root.AddChild(UiStyle.Label($"{lastStage.Name}:  series  CLOUD9  {series.Wins} - {series.Losses}  {series.Opponent.Name.ToUpperInvariant()}", UiStyle.Big, UiStyle.Text, HorizontalAlignment.Left));
        }

        root.AddChild(PlacementLine());

        if (!_cardMode)
        {
            root.AddChild(UiStyle.Spacer(expand: true));
            string next = run.Series!.Attempt > 0 && seriesFinished ? $"Replay {Flow.Engine.StageOf(run).Name} vs {run.Series.Opponent.Name}" : "Next game";
            root.AddChild(UiStyle.Label(next, UiStyle.Big, UiStyle.Gold));
            var row = UiStyle.Row();
            row.AddChild(UiStyle.Button("CONTINUE", Continue, UiStyle.Big, new Vector2(480, 120)));
            root.AddChild(row);
            root.AddChild(UiStyle.Spacer(expand: true));
            return;
        }

        root.AddChild(UiStyle.Label("PICK A TRAINING CARD", UiStyle.Big, UiStyle.Cloud9));
        if (run.ActiveSynergies.Count > 0)
        {
            var names = Flow.Data.TagSynergies.Where(s => run.ActiveSynergies.Contains(s.Tag)).Select(s => s.Name);
            root.AddChild(UiStyle.Label($"Active synergies: {string.Join(",  ", names)}", UiStyle.Small, UiStyle.Gold));
        }
        Flow.Capture("cardgate", 0.38);
        var cards = UiStyle.Row(36);
        int slot = 0;
        foreach (var card in run.CardOffers)
        {
            _cardButtons[card.Id] = CardButton(card);
            cards.AddChild(new Battle.SummonGate(_cardButtons[card.Id], card.Rarity, 0.1f + 0.15f * slot++));
        }
        root.AddChild(cards);
        if (run.CardOffers.Any(c => c.MaxLives is not null))
            root.AddChild(UiStyle.Label("Last life! A miracle card is on the table.", UiStyle.Small, UiStyle.Gold));
        _targets = UiStyle.Column(10);
        root.AddChild(_targets);
    }

    private readonly List<Control> _synergyBadges = [];

    // ---- card cutscene (Phase 6b)
    private Control? _scene;
    private TextureRect _sceneArt = null!;
    private string _sceneId = "";
    private IReadOnlyList<string> _sceneSquad = [];
    private double _sceneStart;
    private RunState? _afterScene;

    /// <summary>A card was taken: play its pixel cutscene (tap to skip), then move on. Anything else moves on at once.</summary>
    private void Finish(RunState next)
    {
        var before = Flow.Run!;
        if (next.CardsTaken.Count <= before.CardsTaken.Count)
        {
            Flow.Set(next);
            return;
        }
        var card = Flow.Data.Card(next.CardsTaken[^1]);
        _sceneId = Battle.PixelArt.SceneFor(card.Id);
        var oldIds = Roles.All.Select(r => before.Squad[r].Id).ToHashSet();
        var squad = Roles.All.Select(r => next.Squad[r]).ToList();
        // A new signing walks in through the door: put them last.
        _sceneSquad = squad.OrderBy(p => !oldIds.Contains(p.Id)).Select(p => p.Handle).ToList();
        _afterScene = next;
        _sceneStart = Elapsed;

        var overlay = new ColorRect { Color = new Color(0.02f, 0.03f, 0.08f, 0.96f) };
        overlay.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        overlay.GuiInput += e =>
        {
            if (e is InputEventMouseButton { Pressed: true } or InputEventScreenTouch { Pressed: true }) Flow.Guard(EndScene);
        };
        var col = UiStyle.Column(12, BoxContainer.AlignmentMode.Center);
        col.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        col.MouseFilter = MouseFilterEnum.Ignore;
        overlay.AddChild(col);
        col.AddChild(UiStyle.Label(card.Name.ToUpperInvariant(), UiStyle.Title, UiStyle.Rarity(card.Rarity)));
        _sceneArt = new TextureRect
        {
            Texture = Battle.PixelArt.CardScene(_sceneId, _sceneSquad, 0), TextureFilter = TextureFilterEnum.Nearest,
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            CustomMinimumSize = new Vector2(Battle.PixelArt.SceneW, Battle.PixelArt.SceneH) * 3.4f, MouseFilter = MouseFilterEnum.Ignore,
        };
        var artRow = UiStyle.Row();
        artRow.MouseFilter = MouseFilterEnum.Ignore;
        artRow.AddChild(_sceneArt);
        col.AddChild(artRow);
        var caption = UiStyle.Label(Caption(_sceneId, _sceneSquad), UiStyle.Big, UiStyle.Gold);
        caption.MouseFilter = MouseFilterEnum.Ignore;
        col.AddChild(caption);
        var skip = UiStyle.Label("tap to skip", UiStyle.Small, UiStyle.Dim);
        skip.MouseFilter = MouseFilterEnum.Ignore;
        col.AddChild(skip);
        AddChild(overlay);
        _scene = overlay;
        Juice.PopIn(caption, 0.3f, 0.2f);
        Flow.Sound.Play(_sceneId switch { "dinner" or "highfive" or "door" => Audio.Sfx.Cheer, "galaxy" or "miracle" => Audio.Sfx.RevealLegend, _ => Audio.Sfx.Synergy });
        Flow.Capture($"cardscene-{_sceneId}", 0.6);
    }

    private static string Caption(string scene, IReadOnlyList<string> squad) => scene switch
    {
        "dinner" => "CHEERS! Team bonding: +Teamwork",
        "vod" => "Pause. Rewind. Who flashed there?",
        "bootcamp" => "APM: 420. Hands warmed up.",
        "zen" => "Breathe in... tilt out.",
        "highfive" => "Duo synergy unlocked!",
        "door" => $"Welcome to Cloud9, {squad[^1]}!",
        "cosplay" => "Chat: POGGERS POGGERS POGGERS",
        "galaxy" => "GALAXY BRAIN ACTIVATED",
        "miracle" => "C9 always finds a way.",
        _ => "",
    };

    private void EndScene()
    {
        if (_afterScene is not { } next) return;
        _afterScene = null;
        Flow.Set(next);
    }

    public override void Tick(double delta)
    {
        if (_scene is not null)
        {
            // Two frames, swapped every 0.28 s; the scene ends on its own after pacing.json cardSceneSeconds.
            int frame = (int)((Elapsed - _sceneStart) / 0.28) % 2;
            _sceneArt.Texture = Battle.PixelArt.CardScene(_sceneId, _sceneSquad, frame);
            if (Elapsed - _sceneStart >= Flow.Pacing.CardSceneSeconds) EndScene();
            return;
        }
        // Cards that would complete a synergy flash their badge.
        foreach (var badge in _synergyBadges)
            badge.Modulate = new Color(1, 1, 1, 0.55f + 0.45f * Mathf.Sin((float)Elapsed * 8f));
        if (_done) return;
        double left = (_cardMode ? Flow.Pacing.CardTimer : Flow.Pacing.ResultSeconds) - Elapsed;
        _timer.Text = UiStyle.Seconds(left);
        if (left > 0) return;
        if (!_cardMode)
        {
            Continue();
            return;
        }
        _done = true;
        var run = Flow.Run!;
        Finish(_selected is { } card
            ? Flow.Engine.ChooseCard(run, card.Id, Flow.Engine.DefaultTargets(run, card))
            : Flow.Engine.TimeoutCard(run));
    }

    public override void AutoplayTick()
    {
        if (_done || !_cardMode || Elapsed < HumanDelay(Flow.Pacing.CardTimer)) return;
        // Click through the same UI path a player uses: the card, then its target(s).
        var (card, targets) = new RunAdvisor(Flow.Engine).BestCard(Flow.Run!);
        Select(card);
        if (card.Effect.Target == CardTarget.ChoosePlayer) Apply(targets);
        else if (card.Effect.Target == CardTarget.ChooseTwoRoles)
        {
            ToggleRole(targets.RoleA!.Value);
            ToggleRole(targets.RoleB!.Value);
        }
    }

    private void Continue()
    {
        if (_done) return;
        _done = true;
        Flow.ContinueAfterResult();
    }

    private void Select(CardDefinition card)
    {
        if (_done) return;
        _selected = card;
        _roles.Clear();
        foreach (var (id, button) in _cardButtons)
        {
            var c = Flow.Run!.CardOffers.First(o => o.Id == id);
            UiStyle.Frame(button, UiStyle.Rarity(c.Rarity), id == card.Id ? UiStyle.Rarity(c.Rarity).Darkened(0.45f) : UiStyle.Panel, id == card.Id ? 8 : 5);
        }
        if (card.Effect.Target is CardTarget.ChoosePlayer or CardTarget.ChooseTwoRoles) DrawTargets();
        else Apply(CardTargets.None);
    }

    private void ToggleRole(Role role)
    {
        if (!_roles.Remove(role)) _roles.Add(role);
        if (_roles.Count == 2) Apply(new CardTargets(RoleA: _roles[0], RoleB: _roles[1]));
        else DrawTargets();
    }

    private void Apply(CardTargets targets)
    {
        if (_done || _selected is null) return;
        _done = true;
        Finish(Flow.Engine.ChooseCard(Flow.Run!, _selected.Id, targets));
    }

    /// <summary>The second step for cards that need a target: a player, or two roles to sync.</summary>
    private void DrawTargets()
    {
        foreach (var child in _targets.GetChildren())
        {
            _targets.RemoveChild(child);
            child.QueueFree();
        }
        bool players = _selected!.Effect.Target == CardTarget.ChoosePlayer;
        _targets.AddChild(UiStyle.Label(players ? "WHO TRAINS?" : "PICK TWO ROLES TO SYNC", UiStyle.Body, UiStyle.Gold));
        var row = UiStyle.Row(16);
        foreach (var role in Roles.All)
        {
            var player = Flow.Run!.Squad[role];
            var b = players
                ? UiStyle.Button($"{UiStyle.RoleName(role)}: {player.Handle}", () => Apply(new CardTargets(PlayerId: player.Id)), UiStyle.Small + 2, new Vector2(330, 100))
                : UiStyle.Button(UiStyle.RoleName(role), () => ToggleRole(role), UiStyle.Body, new Vector2(330, 100));
            if (_roles.Contains(role)) UiStyle.Frame(b, UiStyle.Gold, UiStyle.Cloud9.Darkened(0.3f), 6);
            row.AddChild(b);
        }
        _targets.AddChild(row);
    }

    private Control PlacementLine()
    {
        var run = Flow.Run!;
        var entry = Flow.Engine.ToLeaderboardEntry(RunEngine.WithRunSeconds(run, Flow.RunSeconds), DateTime.UtcNow);
        var p = Flow.Board.Preview(entry);
        int before = Flow.StateBeforeLastMatch is { } b ? Flow.Engine.Score(b) : 0;
        string pass = p.NextUp is null ? "You'd be #1 on the board!" : $"{p.PointsToNext:N0} pts to pass {p.NextUp.Name}";
        var row = UiStyle.Row(40, BoxContainer.AlignmentMode.Begin);
        var score = UiStyle.Label("", UiStyle.Big, UiStyle.Gold, HorizontalAlignment.Left);
        score.CustomMinimumSize = new Vector2(520, 0);
        row.AddChild(score);
        Juice.CountUp(score, before, entry.Score, 0.9f, v => $"RUN SCORE {v.ToString("N0", CultureInfo.InvariantCulture)}", delay: 0.2f);
        row.AddChild(UiStyle.Label($"You beat {UiStyle.Percent(p.PercentBeaten)} of players   |   {pass}", UiStyle.Body, UiStyle.Text, HorizontalAlignment.Left));
        return row;
    }

    /// <summary>
    /// Community-meme chips read from the last match's log (flavour only, no points): POGGERS for a Cloud9 ace,
    /// JUNGLE DIFF for two or more Cloud9 ganks, 1v9 for a player who was MVP of two or more won fights.
    /// </summary>
    private static IEnumerable<ScoreChip> MemeChips(RunState run)
    {
        if (run.LastMatch is not { } m || !m.BlueWon) yield break;
        var events = m.Events;
        if (events.OfType<SkySquad.Core.Sim.TeamFight>().Any(f => f.Winner == SkySquad.Core.Models.Side.Blue && f.WinnerKills >= 5))
            yield return new ScoreChip("POGGERS", "ACE");
        int ganks = events.OfType<SkySquad.Core.Sim.LaneKill>().Count(k => k.Side == SkySquad.Core.Models.Side.Blue && k.IsGank);
        if (ganks >= 2) yield return new ScoreChip("JUNGLE DIFF", $"{ganks} GANKS");
        var mvp = events.OfType<SkySquad.Core.Sim.TeamFight>().Where(f => f.Winner == SkySquad.Core.Models.Side.Blue)
            .GroupBy(f => f.MvpId).OrderByDescending(g => g.Count()).FirstOrDefault();
        if (mvp is { } g && g.Count() >= 2 && m.Setup.Blue.Players.FirstOrDefault(p => p.Id == g.Key) is { } carry)
            yield return new ScoreChip("1v9", carry.Handle);
    }

    private static Control Chip(ScoreChip chip, Color? border = null)
    {
        var panel = UiStyle.PanelBox(UiStyle.PanelLight, border ?? UiStyle.Gold, 3);
        var row = UiStyle.Row(12);
        row.AddChild(UiStyle.Label(chip.Label, UiStyle.Body, UiStyle.Text));
        row.AddChild(UiStyle.Label(chip.Value, UiStyle.Body, UiStyle.Gold));
        panel.AddChild(row);
        return panel;
    }

    private Button CardButton(CardDefinition card)
    {
        var colour = UiStyle.Rarity(card.Rarity);
        var button = UiStyle.Button("", () => Select(card), UiStyle.Body, new Vector2(540, 330));
        UiStyle.Frame(button, colour, UiStyle.Panel, 5);
        var col = UiStyle.Column(8);
        col.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        col.OffsetLeft = col.OffsetTop = 18;
        col.OffsetRight = col.OffsetBottom = -18;
        col.MouseFilter = MouseFilterEnum.Ignore;
        button.AddChild(col);
        var run = Flow.Run!;
        string tags = string.Join("  ", card.Tags.Select(t => $"#{t} {Flow.Engine.TagCount(run, t)}/{Flow.Data.TagSynergies.FirstOrDefault(s => s.Tag == t)?.Count ?? 2}"));
        var labels = new List<Label>
        {
            UiStyle.Label($"{card.Rarity.ToString().ToUpperInvariant()}   {tags}", UiStyle.Small, colour),
            UiStyle.Label(card.Name, card.Name.Length > 18 ? UiStyle.Body + 4 : UiStyle.Big, UiStyle.Text),
            UiStyle.Wrapped(card.Description, card.Description.Length > 70 ? UiStyle.Small : UiStyle.Body, UiStyle.Dim),
        };
        foreach (var syn in Flow.Engine.SynergiesFor(run, card))
        {
            var badge = UiStyle.Label($"+ SYNERGY: {syn.Name.ToUpperInvariant()}", UiStyle.Small, UiStyle.Gold);
            _synergyBadges.Add(badge);
            labels.Add(badge);
        }
        foreach (var label in labels)
        {
            label.MouseFilter = MouseFilterEnum.Ignore;
            col.AddChild(label);
        }
        return button;
    }
}
