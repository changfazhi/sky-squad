using System.Text.Json;
using SkySquad.Core.Data;
using SkySquad.Core.Models;
using SkySquad.Core.Run;
using SkySquad.Core.Sim;

namespace SkySquad.Core.Tests;

public class RunEngineTests
{
    private static readonly GameData Data = GameData.LoadEmbedded();
    private readonly RunEngine _engine = new(Data);

    // ------------------------------------------------------------------ helpers

    private static int StageIndex(string id) => Data.Stages.Stages.ToList().FindIndex(s => s.Id == id);

    /// <summary>A finished match with a chosen winner and kill score (no other events).</summary>
    private static MatchResult Fake(RunState state, Side winner, int blueKills = 10, int redKills = 5, IEnumerable<MatchEvent>? extra = null)
    {
        var setup = state.PendingMatch!;
        var events = new List<MatchEvent> { new MatchStarted(setup.Blue.Name, setup.Red.Name) };
        if (extra is not null) events.AddRange(extra);
        events.Add(new MatchEnded(winner, blueKills, redKills, false) { Minute = 28 });
        return new MatchResult(setup, events, winner, new Dictionary<string, double>());
    }

    /// <summary>
    /// The Grand Final as it was before the Phase 3 time levers: every game played, fearless lock on.
    /// The data now plays it as one match, but the per-game and fearless code paths stay tested.
    /// </summary>
    private readonly RunEngine _perGameFinal = new(Data.WithStage("gc-final", s => s with { SeriesAsOneMatch = false, Fearless = true }));

    /// <summary>Drafts automatically and hands in a fake result for one game.</summary>
    private RunState PlayGame(RunState state, bool win, RunEngine? engine = null)
    {
        engine ??= _engine;
        state = engine.AutoDraft(state, 0.6);
        Assert.Equal(RunPhase.Match, state.Phase);
        return engine.CompleteMatch(state, Fake(state, win ? Side.Blue : Side.Red));
    }

    /// <summary>Wins every game until the run reaches <paramref name="stageId"/>, taking the first card each time.</summary>
    private RunState ReachStage(string stageId, ulong seed = 7, RunEngine? engine = null)
    {
        engine ??= _engine;
        var state = engine.AutoScout(engine.Start(seed, "TEST"));
        int target = StageIndex(stageId);
        while (state.StageIndex < target)
        {
            state = PlayGame(state, win: true, engine);
            if (state.Phase == RunPhase.CardPick) state = engine.TimeoutCard(state);
        }
        Assert.Equal(RunPhase.Draft, state.Phase);
        return state;
    }

    private static string Json(RunState s) => JsonSerializer.Serialize(s, GameData.JsonOptions);

    private RunState AtCardPick(ulong seed = 7)
    {
        var state = PlayGame(ReachStage("open-qualifier", seed), win: true);
        Assert.Equal(RunPhase.CardPick, state.Phase);
        return state;
    }

    private static CardDefinition Card(string id) => Data.Cards.First(c => c.Id == id);

    // ------------------------------------------------------------------ determinism

    [Fact]
    public void SameSeedAndInputs_GiveTheSameRun()
    {
        var bot = new RunBot(_engine);
        foreach (ulong seed in new ulong[] { 1, 42, 9001 })
        {
            var (a, statsA) = bot.Play(seed, BotPolicy.Decent);
            var (b, statsB) = bot.Play(seed, BotPolicy.Decent);
            Assert.Equal(Json(a), Json(b));
            Assert.Equal(_engine.Score(a), _engine.Score(b));
            Assert.Equal(statsA, statsB);
        }
    }

    [Fact]
    public void DifferentSeeds_GiveDifferentRuns()
    {
        var a = _engine.Start(1, "A");
        var b = _engine.Start(2, "A");
        Assert.NotEqual(a.ScoutingPool.Select(p => p.Handle), b.ScoutingPool.Select(p => p.Handle));
    }

    [Fact]
    public void ACardChoice_DoesNotReshuffleTheNextOpponent()
    {
        var atCard = AtCardPick();
        var viaA = _engine.ChooseCard(atCard, atCard.CardOffers[0].Id, _engine.DefaultTargets(atCard, atCard.CardOffers[0]));
        var viaB = _engine.ChooseCard(atCard, atCard.CardOffers[1].Id, _engine.DefaultTargets(atCard, atCard.CardOffers[1]));
        Assert.Equal(viaA.Series!.Opponent.Name, viaB.Series!.Opponent.Name);
        Assert.Equal(viaA.Series.Opponent.Players.Select(p => p.Stats), viaB.Series.Opponent.Players.Select(p => p.Stats));
    }

    [Fact]
    public void PlayerIds_AreUniqueAcrossSquadAndOpponents()
    {
        var state = ReachStage("gc-final");
        var ids = state.Squad.Players.Concat(state.Series!.Opponent.Players).Select(p => p.Id).ToList();
        Assert.Equal(ids.Count, ids.Distinct().Count());
    }

    // ------------------------------------------------------------------ scouting and draft

    [Fact]
    public void Scouting_PickReplacesSameRole_AndNeedsAllFiveRoles()
    {
        var state = _engine.Start(3, "TEST");
        Assert.Equal(15, state.ScoutingPool.Count);
        var tops = state.ScoutingPool.Where(p => p.Role == Role.Top).ToList();
        state = _engine.PickScout(state, tops[0].Id);
        state = _engine.PickScout(state, tops[1].Id);
        Assert.Equal([tops[1].Id], state.ScoutPicks);
        Assert.Throws<InvalidOperationException>(() => _engine.FinishScouting(state));

        foreach (var role in Roles.All.Skip(1))
            state = _engine.PickScout(state, state.ScoutingPool.First(p => p.Role == role).Id);
        state = _engine.FinishScouting(state);
        Assert.Equal(RunPhase.Draft, state.Phase);
        Assert.Equal(1, state.StageIndex);
        Assert.Equal(tops[1].Id, state.Squad[Role.Top].Id);
        Assert.NotNull(state.Series!.Opponent);
    }

    [Fact]
    public void Draft_FollowsSnakeOrder_AndRejectsIllegalPicks()
    {
        var state = _engine.AutoScout(_engine.Start(5, "TEST"));
        Assert.Equal(Role.Top, _engine.DraftRole(state));
        Assert.Empty(state.Draft!.Picks);

        Assert.Throws<ArgumentException>(() => _engine.DraftPick(state, "no-such-hero"));

        state = _engine.DraftPick(state, _engine.LegalPicks(state)[0].Id);
        // B, then the AI's R, R; your turn again for Jungle.
        Assert.Equal(3, state.Draft!.Picks.Count);
        Assert.Equal([Side.Blue, Side.Red, Side.Red], state.Draft.Picks.Select(p => p.Side));
        Assert.Equal(Role.Jungle, _engine.DraftRole(state));
        Assert.DoesNotContain(_engine.LegalPicks(state), h => state.Draft.Taken.Contains(h.Id));

        state = _engine.AutoDraft(state);
        Assert.Equal(RunPhase.Match, state.Phase);
        var setup = state.PendingMatch!;
        var heroes = setup.BlueComp.Picks.Values.Concat(setup.RedComp.Picks.Values).Select(h => h.Id).ToList();
        Assert.Equal(10, heroes.Distinct().Count());
    }

    [Fact]
    public void CompleteMatch_RejectsAResultFromAnotherMatch()
    {
        var a = _engine.AutoDraft(_engine.AutoScout(_engine.Start(1, "A")));
        var b = _engine.AutoDraft(_engine.AutoScout(_engine.Start(2, "B")));
        Assert.Throws<ArgumentException>(() => _engine.CompleteMatch(a, Fake(b, Side.Blue)));
    }

    // ------------------------------------------------------------------ lives and knockout

    [Fact]
    public void LosingTheFirstStage_EndsTheRun()
    {
        var state = PlayGame(ReachStage("open-qualifier"), win: false);
        Assert.Equal(RunPhase.Ended, state.Phase);
        Assert.Equal(RunStatus.Eliminated, state.Status);
        Assert.Equal(StageIndex("open-qualifier"), state.StageIndex);
        Assert.Equal(Data.Stages.StartingLives, state.Lives);
        Assert.Throws<InvalidOperationException>(() => _engine.AutoDraft(state));
    }

    [Fact]
    public void LosingALifeStage_CostsALife_ThenReplaysTheStage_UntilLivesRunOut()
    {
        var state = ReachStage("circuit");
        var firstOpponent = state.Series!.Opponent.Name + string.Join(",", state.Series.Opponent.Players.Select(p => p.Handle));

        state = PlayGame(state, win: false);
        Assert.Equal(RunStatus.InProgress, state.Status);
        Assert.Equal(Data.Stages.StartingLives - 1, state.Lives);
        Assert.Equal(StageIndex("circuit"), state.StageIndex);
        Assert.Equal(1, state.Series!.Attempt);
        Assert.NotEqual(firstOpponent, state.Series.Opponent.Name + string.Join(",", state.Series.Opponent.Players.Select(p => p.Handle)));
        Assert.Equal(RunPhase.Draft, state.Phase);
        Assert.Empty(state.CardOffers);

        while (state.Status == RunStatus.InProgress) state = PlayGame(state, win: false);
        Assert.Equal(RunStatus.Eliminated, state.Status);
        Assert.Equal(0, state.Lives);
        Assert.Equal(Data.Stages.StartingLives, state.History.Count(h => !h.Won));
    }

    [Fact]
    public void Semifinal_IsKnockout_EvenWithLivesLeft()
    {
        var state = ReachStage("gc-semifinal");
        Assert.Equal(Data.Stages.StartingLives, state.Lives);
        state = PlayGame(state, win: false);
        Assert.Equal(RunStatus.Eliminated, state.Status);
    }

    [Fact]
    public void WinningPromotion_UnlocksCardTier1()
    {
        var state = ReachStage("promotion");
        Assert.Equal(0, state.CardTier);
        state = PlayGame(state, win: true);
        Assert.Equal(1, state.CardTier);
        Assert.Equal(RunPhase.CardPick, state.Phase);
    }

    [Fact]
    public void Tilt_CarriesIntoTheNextMatch_Decayed()
    {
        var state = _engine.AutoDraft(ReachStage("circuit"));
        // A real sim result (real end tilt), scored as a loss so the stage replays straight into the next draft.
        var result = _engine.SimulateMatch(state) with { Winner = Side.Red };
        var after = _engine.CompleteMatch(state, result);
        Assert.Equal(RunPhase.Draft, after.Phase);

        var tilted = state.Squad.Players.Where(p => result.EndTilt[p.Id] > 0).ToList();
        Assert.NotEmpty(tilted);
        foreach (var p in tilted)
            Assert.Equal(result.EndTilt[p.Id] * Data.Run.TiltCarry, after.Tilt[p.Id], 9);
        Assert.DoesNotContain(after.Tilt.Keys, id => state.Series!.Opponent.Players.Any(o => o.Id == id));

        after = _engine.AutoDraft(after);
        foreach (var p in tilted)
            Assert.Equal(after.Tilt[p.Id], after.PendingMatch!.StartingTilt[p.Id]);
    }

    // ------------------------------------------------------------------ series

    [Fact]
    public void SeriesAsOneMatch_DerivesAScoreConsistentWithTheWinner()
    {
        var nationals = Data.Stage("nationals");
        var semi = Data.Stage("gc-semifinal");
        for (ulong seed = 0; seed < 300; seed++)
        {
            foreach (var stage in new[] { nationals, semi })
            {
                var setup = QuickMatch.Create(Data, seed, stage);
                var result = MatchSim.Simulate(setup, Data);
                var games = SeriesRules.Derive(result, stage.BestOf, seed, Data.Run.Series);
                var series = new Meta.SeriesStats(stage.Id, stage.BestOf, games);
                int needed = stage.BestOf / 2 + 1;
                Assert.Equal(result.BlueWon, series.Won);
                Assert.Equal(needed, Math.Max(series.Wins, series.Losses));
                Assert.InRange(Math.Min(series.Wins, series.Losses), 0, needed - 1);
                Assert.Equal(result.BlueWon, games[0].Won); // the real game comes first
                Assert.Equal(series.Won, games[^1].Won);    // the deciding game is the winner's
            }
        }
    }

    [Fact]
    public void SeriesDerivation_BiggerMargin_SweepsMoreOften()
    {
        var stage = Data.Stage("gc-semifinal");
        int Sweeps(int blueKills, int redKills)
        {
            int sweeps = 0;
            for (ulong seed = 0; seed < 2000; seed++)
            {
                var setup = QuickMatch.Create(Data, 1, stage);
                var match = new MatchResult(setup, [new MatchEnded(Side.Blue, blueKills, redKills, false)], Side.Blue, new Dictionary<string, double>());
                if (SeriesRules.Derive(match, 5, seed, Data.Run.Series).Count(g => !g.Won) == 0) sweeps++;
            }
            return sweeps;
        }
        Assert.True(Sweeps(25, 5) > Sweeps(10, 9) + 300);
    }

    [Fact]
    public void SeriesAsOneMatch_StagePlaysOneMatchAndRecordsTheFullSeries()
    {
        var state = ReachStage("nationals");
        state = PlayGame(state, win: true);
        Assert.Equal(RunPhase.CardPick, state.Phase);
        var series = state.LastSeries!;
        Assert.Equal("nationals", series.StageId);
        Assert.Equal(2, series.Wins);
        Assert.True(series.Losses <= 1);
        Assert.Equal(series.Wins, state.History[^1].SeriesWins);
    }

    [Fact]
    public void GrandFinal_IsOneMatch_ByDefault_WithFearlessOff()
    {
        var stage = Data.Stage("gc-final");
        Assert.True(stage.SeriesAsOneMatch);
        Assert.False(stage.Fearless);

        var won = PlayGame(ReachStage("gc-final"), win: true);
        Assert.Equal(RunStatus.Champion, won.Status);
        Assert.Equal(3, won.LastSeries!.Wins);
        Assert.Empty(won.Series!.LockedHeroIds);

        var lost = PlayGame(ReachStage("gc-final"), win: false);
        Assert.Equal(RunStatus.Eliminated, lost.Status);
        Assert.Equal(3, lost.LastSeries!.Losses);
    }

    [Fact]
    public void PerGameGrandFinal_PlaysEachGame_UntilThreeWins_ThenChampion()
    {
        var state = ReachStage("gc-final", engine: _perGameFinal);
        bool[] script = [true, false, true, false, true];
        for (int i = 0; i < script.Length; i++)
        {
            Assert.Equal(i, state.Series!.GameIndex);
            state = PlayGame(state, script[i], _perGameFinal);
            if (i < script.Length - 1) Assert.Equal(RunPhase.Draft, state.Phase);
        }
        Assert.Equal(RunPhase.Ended, state.Phase);
        Assert.Equal(RunStatus.Champion, state.Status);
        Assert.Equal(5, state.LastSeries!.Games.Count);
        Assert.Equal(3, state.LastSeries.Wins);
        Assert.Equal(StageIndex("gc-final"), state.StageIndex);
        Assert.Empty(state.CardOffers);
    }

    [Fact]
    public void PerGameGrandFinal_ThreeLosses_Eliminates()
    {
        var state = ReachStage("gc-final", engine: _perGameFinal);
        for (int i = 0; i < 3; i++) state = PlayGame(state, win: false, _perGameFinal);
        Assert.Equal(RunStatus.Eliminated, state.Status);
        Assert.Equal(3, state.LastSeries!.Losses);
    }

    [Fact]
    public void Fearless_LocksYourMvpHero_ForYourTeamOnly()
    {
        var engine = _perGameFinal;
        var state = engine.AutoDraft(ReachStage("gc-final", engine: engine), 0.6);
        var mid = state.Squad[Role.Mid];
        var midHero = state.PendingMatch!.BlueComp[Role.Mid];
        var top = state.Squad[Role.Top];
        // Mid is MVP of two fights, Top of one (and has more lane kills): MVP count wins.
        var events = new MatchEvent[]
        {
            new LaneKill(Side.Blue, Lane.Top, top.Id, state.Series!.Opponent[Role.Top].Id, false),
            new LaneKill(Side.Blue, Lane.Top, top.Id, state.Series.Opponent[Role.Top].Id, false),
            new TeamFight(Side.Blue, 3, 1, mid.Id, null),
            new TeamFight(Side.Blue, 3, 1, mid.Id, null),
            new TeamFight(Side.Blue, 3, 1, top.Id, null),
        };
        state = engine.CompleteMatch(state, Fake(state, Side.Blue, extra: events));

        Assert.Equal([midHero.Id], state.Series!.LockedHeroIds);
        Assert.Equal(RunPhase.Draft, state.Phase);
        // Your picks never include it again this series...
        for (int game = 0; game < 2; game++)
        {
            while (state.Phase == RunPhase.Draft)
            {
                Assert.All(state.Series!.LockedHeroIds, id => Assert.DoesNotContain(engine.LegalPicks(state), h => h.Id == id));
                state = engine.AutoDraftPick(state, 1.0);
            }
            Assert.DoesNotContain(state.PendingMatch!.BlueComp.Picks.Values, h => state.Series!.LockedHeroIds.Contains(h.Id));
            state = engine.CompleteMatch(state, Fake(state, Side.Red));
        }
        // ...and one more hero is locked per game played.
        Assert.Equal(3, state.Series!.LockedHeroIds.Count);
    }

    [Fact]
    public void Fearless_OnlyAppliesToTheGrandFinal()
    {
        var state = ReachStage("gc-semifinal");
        state = PlayGame(state, win: true);
        Assert.Empty(state.Series!.LockedHeroIds);
    }

    [Fact]
    public void Mvp_FallsBackToLaneKills_ThenRoleOrder()
    {
        var state = _engine.AutoDraft(ReachStage("gc-final"));
        var bot = state.Squad[Role.Bot];
        var withKills = Fake(state, Side.Blue, extra: [new LaneKill(Side.Blue, Lane.Bot, bot.Id, state.Series!.Opponent[Role.Bot].Id, false)]);
        Assert.Equal(bot.Id, SeriesRules.Mvp(withKills).Id);
        Assert.Equal(Role.Top, SeriesRules.Mvp(Fake(state, Side.Blue)).Role);
    }

    // ------------------------------------------------------------------ cards

    [Fact]
    public void CardOffers_AreDistinct_AndRespectTheTier()
    {
        var tier0 = Data.Cards.Where(c => c.MinTier == 0).Select(c => c.Id).ToHashSet();
        bool sawEpic = false;
        for (ulong seed = 0; seed < 200; seed++)
        {
            var state = new RunState { Seed = seed, StageIndex = 2 };
            var offers = _engine.OfferCards(state);
            Assert.Equal(Data.Run.CardOffers, offers.Count);
            Assert.Equal(offers.Count, offers.Select(c => c.Id).Distinct().Count());
            Assert.All(offers, c => Assert.Contains(c.Id, tier0));

            var tier1 = _engine.OfferCards(state with { CardTier = 1 });
            Assert.Equal(tier1.Count, tier1.Select(c => c.Id).Distinct().Count());
            sawEpic |= tier1.Any(c => c.Rarity == CardRarity.Epic);
        }
        Assert.True(sawEpic, "Tier 1 offers never contained an Epic card.");
    }

    [Fact]
    public void StatBoost_ChoosePlayer_BoostsThatPlayer_AndSplashesTheRest()
    {
        var state = AtCardPick();
        var target = state.Squad[Role.Mid];
        var effect = Data.Card("bootcamp").Effect;
        var after = _engine.ApplyCard(state, Card("bootcamp"), new CardTargets(PlayerId: target.Id));
        Assert.Equal(Math.Min(100, target.Stats.Mechanics + effect.Amount), after.Squad[Role.Mid].Stats.Mechanics);
        // Phase 6b: everyone else gets the smaller splash, and only in that stat.
        foreach (var role in Roles.All.Where(r => r != Role.Mid))
        {
            Assert.Equal(Math.Min(100, state.Squad[role].Stats.Mechanics + effect.SplashAmount), after.Squad[role].Stats.Mechanics);
            Assert.Equal(state.Squad[role].Stats.Macro, after.Squad[role].Stats.Macro);
        }
        Assert.Throws<ArgumentException>(() => _engine.ApplyCard(state, Card("bootcamp"), CardTargets.None));
    }

    [Fact]
    public void StatBoost_WholeTeam_BoostsEveryone()
    {
        var state = AtCardPick();
        var after = _engine.ApplyCard(state, Card("team-dinner"), CardTargets.None);
        foreach (var role in Roles.All)
            Assert.Equal(Math.Min(100, state.Squad[role].Stats.Teamwork + Data.Card("team-dinner").Effect.Amount), after.Squad[role].Stats.Teamwork);
    }

    [Fact]
    public void ClearTilt_ClearsTilt_AndBoostsMentality()
    {
        var state = AtCardPick();
        state = state with { Tilt = state.Squad.Players.ToDictionary(p => p.Id, _ => 0.4) };
        var after = _engine.ApplyCard(state, Card("sports-psych"), CardTargets.None);
        Assert.Empty(after.Tilt);
        foreach (var role in Roles.All)
            Assert.Equal(Math.Min(100, state.Squad[role].Stats.Mentality + 4), after.Squad[role].Stats.Mentality);
    }

    [Fact]
    public void UnlockSynergy_AddsARoleSynergy_ThatReachesTheNextMatch()
    {
        var state = AtCardPick();
        var card = state.CardOffers.FirstOrDefault(c => c.Id == "scrim-block");
        Assert.Throws<ArgumentException>(() => _engine.ApplyCard(state, Card("scrim-block"), new CardTargets(RoleA: Role.Mid, RoleB: Role.Mid)));

        var after = _engine.ApplyCard(state, Card("scrim-block"), new CardTargets(RoleA: Role.Support, RoleB: Role.Bot));
        Assert.Equal([new RoleSynergy(Role.Bot, Role.Support, 5)], after.UnlockedSynergies);
        var twice = _engine.ApplyCard(after, Card("scrim-block"), new CardTargets(RoleA: Role.Bot, RoleB: Role.Support));
        Assert.Equal([new RoleSynergy(Role.Bot, Role.Support, 10)], twice.UnlockedSynergies);

        if (card is null) state = state with { CardOffers = [.. state.CardOffers, Card("scrim-block")] };
        var next = _engine.AutoDraft(_engine.ChooseCard(state, "scrim-block", new CardTargets(RoleA: Role.Jungle, RoleB: Role.Mid)));
        Assert.Contains(new RoleSynergy(Role.Jungle, Role.Mid, 5), next.PendingMatch!.BlueSynergies);
    }

    [Fact]
    public void RevealPick_ShowsAnOpponentPick_ThatTheAiThenMakes()
    {
        int honoured = 0;
        for (ulong seed = 0; seed < 20; seed++)
        {
            var state = AtCardPick(seed);
            state = state with { CardOffers = [Card("vod-review")] };
            state = _engine.ChooseCard(state, "vod-review");
            Assert.Equal(0, state.PendingReveals);
            var revealed = state.Draft!.Revealed;
            Assert.NotNull(revealed);

            state = _engine.AutoDraft(state, 0.0);
            var redHero = state.PendingMatch!.RedComp[revealed!.Role];
            bool sniped = state.PendingMatch.BlueComp.Picks.Values.Any(h => h.Id == revealed.Hero.Id);
            if (!sniped)
            {
                Assert.Equal(revealed.Hero, redHero);
                honoured++;
            }

            // Only the next match gets the reveal.
            state = _engine.CompleteMatch(state, Fake(state, Side.Blue));
            if (state.Phase == RunPhase.CardPick)
            {
                var other = state.CardOffers.First(c => c.Effect.Kind != CardEffectKind.RevealPick);
                state = _engine.ChooseCard(state, other.Id, _engine.DefaultTargets(state, other));
            }
            if (state.Phase == RunPhase.Draft) Assert.Null(state.Draft!.Revealed);
        }
        Assert.True(honoured > 10);
    }

    [Fact]
    public void RosterSwap_ReplacesTheWeakestPlayer_WithABetterOne()
    {
        for (ulong seed = 0; seed < 30; seed++)
        {
            var state = AtCardPick(seed);
            var weakest = RunEngine.WeakestPlayer(state.Squad);
            state = state with { Tilt = new Dictionary<string, double> { [weakest.Id] = 0.5 } };

            var after = _engine.ApplyCard(state, Card("roster-swap"), CardTargets.None);
            var recruit = after.Squad[weakest.Role];
            Assert.NotEqual(weakest.Id, recruit.Id);
            Assert.True(recruit.Stats.Overall > weakest.Stats.Overall);
            Assert.True(recruit.Tier >= weakest.Tier);
            Assert.False(after.Tilt.ContainsKey(weakest.Id));
            Assert.Equal(5, after.Squad.Players.Select(p => p.Handle).Distinct().Count());

            var star = _engine.ApplyCard(state, Card("star-signing"), CardTargets.None).Squad[weakest.Role];
            Assert.Equal(RankTier.Challenger, star.Tier);
            Assert.True(star.Stats.Overall > weakest.Stats.Overall);
        }
    }

    [Fact]
    public void ChooseCard_RecordsIt_AndMovesToTheNextStage()
    {
        var state = AtCardPick();
        var card = state.CardOffers[0];
        var next = _engine.ChooseCard(state, card.Id, _engine.DefaultTargets(state, card));
        Assert.Equal([card.Id], next.CardsTaken);
        Assert.Equal(state.StageIndex + 1, next.StageIndex);
        Assert.Equal(RunPhase.Draft, next.Phase);
        Assert.Throws<ArgumentException>(() => _engine.ChooseCard(state, "not-offered"));
    }

    [Fact]
    public void EveryCardInData_CanBeAppliedWithDefaultTargets()
    {
        var state = AtCardPick();
        foreach (var card in Data.Cards)
            _engine.ApplyCard(state, card, _engine.DefaultTargets(state, card));
    }

    // ------------------------------------------------------------------ score and run end

    [Fact]
    public void Champion_ScoresTheTrophyBonus_AndMakesALeaderboardEntry()
    {
        var state = PlayGame(ReachStage("gc-final"), win: true);
        Assert.Equal(RunStatus.Champion, state.Status);

        var scoring = new Meta.Scoring(Data);
        Assert.Equal(scoring.RunScore(state.SeriesLog, false) + Data.Scoring.TrophyBonus, _engine.Score(state));
        Assert.InRange(_engine.ScoreOf(state.LastSeries!).Multiplier, 1.0, 2.0);

        state = RunEngine.WithRunSeconds(state, 187.5);
        var entry = _engine.ToLeaderboardEntry(state, new DateTime(2027, 1, 2, 0, 0, 0, DateTimeKind.Utc));
        Assert.True(entry.Champion);
        Assert.Equal("gc-final", entry.FurthestStageId);
        Assert.Equal(187.5, entry.RunSeconds);
        Assert.Equal("TEST", entry.Name);
    }

    [Fact]
    public void BotRuns_AlwaysEnd_AndScoreIsNeverNegative()
    {
        var bot = new RunBot(_engine);
        foreach (var policy in new[] { BotPolicy.Decent, BotPolicy.Timeout, BotPolicy.Good })
            for (ulong seed = 100; seed < 160; seed++)
            {
                var (final, stats) = bot.Play(seed, policy);
                Assert.True(final.IsOver);
                Assert.NotEqual(RunStatus.InProgress, final.Status);
                Assert.True(_engine.Score(final) >= 0);
                Assert.Equal(final.SeriesLog.Count, final.History.Count);
                Assert.True(stats.Matches >= final.SeriesLog.Count);
            }
    }

    // ------------------------------------------------------------------ keep comp (Phase 3 time lever)

    [Fact]
    public void KeepComp_RepicksLastMatchesHeroes_WhereStillLegal()
    {
        int kept = 0, total = 0;
        for (ulong seed = 0; seed < 20; seed++)
        {
            var state = AtCardPick(seed);
            var previous = _engine.PreviousComp(state)!;
            state = _engine.ChooseCard(state, state.CardOffers[0].Id, _engine.DefaultTargets(state, state.CardOffers[0]));
            Assert.Equal(RunPhase.Draft, state.Phase);

            var next = _engine.KeepComp(state);
            Assert.Equal(RunPhase.Match, next.Phase);
            var redIds = next.PendingMatch!.RedComp.Picks.Values.Select(h => h.Id).ToHashSet();
            foreach (var role in Roles.All)
            {
                total++;
                var hero = next.PendingMatch.BlueComp[role];
                if (hero.Id == previous[role].Id) kept++;
                // A hero only changes when the opponent took the old one first.
                else Assert.Contains(previous[role].Id, redIds);
            }
            Assert.Equal(Json(next), Json(_engine.KeepComp(state)));
        }
        Assert.True(kept > total / 2, $"Only {kept}/{total} heroes were kept.");
    }

    [Fact]
    public void KeepComp_WithoutAPreviousMatch_StillCompletesTheDraft()
    {
        var state = _engine.AutoScout(_engine.Start(3, "TEST"));
        Assert.Null(_engine.PreviousComp(state));
        Assert.Equal(RunPhase.Match, _engine.KeepComp(state).Phase);
    }

    [Fact]
    public void Bots_DraftFullyOnce_ThenKeepTheirComp()
    {
        var bot = new RunBot(_engine);
        for (ulong seed = 0; seed < 20; seed++)
        {
            var (_, stats) = bot.Play(seed, BotPolicy.Decent);
            Assert.Equal(1, stats.FullDrafts);
            var (_, redraft) = bot.Play(seed, BotPolicy.Decent with { RedraftEveryMatch = true });
            Assert.Equal(redraft.Matches, redraft.FullDrafts);
        }
    }

    // ------------------------------------------------------------------ booth time budget (Phase 3)

    [Fact]
    public void Progression_EarlyStagesAreShortAndCalm_LaterOnesLongerAndMoreIntense()
    {
        // Fa Zhi's second playtest: 1-2 decisions in the first games, more calls and mini-games later, fast playback
        // early and slower finals; the music goes chill -> tense -> final.
        var matches = Data.Stages.Stages.Where(s => s.Kind == StageKind.Match).ToList();
        double Decisions(StageDefinition s) => s.Shotcalls + (s.SmiteDuel ? 1 : 0) + s.MinigameChance + s.ExtraMinigameChance * Math.Max(0, s.MaxMinigames - 1);
        for (int i = 1; i < matches.Count; i++)
        {
            Assert.True(matches[i].Shotcalls >= matches[i - 1].Shotcalls, matches[i].Id);
            Assert.True(matches[i].PlaybackSpeed <= matches[i - 1].PlaybackSpeed, matches[i].Id);
            Assert.True(Decisions(matches[i]) >= Decisions(matches[i - 1]), matches[i].Id);
        }
        var promotionIndex = matches.FindIndex(s => s.Id == "promotion");
        foreach (var early in matches.Take(promotionIndex))
        {
            Assert.Equal(1, early.Shotcalls);
            Assert.Equal(0, early.MinigameChance);
            Assert.True(early.PlaybackSpeed > 1);
        }
        // The Promotion Match: one call plus at most one mini-game.
        var promotion = matches[promotionIndex];
        Assert.True(promotion.Shotcalls + promotion.MaxMinigames <= 2);
        Assert.True(Decisions(matches[^1]) > Decisions(promotion) + 2);
        Assert.True(matches[^1].PlaybackSpeed < 1);
        // Enough call minutes for the busiest stage.
        Assert.True(Data.Sim.ShotcallMinutes.Count >= matches.Max(s => s.Shotcalls));
        Assert.All(Data.Stages.Stages, s => Assert.Contains(s.Music, new[] { "chill", "tense", "final" }));
        Assert.Equal("chill", matches[0].Music);
        Assert.Equal("final", matches[^1].Music);
        // Difficulty climbs.
        for (int i = 1; i < matches.Count; i++) Assert.True(matches[i].OpponentRating > matches[i - 1].OpponentRating, matches[i].Id);
    }

    [Fact]
    public void PlaybackSpeed_NeverChangesOutcomes()
    {
        // A copy of the data where every stage plays back at a different speed gives exactly the same runs; only the
        // booth-time estimate changes.
        var fast = Data;
        foreach (var stage in Data.Stages.Stages) fast = fast.WithStage(stage.Id, s => s with { PlaybackSpeed = s.PlaybackSpeed * 3 });
        var a = new RunBot(_engine);
        var b = new RunBot(new RunEngine(fast));
        for (ulong seed = 0; seed < 30; seed++)
        {
            var (finalA, statsA) = a.Play(seed, BotPolicy.Decent);
            var (finalB, statsB) = b.Play(seed, BotPolicy.Decent);
            Assert.Equal(Json(finalA), Json(finalB));
            Assert.Equal(statsA.GameMinutes, statsB.GameMinutes);
            Assert.Equal(statsA.PlaybackSeconds!.Value / 3, statsB.PlaybackSeconds!.Value, 6);
        }
    }

    [Fact]
    public void BoothTime_UsesEachStagesPlaybackSpeed()
    {
        var p = Data.Pacing;
        var first = Data.Stage("open-qualifier");
        var final = Data.Stages.Stages[^1];
        Assert.Equal(20 / (p.MinutesPerSecond * first.PlaybackSpeed), BoothTime.PlaybackSeconds(p, first, 20), 6);
        Assert.True(BoothTime.PlaybackSeconds(p, first, 20) < BoothTime.PlaybackSeconds(p, final, 20));
        // The estimate takes the per-stage playback when the bot recorded it, else the base speed.
        var plain = new BotRunStats(Matches: 1, GameMinutes: 20, Shotcalls: 1, CardPicks: 0, FullDrafts: 1);
        var staged = plain with { PlaybackSeconds = BoothTime.PlaybackSeconds(p, first, 20) };
        Assert.Equal(BoothTime.Estimate(plain, p) - 20 / p.MinutesPerSecond + staged.PlaybackSeconds!.Value, BoothTime.Estimate(staged, p), 6);
        // A bot run's playback matches its matches stage by stage.
        var (_, stats) = new RunBot(_engine).Play(5, BotPolicy.Decent);
        Assert.NotNull(stats.PlaybackSeconds);
        Assert.True(stats.PlaybackSeconds > 0);
    }

    [Fact]
    public void BoothTime_AddsUpTheScreens()
    {
        var p = Data.Pacing;
        // 3 matches, 1 full draft (later matches keep the comp, no prompt), 60 game minutes, 4 calls, 1 card pick, 1 lost-life result, 1 boss tweet prompt
        // (which replaces that match's intro banner, so only its extra time counts), 1 Grand Final entrance, 1 smite duel,
        // 2 OUTPLAYs and 1 SKILLSHOT (Phase 6b).
        var stats = new BotRunStats(Matches: 3, GameMinutes: 60, Shotcalls: 4, CardPicks: 1, FullDrafts: 1, TweetPrompts: 1, BossIntros: 1,
            SmiteDuels: 1, Outplays: 2, Skillshots: 1, MinigameSeconds: 7.5);
        double expected = p.ScoutingTimer + p.DraftTimer + 3 * (p.MatchIntroSeconds + p.MatchOutroSeconds)
                          + 60 / p.MinutesPerSecond + 4 * p.ShotcallTimer + (p.TweetTimer - p.MatchIntroSeconds)
                          + p.CardTimer + p.CardSceneSeconds + p.BossIntroSeconds + 1 * p.ResultSeconds + p.RunEndLock
                          + p.SmiteTimer + 7.5 + 3 * p.MinigameResultSeconds + 4 * p.MinigameIntroSeconds;
        Assert.Equal(expected, BoothTime.Estimate(stats, p, idle: true), 6);
        Assert.True(BoothTime.Estimate(stats, p) < expected);
    }

    [Fact]
    public void BoothTime_GoodRunsFitTheBudget()
    {
        // The booth requirement (decent player): average run <= 180 s. Grand Final and champion runs (about 15% of runs)
        // may reach 300 s: Phase 6b's progression curve (Fa Zhi's second playtest) makes the late stages deliberately
        // longer (3 calls, more mini-games, slower playback); fast, calm early stages pay for it (docs/ROADMAP.md).
        var bot = new RunBot(_engine);
        var runs = Enumerable.Range(0, 1000).Select(i => bot.Play(9000 + (ulong)i, BotPolicy.Decent)).ToList();
        double Secs(BotRunStats s) => BoothTime.Estimate(s, Data.Pacing);
        int last = Data.Stages.Stages.Count - 1;
        Assert.InRange(runs.Average(r => Secs(r.Stats)), 0, 180);
        var finals = runs.Where(r => r.Final.StageIndex == last).ToList();
        var champs = runs.Where(r => r.Final.Status == RunStatus.Champion).ToList();
        Assert.NotEmpty(champs);
        Assert.InRange(finals.Average(r => Secs(r.Stats)), 0, 300);
        Assert.InRange(champs.Average(r => Secs(r.Stats)), 0, 300);
        // Early exits stay quick: a run that's out at the first stage is under a minute.
        var outFirst = runs.Where(r => r.Final.StageIndex == 1).ToList();
        Assert.NotEmpty(outFirst);
        Assert.InRange(outFirst.Average(r => Secs(r.Stats)), 0, 60);
    }
}
