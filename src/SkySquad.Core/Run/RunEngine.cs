using System.Globalization;
using SkySquad.Core.Data;
using SkySquad.Core.Draft;
using SkySquad.Core.Generation;
using SkySquad.Core.Meta;
using SkySquad.Core.Models;
using SkySquad.Core.Random;
using SkySquad.Core.Sim;

namespace SkySquad.Core.Run;

/// <summary>What a card applies to. Only the fields its <see cref="CardTarget"/> needs are read.</summary>
public sealed record CardTargets(string? PlayerId = null, Role? RoleA = null, Role? RoleB = null)
{
    public static readonly CardTargets None = new();
}

/// <summary>
/// The run rules as pure transitions: every method takes a <see cref="RunState"/> plus one input and returns a new state.
/// The UI drives a run one step at a time and switches screens on <see cref="RunState.Phase"/>:
/// <c>Start → PickScout… → FinishScouting → (DraftPick… → [play PendingMatch] → CompleteMatch → ChooseCard)… → Ended</c>.
/// <para>
/// Determinism: all randomness comes from sub-seeds hashed from the run seed plus where we are
/// (stage, attempt, game, pick index), so a choice at one stage doesn't reshuffle unrelated draws.
/// </para>
/// </summary>
public sealed class RunEngine
{
    private readonly GameData _data;
    private readonly DraftAi _draftAi;
    private readonly Scoring _scoring;

    public RunEngine(GameData data)
    {
        _data = data;
        _draftAi = new DraftAi(data);
        _scoring = new Scoring(data);
    }

    public GameData Data => _data;
    private RunConfig Cfg => _data.Run;
    /// <summary>The stage path (stages.json), in order.</summary>
    public IReadOnlyList<StageDefinition> Stages => _data.Stages.Stages;

    public StageDefinition StageOf(RunState state) => Stages[state.StageIndex];

    // ------------------------------------------------------------------ start and scouting

    /// <summary>A new run: offers the scouting pool (3 candidates per role by default).</summary>
    public RunState Start(ulong seed, string username)
    {
        var pool = new PlayerFactory(_data, "s").ScoutingPool(new SeededRng(SubSeed(seed, "scouting")), Cfg.ScoutingPerRole);
        return new RunState
        {
            Seed = seed,
            Username = username,
            Phase = RunPhase.Scouting,
            ScoutingPool = pool,
            Lives = _data.Stages.StartingLives,
        };
    }

    /// <summary>Picks a scouting candidate. Picking a second player for the same role replaces the first.</summary>
    public RunState PickScout(RunState state, string playerId)
    {
        Expect(state, RunPhase.Scouting);
        var player = state.ScoutingPool.FirstOrDefault(p => p.Id == playerId)
                     ?? throw new ArgumentException($"Player '{playerId}' isn't in the scouting pool.", nameof(playerId));
        var picks = state.ScoutPicks
            .Where(id => state.ScoutingPool.First(p => p.Id == id).Role != player.Role)
            .Append(playerId)
            .ToList();
        return state with { ScoutPicks = picks };
    }

    public bool ScoutingComplete(RunState state) =>
        Roles.All.All(r => state.ScoutPicks.Any(id => state.ScoutingPool.First(p => p.Id == id).Role == r));

    /// <summary>Locks in the five picks and starts the first stage's series (opponent revealed, draft begins).</summary>
    public RunState FinishScouting(RunState state)
    {
        Expect(state, RunPhase.Scouting);
        if (!ScoutingComplete(state)) throw new InvalidOperationException("Pick one player for every role first.");
        var players = Roles.All
            .Select(r => state.ScoutPicks.Select(id => state.ScoutingPool.First(p => p.Id == id)).First(p => p.Role == r))
            .ToList();
        var squad = new Team("Cloud9", players, IsCloud9: true);
        return EnterStage(state with { Squad = squad }, 1, attempt: 0);
    }

    /// <summary>Timeout / idle helper: fills every unpicked role with its strongest candidate, then finishes scouting.</summary>
    public RunState AutoScout(RunState state)
    {
        Expect(state, RunPhase.Scouting);
        foreach (var role in Roles.All)
        {
            if (state.ScoutPicks.Any(id => state.ScoutingPool.First(p => p.Id == id).Role == role)) continue;
            var best = state.ScoutingPool.Where(p => p.Role == role).MaxBy(p => p.Stats.Overall)!;
            state = PickScout(state, best.Id);
        }
        return FinishScouting(state);
    }

    // ------------------------------------------------------------------ draft

    /// <summary>The role you pick for next, or null if it isn't your turn.</summary>
    public Role? DraftRole(RunState state) =>
        state.Phase == RunPhase.Draft && state.Draft!.NextSide == Side.Blue ? state.Draft.NextRole(Side.Blue) : null;

    /// <summary>Heroes you may pick now: free heroes for the role, minus fearless-locked ones.</summary>
    public IReadOnlyList<Hero> LegalPicks(RunState state)
    {
        var role = DraftRole(state) ?? throw new InvalidOperationException("It isn't your pick.");
        return _draftAi.Legal(role, BlueTaken(state));
    }

    /// <summary>
    /// The Grand Final entrance (Phase 6b): plays before the run's first game at the last stage (not on later games).
    /// Presentation only; exposed here so the UI and the booth-time model agree on when it happens.
    /// </summary>
    public bool HasBossIntro(RunState state) =>
        state.Phase == RunPhase.Match && state.StageIndex == Stages.Count - 1 && state.Series is { GameIndex: 0, Attempt: 0 };

    /// <summary>Counter and synergy hints for each of <see cref="LegalPicks"/> (read-only, for the draft screen).</summary>
    public IReadOnlyList<HeroHint> DraftHintsFor(RunState state)
    {
        var draft = state.Draft!;
        return DraftHints.For(_data, LegalPicks(state), draft.HeroesOf(Side.Blue), draft.HeroesOf(Side.Red));
    }

    /// <summary>Your pick for <see cref="DraftRole"/>. The AI then picks for the opponent until it's your turn or the draft ends.</summary>
    public RunState DraftPick(RunState state, string heroId)
    {
        var role = DraftRole(state) ?? throw new InvalidOperationException("It isn't your pick.");
        var hero = LegalPicks(state).FirstOrDefault(h => h.Id == heroId)
                   ?? throw new ArgumentException($"Hero '{heroId}' isn't a legal {role} pick.", nameof(heroId));
        var draft = state.Draft! with { Picks = [.. state.Draft!.Picks, new DraftPick(Side.Blue, role, hero)] };
        return ContinueDraft(state with { Draft = draft });
    }

    /// <summary>The pick made when the draft timer runs out (or a bot drafts). Skill defaults to run.json timeoutDraftSkill.</summary>
    public RunState AutoDraftPick(RunState state, double? skill = null)
    {
        var role = DraftRole(state) ?? throw new InvalidOperationException("It isn't your pick.");
        var draft = state.Draft!;
        var rng = new SeededRng(SubSeed(GameSeed(state), "autopick", draft.Picks.Count));
        var hero = _draftAi.Pick(rng, role, draft.HeroesOf(Side.Blue), draft.HeroesOf(Side.Red), BlueTaken(state), skill ?? Cfg.TimeoutDraftSkill);
        return DraftPick(state, hero.Id);
    }

    /// <summary>Auto-picks every remaining pick of this draft.</summary>
    public RunState AutoDraft(RunState state, double? skill = null)
    {
        Expect(state, RunPhase.Draft);
        while (state.Phase == RunPhase.Draft) state = AutoDraftPick(state, skill);
        return state;
    }

    /// <summary>The comp you played last match (null before the first match of the run). "Keep comp" re-picks it.</summary>
    public TeamComp? PreviousComp(RunState state) => state.LastMatch?.Setup.BlueComp;

    /// <summary>
    /// "Keep comp" (time lever: only the first match of a run gets a full draft by default). Finishes this draft,
    /// re-picking last match's hero for each role where it's still legal; a hero the opponent took (or a locked one)
    /// is replaced by the timeout auto-pick. Without a previous comp this is the same as <see cref="AutoDraft"/>.
    /// </summary>
    public RunState KeepComp(RunState state)
    {
        Expect(state, RunPhase.Draft);
        var previous = PreviousComp(state);
        while (state.Phase == RunPhase.Draft)
        {
            var role = DraftRole(state) ?? throw new InvalidOperationException("It isn't your pick.");
            Hero? keep = previous is not null && previous.Picks.TryGetValue(role, out var old)
                ? LegalPicks(state).FirstOrDefault(h => h.Id == old.Id)
                : null;
            state = keep is not null ? DraftPick(state, keep.Id) : AutoDraftPick(state);
        }
        return state;
    }

    // ------------------------------------------------------------------ trash-talk tweet

    /// <summary>
    /// Whether the "can't wait to clap them :D" prompt is open: a boss stage, before the series' first game is played,
    /// and not already posted. The UI asks during the match intro; it can also be answered during the draft.
    /// </summary>
    public bool CanTweet(RunState state) =>
        state.Phase is RunPhase.Draft or RunPhase.Match
        && state.Series is { GameIndex: 0, Tweeted: false }
        && StageOf(state).IsBoss;

    /// <summary>
    /// Posts the trash-talk tweet for this series. Win it: the series score is multiplied by scoring.json
    /// tweetMultiplier. Lose it: your Mid tilts (run.json tweetLossTilt) and the run-end recap replays the tweet.
    /// </summary>
    public RunState PostTweet(RunState state)
    {
        if (!CanTweet(state)) throw new InvalidOperationException("No tweet to post right now (boss stages only, before the first game).");
        return state with { Series = state.Series! with { Tweeted = true } };
    }

    // ------------------------------------------------------------------ match

    /// <summary>Headless helper: plays <see cref="RunState.PendingMatch"/> to the end (null chooser = every call times out).</summary>
    public MatchResult SimulateMatch(RunState state, Func<ShotcallPrompt, ShotcallOption>? chooser = null, Func<ShotcallPrompt, bool>? smite = null,
        Func<MinigamePrompt, bool>? play = null)
    {
        Expect(state, RunPhase.Match);
        return MatchSim.Simulate(state.PendingMatch!, _data, chooser, smite, play);
    }

    /// <summary>
    /// Hands back the finished <see cref="RunState.PendingMatch"/>. Resolves the game and, if the series is over,
    /// the stage: card offer, next stage, lost life, elimination or trophy.
    /// </summary>
    public RunState CompleteMatch(RunState state, MatchResult result)
    {
        Expect(state, RunPhase.Match);
        if (result.Setup.Seed != state.PendingMatch!.Seed)
            throw new ArgumentException("That result isn't from this run's pending match.", nameof(result));

        var stage = StageOf(state);
        var series = state.Series!;
        var squadIds = state.Squad.Players.Select(p => p.Id).ToHashSet();
        var oppIds = series.Opponent.Players.Select(p => p.Id).ToHashSet();
        state = state with
        {
            Tilt = CarryTilt(result.EndTilt, squadIds),
            MatchesWithoutMinigame = result.Events.Any(e => e is MinigamePlayed) ? 0 : state.MatchesWithoutMinigame + 1,
            PendingMatch = null,
            Draft = null,
            LastMatch = result,
        };

        IReadOnlyList<GameStats> games = stage.SeriesAsOneMatch && stage.BestOf > 1
            ? SeriesRules.Derive(result, stage.BestOf, SubSeed(series.Seed, "derive"), Cfg.Series)
            : [.. series.Games, GameStats.From(result, Side.Blue)];

        var locked = series.LockedHeroIds;
        if (stage.Fearless) locked = [.. locked, SeriesRules.MvpHero(result).Id];
        series = series with { Games = games, LockedHeroIds = locked, OpponentTilt = CarryTilt(result.EndTilt, oppIds) };
        state = state with { Series = series };

        return series.IsOver ? ResolveSeries(state, stage, series) : StartGame(state);
    }

    // ------------------------------------------------------------------ cards

    /// <summary>Applies one of <see cref="RunState.CardOffers"/> and starts the next stage.</summary>
    public RunState ChooseCard(RunState state, string cardId, CardTargets? targets = null)
    {
        Expect(state, RunPhase.CardPick);
        var card = state.CardOffers.FirstOrDefault(c => c.Id == cardId)
                   ?? throw new ArgumentException($"Card '{cardId}' wasn't offered.", nameof(cardId));
        state = TakeCard(state, card, targets ?? CardTargets.None);
        return EnterStage(state with { CardOffers = [] }, state.StageIndex + 1, attempt: 0);
    }

    /// <summary>
    /// A card joins the squad: its effect, then any tag synergy it completes (each fires once per run, in
    /// cards.json order). <see cref="RunState.NewSynergies"/> lists what fired, for the UI's flash. Pure; the advisor uses it to compare cards.
    /// </summary>
    public RunState TakeCard(RunState state, CardDefinition card, CardTargets targets)
    {
        state = ApplyCard(state, card, targets);
        state = state with { CardsTaken = [.. state.CardsTaken, card.Id] };
        var fired = SynergiesCompletedBy(state);
        foreach (var syn in fired) state = ApplyEffect(state, syn.Bonus, CardTargets.None, "synergy:" + syn.Tag, syn.Name);
        return state with
        {
            ActiveSynergies = [.. state.ActiveSynergies, .. fired.Select(s => s.Tag)],
            NewSynergies = fired.Select(s => s.Tag).ToList(),
        };
    }

    /// <summary>The tag synergies taking <paramref name="card"/> now would fire (for the card screen's "+ SYNERGY" badge).</summary>
    public IReadOnlyList<TagSynergy> SynergiesFor(RunState state, CardDefinition card) =>
        SynergiesCompletedBy(state with { CardsTaken = [.. state.CardsTaken, card.Id] });

    /// <summary>How many cards with this tag the run holds.</summary>
    public int TagCount(RunState state, string tag) => state.CardsTaken.Count(id => _data.Card(id).Tags.Contains(tag));

    private List<TagSynergy> SynergiesCompletedBy(RunState state) =>
        _data.TagSynergies.Where(syn => !state.ActiveSynergies.Contains(syn.Tag) && TagCount(state, syn.Tag) >= syn.Count).ToList();

    /// <summary>Timeout helper: takes the first offered card with default targets.</summary>
    public RunState TimeoutCard(RunState state)
    {
        Expect(state, RunPhase.CardPick);
        var card = state.CardOffers[0];
        return ChooseCard(state, card.Id, DefaultTargets(state, card));
    }

    /// <summary>
    /// Applies a card's effect to the squad. Pure, and usable outside a card pick (tests, previews).
    /// ChoosePlayer needs <see cref="CardTargets.PlayerId"/>; ChooseTwoRoles needs two different roles.
    /// </summary>
    public RunState ApplyCard(RunState state, CardDefinition card, CardTargets targets)
    {
        state = ApplyEffect(state, card.Effect, targets, card.Id, card.Name);
        if (card.Unlocks is { } cosmetic && !state.Unlocks.Contains(cosmetic)) state = state with { Unlocks = [.. state.Unlocks, cosmetic] };
        return state;
    }

    /// <summary>One card effect (a card's, or a tag synergy's bonus). <paramref name="sourceId"/> salts any recruit draw.</summary>
    private RunState ApplyEffect(RunState state, CardEffect effect, CardTargets targets, string sourceId, string sourceName)
    {
        state = ApplyEffectCore(state, effect, targets, sourceId, sourceName);
        if (effect.ClearTilt) return state with { Tilt = new Dictionary<string, double>() };
        if (effect.TiltRelief > 0)
            state = state with { Tilt = state.Tilt.ToDictionary(kv => kv.Key, kv => kv.Value * (1 - Math.Clamp(effect.TiltRelief, 0, 1))) };
        return state;
    }

    private RunState ApplyEffectCore(RunState state, CardEffect effect, CardTargets targets, string sourceId, string sourceName)
    {
        switch (effect.Kind)
        {
            case CardEffectKind.StatBoost:
            {
                var chosen = TargetPlayers(state, effect.Target, targets);
                var squad = Boost(state.Squad, chosen, effect.Stat!.Value, effect.Amount);
                // Phase 6b: one-player cards also lift the rest of the squad a little (they barely moved a team fight before).
                if (effect.SplashAmount != 0)
                {
                    var ids = chosen.Select(p => p.Id).ToHashSet();
                    squad = Boost(squad, squad.Players.Where(p => !ids.Contains(p.Id)).ToList(), effect.Stat.Value, effect.SplashAmount);
                }
                return state with { Squad = squad };
            }

            case CardEffectKind.ClearTilt:
            {
                var squad = state.Squad;
                if (effect.Stat is { } stat && effect.Amount != 0)
                    squad = Boost(squad, TargetPlayers(state, effect.Target, targets), stat, effect.Amount);
                return state with { Squad = squad, Tilt = new Dictionary<string, double>() };
            }

            case CardEffectKind.UnlockSynergy:
            {
                if (targets.RoleA is not { } a || targets.RoleB is not { } b || a == b)
                    throw new ArgumentException($"{sourceName} needs two different roles.", nameof(targets));
                if (a > b) (a, b) = (b, a);
                var existing = state.UnlockedSynergies.FirstOrDefault(s => s.A == a && s.B == b);
                var list = state.UnlockedSynergies.Where(s => s != existing).ToList();
                list.Add(new RoleSynergy(a, b, (existing?.Bonus ?? 0) + effect.Amount));
                return state with { UnlockedSynergies = list };
            }

            case CardEffectKind.RevealPick:
                return state with { PendingReveals = state.PendingReveals + Math.Max(1, effect.Amount), PendingPrep = state.PendingPrep + 1 };

            case CardEffectKind.RosterSwap:
            {
                var weakest = WeakestPlayer(state.Squad);
                bool star = effect.Amount >= 2;
                var tier = star ? RankTier.Challenger : (RankTier)Math.Min((int)weakest.Tier + 1, (int)RankTier.Challenger);
                int minStat = (int)Math.Floor(weakest.Stats.Overall) + Cfg.RosterSwapMinGain;
                var rng = new SeededRng(SubSeed(state.Seed, "recruit:" + sourceId, state.StageIndex, state.CardsTaken.Count));
                var factory = new PlayerFactory(_data, Str($"r{state.StageIndex}.{state.CardsTaken.Count}."));
                var recruit = factory.Recruit(rng, weakest.Role, tier, minStat, star ? Cfg.StarSigningLegendChance : 0,
                    state.Squad.Players.Select(p => p.Handle).ToHashSet());
                var tilt = state.Tilt.Where(kv => kv.Key != weakest.Id).ToDictionary(kv => kv.Key, kv => kv.Value);
                return state with { Squad = state.Squad.ReplacePlayer(weakest, recruit), Tilt = tilt };
            }

            case CardEffectKind.AllStats:
            {
                var squad = state.Squad;
                foreach (var stat in Enum.GetValues<StatKind>())
                    squad = Boost(squad, TargetPlayers(state with { Squad = squad }, effect.Target, targets), stat, effect.Amount);
                return state with { Squad = squad };
            }

            case CardEffectKind.AutoGoodCalls:
                return state with { PendingAutoCalls = state.PendingAutoCalls + Math.Max(1, effect.Amount) };

            default:
                throw new ArgumentOutOfRangeException(nameof(effect), effect.Kind, "Unknown card effect.");
        }
    }

    /// <summary>
    /// Sensible targets for a card: ChoosePlayer goes to whoever it helps most (by <see cref="RunAdvisor.TeamPower"/>),
    /// ChooseTwoRoles to the first role pair without a synergy yet. Used for timeouts and bots.
    /// </summary>
    public CardTargets DefaultTargets(RunState state, CardDefinition card)
    {
        switch (card.Effect.Target)
        {
            case CardTarget.ChoosePlayer:
            {
                var advisor = new RunAdvisor(this);
                var best = state.Squad.Players
                    .Select(p => (Player: p, Power: advisor.TeamPower(ApplyCard(state, card, new CardTargets(PlayerId: p.Id)))))
                    .OrderByDescending(x => x.Power).ThenBy(x => (int)x.Player.Role)
                    .First();
                return new CardTargets(PlayerId: best.Player.Id);
            }
            case CardTarget.ChooseTwoRoles:
            {
                var pairs = RolePairs();
                var free = pairs.FirstOrDefault(p => !state.UnlockedSynergies.Any(s => s.A == p.A && s.B == p.B));
                var (a, b) = free == default ? pairs[0] : free;
                return new CardTargets(RoleA: a, RoleB: b);
            }
            default:
                return CardTargets.None;
        }
    }

    /// <summary>The player a Roster Swap replaces: lowest overall, ties broken by role order.</summary>
    public static Player WeakestPlayer(Team squad) =>
        squad.Players.OrderBy(p => p.Stats.Overall).ThenBy(p => (int)p.Role).First();

    // ------------------------------------------------------------------ score and leaderboard

    public int Score(RunState state) => _scoring.RunScore(state.SeriesLog, state.Status == RunStatus.Champion);

    public SeriesScore ScoreOf(SeriesStats series) => _scoring.Score(series);

    /// <summary>The results screen's score chips for a series ("SWEEP x2.0", "BIG BRAIN CALLS +150").</summary>
    public IReadOnlyList<ScoreChip> ChipsOf(SeriesStats series) => _scoring.Chips(series);

    /// <summary>Records the run time as measured by the UI.</summary>
    public static RunState WithRunSeconds(RunState state, double seconds) => state with { RunSeconds = seconds };

    /// <summary>The leaderboard row for a finished (or abandoned) run. The UI supplies the time.</summary>
    public LeaderboardEntry ToLeaderboardEntry(RunState state, DateTime playedAtUtc)
    {
        var stage = StageOf(state);
        return new LeaderboardEntry(state.Username, Score(state), stage.Id, stage.Name, state.Status == RunStatus.Champion, state.RunSeconds, playedAtUtc);
    }

    // ------------------------------------------------------------------ internals

    private RunState EnterStage(RunState state, int stageIndex, int attempt)
    {
        var stage = Stages[stageIndex];
        ulong seriesSeed = SubSeed(state.Seed, "series:" + stage.Id, attempt);
        var factory = new PlayerFactory(_data, Str($"o{stageIndex}.{attempt}."));
        var opponent = factory.OpponentFor(new SeededRng(SubSeed(seriesSeed, "opponent")), stage);
        var series = new SeriesState
        {
            StageId = stage.Id,
            Attempt = attempt,
            Seed = seriesSeed,
            Opponent = opponent,
            BestOf = stage.BestOf,
        };
        return StartGame(state with { StageIndex = stageIndex, Series = series, CardOffers = [] });
    }

    /// <summary>Opens the draft for the series' next game, using a pending VOD Review if there is one.</summary>
    private RunState StartGame(RunState state)
    {
        var draft = new DraftState();
        if (state.PendingReveals > 0)
        {
            var rng = new SeededRng(SubSeed(GameSeed(state), "reveal"));
            var role = Roles.All[rng.NextInt(Roles.All.Length)];
            var hero = _draftAi.Pick(rng, role, [], [], new HashSet<string>(), OpponentSkill(state));
            draft = draft with { Revealed = new RevealedPick(role, hero) };
            state = state with { PendingReveals = state.PendingReveals - 1 };
        }
        return ContinueDraft(state with { Phase = RunPhase.Draft, Draft = draft, PendingMatch = null });
    }

    /// <summary>Lets the AI pick for the opponent until it's your turn; builds the match when the draft is complete.</summary>
    private RunState ContinueDraft(RunState state)
    {
        var draft = state.Draft!;
        while (draft.NextSide == Side.Red)
        {
            var role = draft.NextRole(Side.Red)!.Value;
            var taken = draft.Taken;
            Hero hero;
            if (draft.Revealed is { } rev && rev.Role == role && !taken.Contains(rev.Hero.Id))
                hero = rev.Hero;
            else
            {
                // Keep the revealed hero for its role: the AI doesn't spend it on another role first.
                IReadOnlySet<string> unavailable = taken;
                if (draft.Revealed is { } r && r.Role != role
                    && !draft.Picks.Any(p => p.Side == Side.Red && p.Role == r.Role))
                    unavailable = new HashSet<string>(taken) { r.Hero.Id };
                var rng = new SeededRng(SubSeed(GameSeed(state), "pick", draft.Picks.Count));
                hero = _draftAi.Pick(rng, role, draft.HeroesOf(Side.Red), draft.HeroesOf(Side.Blue), unavailable, OpponentSkill(state));
            }
            draft = draft with { Picks = [.. draft.Picks, new DraftPick(Side.Red, role, hero)] };
        }
        state = state with { Draft = draft };
        return draft.IsComplete ? BuildMatch(state) : state;
    }

    private RunState BuildMatch(RunState state)
    {
        var stage = StageOf(state);
        var series = state.Series!;
        var tilt = new Dictionary<string, double>();
        foreach (var p in state.Squad.Players) tilt[p.Id] = state.Tilt.GetValueOrDefault(p.Id);
        foreach (var p in series.Opponent.Players) tilt[p.Id] = series.OpponentTilt.GetValueOrDefault(p.Id);

        var setup = new MatchSetup
        {
            Seed = SubSeed(GameSeed(state), "match"),
            Blue = state.Squad,
            Red = series.Opponent,
            BlueComp = state.Draft!.CompOf(Side.Blue),
            RedComp = state.Draft.CompOf(Side.Red),
            Shotcalls = stage.Shotcalls,
            BestOf = stage.BestOf,
            CallingSide = Side.Blue,
            StartingTilt = tilt,
            BlueSynergies = state.UnlockedSynergies,
            AutoGoodCalls = state.PendingAutoCalls > 0,
            SmiteDuels = stage.SmiteDuel,
            PrepEdge = state.PendingPrep > 0 ? Cfg.VodReviewEdge : 0,
            // Phase 6b: OUTPLAY / SKILLSHOT mini-games (per stage), at least one chance every two matches where they're on.
            Minigames = MinigameRules.Schedule(SubSeed(GameSeed(state), "minigames"), stage, Cfg, _data.Sim, force: state.MatchesWithoutMinigame >= 1),
            MinigameDifficulty = MinigameRules.Difficulty(stage.OpponentRating),
        };
        return state with
        {
            Phase = RunPhase.Match, PendingMatch = setup,
            PendingAutoCalls = Math.Max(0, state.PendingAutoCalls - 1), PendingPrep = Math.Max(0, state.PendingPrep - 1),
        };
    }

    private RunState ResolveSeries(RunState state, StageDefinition stage, SeriesState series)
    {
        var stats = new SeriesStats(stage.Id, stage.BestOf, series.Games, series.Tweeted);
        state = state with
        {
            SeriesLog = [.. state.SeriesLog, stats],
            History = [.. state.History, new MatchRecord(stage.Id, series.Opponent.Name, stats.Won, stats.Wins, stats.Losses, series.Seed, series.Tweeted)],
        };
        if (series.Tweeted && !stats.Won)
        {
            // The tweet backfired: your Mid reads the replies.
            var mid = state.Squad[Role.Mid];
            var tilt = new Dictionary<string, double>(state.Tilt);
            tilt[mid.Id] = Math.Clamp(tilt.GetValueOrDefault(mid.Id) + Cfg.TweetLossTilt, 0, 1);
            state = state with { Tilt = tilt };
        }

        if (stats.Won)
        {
            state = state with { CardTier = Math.Max(state.CardTier, stage.UnlocksCardTier ?? 0) };
            if (state.StageIndex == Stages.Count - 1)
                return state with { Phase = RunPhase.Ended, Status = RunStatus.Champion };
            return state with { Phase = RunPhase.CardPick, CardOffers = OfferCards(state) };
        }

        if (stage.LossRule == LossRule.LoseLife && state.Lives > 1)
        {
            state = state with { Lives = state.Lives - 1 };
            return Cfg.RetryStageAfterLostLife || state.StageIndex == Stages.Count - 1
                ? EnterStage(state, state.StageIndex, series.Attempt + 1)
                : EnterStage(state, state.StageIndex + 1, attempt: 0);
        }
        int lives = stage.LossRule == LossRule.LoseLife ? 0 : state.Lives;
        return state with { Lives = lives, Phase = RunPhase.Ended, Status = RunStatus.Eliminated };
    }

    /// <summary>Up to <c>cardOffers</c> distinct cards the squad's tier allows, drawn by rarity weight.</summary>
    internal IReadOnlyList<CardDefinition> OfferCards(RunState state)
    {
        var rng = new SeededRng(SubSeed(state.Seed, "cards", state.StageIndex, state.Series?.Attempt ?? 0));
        var pool = _data.Cards
            .Where(c => c.MinTier <= state.CardTier && _data.RarityWeight(c.Rarity) > 0 && (c.MaxLives is null || state.Lives <= c.MaxLives))
            .ToList();
        var offers = new List<CardDefinition>();
        while (offers.Count < Cfg.CardOffers && pool.Count > 0)
        {
            int total = pool.Sum(c => _data.RarityWeight(c.Rarity));
            int roll = rng.NextInt(total);
            int i = 0;
            while (roll >= _data.RarityWeight(pool[i].Rarity)) roll -= _data.RarityWeight(pool[i++].Rarity);
            offers.Add(pool[i]);
            pool.RemoveAt(i);
        }
        return offers;
    }

    private IReadOnlyList<Player> TargetPlayers(RunState state, CardTarget target, CardTargets targets) => target switch
    {
        CardTarget.WholeTeam => state.Squad.Players,
        CardTarget.WeakestPlayer => [WeakestPlayer(state.Squad)],
        CardTarget.ChoosePlayer => [state.Squad.Players.FirstOrDefault(p => p.Id == targets.PlayerId)
                                    ?? throw new ArgumentException("This card needs a player from your squad.", nameof(targets))],
        _ => [],
    };

    private static Team Boost(Team squad, IReadOnlyList<Player> players, StatKind stat, int amount)
    {
        var ids = players.Select(p => p.Id).ToHashSet();
        return squad with { Players = squad.Players.Select(p => ids.Contains(p.Id) ? p with { Stats = p.Stats.Add(stat, amount) } : p).ToList() };
    }

    private IReadOnlyDictionary<string, double> CarryTilt(IReadOnlyDictionary<string, double> endTilt, IReadOnlySet<string> ids)
    {
        var carried = new Dictionary<string, double>();
        foreach (var (id, tilt) in endTilt)
            if (ids.Contains(id) && tilt * Cfg.TiltCarry > 0) carried[id] = Math.Clamp(tilt * Cfg.TiltCarry, 0, 1);
        return carried;
    }

    private IReadOnlySet<string> BlueTaken(RunState state)
    {
        var taken = new HashSet<string>(state.Draft!.Taken);
        taken.UnionWith(state.Series!.LockedHeroIds);
        return taken;
    }

    private double OpponentSkill(RunState state) => QuickMatch.OpponentDraftSkill(StageOf(state));

    private static ulong GameSeed(RunState state) => SubSeed(state.Series!.Seed, "game", state.Series.GameIndex);

    private static (Role A, Role B)[] RolePairs() =>
        [(Role.Bot, Role.Support), (Role.Jungle, Role.Mid), (Role.Top, Role.Jungle), (Role.Mid, Role.Support), (Role.Jungle, Role.Support),
         (Role.Mid, Role.Bot), (Role.Top, Role.Mid), (Role.Top, Role.Support), (Role.Jungle, Role.Bot), (Role.Top, Role.Bot)];

    /// <summary>A stable sub-seed for one part of the run (e.g. "series:circuit", attempt 1).</summary>
    public static ulong SubSeed(ulong root, string tag, int a = 0, int b = 0) =>
        new SeededRng(root ^ SeededRng.Hash(Str($"{tag}|{a}|{b}"))).NextULong();

    private static string Str(FormattableString s) => s.ToString(CultureInfo.InvariantCulture);

    private static void Expect(RunState state, RunPhase phase)
    {
        if (state.Phase != phase) throw new InvalidOperationException($"The run is in {state.Phase}, not {phase}.");
    }
}
