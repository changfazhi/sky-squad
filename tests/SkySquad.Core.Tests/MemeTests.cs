using SkySquad.Core.Data;
using SkySquad.Core.Meta;
using SkySquad.Core.Models;
using SkySquad.Core.Run;
using SkySquad.Core.Sim;

namespace SkySquad.Core.Tests;

/// <summary>Phase 4 meme rules: the trash-talk tweet, legendary cards, card tags and synergies, cosmetic unlocks.</summary>
public class MemeTests
{
    private static readonly GameData Data = GameData.LoadEmbedded();
    private readonly RunEngine _engine = new(Data);

    // ------------------------------------------------------------------ helpers

    private static int StageIndex(string id) => Data.Stages.Stages.ToList().FindIndex(s => s.Id == id);
    private static CardDefinition Card(string id) => Data.Card(id);

    private static MatchResult Fake(RunState state, Side winner)
    {
        var setup = state.PendingMatch!;
        var events = new List<MatchEvent> { new MatchStarted(setup.Blue.Name, setup.Red.Name), new MatchEnded(winner, 10, 5, false) { Minute = 28 } };
        return new MatchResult(setup, events, winner, new Dictionary<string, double>());
    }

    /// <summary>Drafts automatically if needed and hands in a fake result for one game.</summary>
    private RunState PlayGame(RunState state, bool win)
    {
        if (state.Phase == RunPhase.Draft) state = _engine.AutoDraft(state, 0.6);
        Assert.Equal(RunPhase.Match, state.Phase);
        return _engine.CompleteMatch(state, Fake(state, win ? Side.Blue : Side.Red));
    }

    private RunState ReachStage(string stageId, ulong seed = 7)
    {
        var state = _engine.AutoScout(_engine.Start(seed, "TEST"));
        while (state.StageIndex < StageIndex(stageId))
        {
            state = PlayGame(state, win: true);
            if (state.Phase == RunPhase.CardPick) state = _engine.TimeoutCard(state);
        }
        return state;
    }

    private RunState AtCardPick(ulong seed = 7) => PlayGame(ReachStage("open-qualifier", seed), win: true);

    // ------------------------------------------------------------------ the tweet

    [Fact]
    public void Tweet_OnlyBeforeBossMatches_AndOnlyOnce()
    {
        var circuit = ReachStage("circuit");
        Assert.False(_engine.CanTweet(circuit));
        Assert.Throws<InvalidOperationException>(() => _engine.PostTweet(circuit));

        var promo = ReachStage("promotion");
        Assert.True(_engine.CanTweet(promo));
        var tweeted = _engine.PostTweet(promo);
        Assert.True(tweeted.Series!.Tweeted);
        Assert.False(_engine.CanTweet(tweeted));
        // Still allowed once the draft is done and the match is about to start (the UI asks during the intro).
        Assert.True(_engine.CanTweet(_engine.AutoDraft(promo, 0.6)));
        Assert.All(Data.Stages.Stages.Where(s => s.IsBoss), s => Assert.Equal(2, s.Shotcalls));
    }

    [Fact]
    public void Tweet_WonSeries_ScoresTimesTweetMultiplier_WithAChip()
    {
        var promo = ReachStage("promotion");
        var plain = PlayGame(promo, win: true);
        var tweeted = PlayGame(_engine.PostTweet(promo), win: true);
        int plainScore = _engine.ScoreOf(plain.LastSeries!).Total;
        int tweetScore = _engine.ScoreOf(tweeted.LastSeries!).Total;
        Assert.Equal((int)(plainScore * Data.Scoring.TweetMultiplier), tweetScore);
        Assert.True(tweeted.History[^1].Tweeted);
        Assert.Empty(tweeted.BackfiredTweets);
        Assert.Contains(_engine.ChipsOf(tweeted.LastSeries!), c => c.Value == "x1.25");
        Assert.DoesNotContain(_engine.ChipsOf(plain.LastSeries!), c => c.Value == "x1.25");
    }

    [Fact]
    public void Tweet_LostSeries_TiltsYourMid_AndIsRememberedForTheRecap()
    {
        var promo = ReachStage("promotion");
        var plainLoss = PlayGame(promo, win: false);
        var tweetLoss = PlayGame(_engine.PostTweet(promo), win: false);
        var mid = promo.Squad[Role.Mid].Id;

        Assert.Equal(0, plainLoss.Tilt.GetValueOrDefault(mid));
        Assert.Equal(Data.Run.TweetLossTilt, tweetLoss.Tilt[mid], 6);
        Assert.Equal(promo.Lives - 1, tweetLoss.Lives); // a lost life replays the stage...
        Assert.True(_engine.CanTweet(tweetLoss));       // ...and the new opponent can be trash-talked again
        var backfired = Assert.Single(tweetLoss.BackfiredTweets);
        Assert.Equal(promo.Series!.Opponent.Name, backfired.OpponentName);
        // Losing a tweeted series costs no score beyond the lost series itself.
        Assert.Equal(_engine.Score(plainLoss), _engine.Score(tweetLoss));
    }

    [Fact]
    public void Tweet_BotsPostItOnlyWhenTheyLookStrongEnough()
    {
        var advisor = new RunAdvisor(_engine);
        var promo = ReachStage("promotion");
        Assert.Equal(advisor.TeamPower(promo) >= promo.Series!.Opponent.AverageOverall, advisor.ShouldTweet(promo));
        Assert.False(advisor.ShouldTweet(ReachStage("circuit")));
    }

    // ------------------------------------------------------------------ legendary cards

    [Fact]
    public void CosplayStream_BoostsMentality_AndUnlocksPizzaDelivery()
    {
        var state = AtCardPick();
        var card = Card("cosplay-stream");
        Assert.Equal(CardRarity.Legendary, card.Rarity);
        var after = _engine.ApplyCard(state, card, CardTargets.None);
        foreach (var p in state.Squad.Players)
            Assert.Equal(Math.Min(100, p.Stats.Mentality + card.Effect.Amount), after.Squad.Players.First(x => x.Id == p.Id).Stats.Mentality);
        Assert.Equal(["pizza-delivery"], after.Unlocks);
        Assert.Equal(["pizza-delivery"], _engine.ApplyCard(after, card, CardTargets.None).Unlocks); // no duplicates
        Assert.Equal("Pizza Delivery", Data.Cosmetic("pizza-delivery")!.Name);
    }

    [Fact]
    public void Unlocks_PersistInTheOrgProfile_AcrossRunsAndSaves()
    {
        string path = Path.Combine(Path.GetTempPath(), $"skysquad-profiles-{Guid.NewGuid():N}.json");
        try
        {
            var profiles = OrgProfiles.Load(Data, path);
            profiles.RecordRun("SNEAKYFAN", 500, ["pizza-delivery"]);
            profiles.RecordRun("SNEAKYFAN", 100);
            var reloaded = OrgProfiles.Load(Data, path);
            Assert.Equal(["pizza-delivery"], reloaded.Get("sneakyfan").Cosmetics);
            Assert.Empty(reloaded.Get("SOMEONE ELSE").Cosmetics);
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void ShotcallerCalledIt_MakesTheNextMatchsCallsGood_ThenWearsOff()
    {
        var state = AtCardPick();
        var card = Card("shotcaller-called-it");
        state = _engine.ChooseCard(state with { CardOffers = [card] }, card.Id);
        Assert.Equal(1, state.PendingAutoCalls);

        var match = _engine.AutoDraft(state, 0.6);
        Assert.True(match.PendingMatch!.AutoGoodCalls);
        Assert.Equal(0, match.PendingAutoCalls);

        // Every call resolves good with no pause (the sim never stops for a prompt), whatever the chooser would say.
        var setup = match.PendingMatch with { Shotcalls = 2 };
        var sim = new MatchSim(setup, Data);
        while (!sim.IsFinished)
        {
            sim.Advance();
            Assert.Null(sim.PendingShotcall);
            if (sim.PendingMinigame is not null) sim.PlayMinigame(true);
        }
        var calls = sim.Events.OfType<ShotcallMade>().ToList();
        Assert.NotEmpty(calls);
        Assert.All(calls, c => Assert.True(c.Auto && c.WasGoodCall && !c.TimedOut));
        Assert.Equal(0, RunBot.PromptedCalls(sim.Result));

        // The match after that is back to normal.
        var next = PlayGame(match, win: true);
        next = _engine.TimeoutCard(next);
        Assert.False(_engine.AutoDraft(next, 0.6).PendingMatch!.AutoGoodCalls);
    }

    [Fact]
    public void LastSeedMiracle_IsOnlyOfferedAtOneLife()
    {
        var card = Card("last-seed-miracle");
        Assert.Equal(1, card.MaxLives);
        bool seenAtOneLife = false;
        for (ulong seed = 0; seed < 600; seed++)
        {
            var state = new RunState { Seed = seed, StageIndex = 3, CardTier = 1 };
            Assert.DoesNotContain(_engine.OfferCards(state with { Lives = 2 }), c => c.Id == card.Id);
            seenAtOneLife |= _engine.OfferCards(state with { Lives = 1 }).Any(c => c.Id == card.Id);
        }
        Assert.True(seenAtOneLife, "Last Seed Miracle was never offered at 1 life.");
    }

    [Fact]
    public void LastSeedMiracle_BoostsEveryStat_AndClearsTilt()
    {
        var state = AtCardPick();
        state = state with { Tilt = state.Squad.Players.ToDictionary(p => p.Id, _ => 0.5) };
        var card = Card("last-seed-miracle");
        var after = _engine.ApplyCard(state, card, CardTargets.None);
        Assert.Empty(after.Tilt);
        foreach (var p in state.Squad.Players)
        {
            var s = after.Squad.Players.First(x => x.Id == p.Id).Stats;
            Assert.Equal(Math.Min(100, p.Stats.Mechanics + card.Effect.Amount), s.Mechanics);
            Assert.Equal(Math.Min(100, p.Stats.Macro + card.Effect.Amount), s.Macro);
            Assert.Equal(Math.Min(100, p.Stats.Teamwork + card.Effect.Amount), s.Teamwork);
            Assert.Equal(Math.Min(100, p.Stats.Mentality + card.Effect.Amount), s.Mentality);
        }
    }

    // ------------------------------------------------------------------ tags and synergies

    [Fact]
    public void EveryCard_HasATag_AndEverySynergyIsReachable()
    {
        Assert.All(Data.Cards, c => Assert.NotEmpty(c.Tags));
        foreach (var syn in Data.TagSynergies)
            Assert.True(Data.Cards.Count(c => c.Tags.Contains(syn.Tag)) >= syn.Count, syn.Name);
        Assert.All(Data.Cards.Where(c => c.Rarity == CardRarity.Legendary), c => Assert.Contains("Meme", c.Tags));
    }

    [Fact]
    public void TwoCardsWithATag_FireItsSynergyOnce()
    {
        var state = AtCardPick();
        var zen = Data.TagSynergies.First(s => s.Tag == "Mind");
        var psych = Card("sports-psych");
        Assert.Contains("Mind", psych.Tags);

        var one = _engine.TakeCard(state, psych, CardTargets.None);
        Assert.Empty(one.ActiveSynergies);
        Assert.Empty(one.NewSynergies);
        Assert.Equal([zen], _engine.SynergiesFor(one, psych));

        var two = _engine.TakeCard(one, psych, CardTargets.None);
        Assert.Equal(["Mind"], two.ActiveSynergies);
        Assert.Equal(["Mind"], two.NewSynergies);
        // The bonus landed: Zen Mode adds Mentality on top of the second card's own.
        var p = state.Squad.Players[0];
        int expected = Math.Min(100, p.Stats.Mentality + 2 * psych.Effect.Amount + zen.Bonus.Amount);
        Assert.Equal(expected, two.Squad.Players[0].Stats.Mentality);

        var three = _engine.TakeCard(two, psych, CardTargets.None);
        Assert.Equal(["Mind"], three.ActiveSynergies);
        Assert.Empty(three.NewSynergies);
        Assert.Empty(_engine.SynergiesFor(three, psych));
    }

    [Fact]
    public void ACardWithTwoTags_CanFireTwoSynergies_AndChooseCardKeepsThem()
    {
        var state = AtCardPick();
        // Holding one Meme and one Mind card already: Cosplay Stream (Meme + Mind) completes both.
        state = _engine.TakeCard(state, Card("shotcaller-called-it"), CardTargets.None);
        state = _engine.TakeCard(state, Card("sports-psych"), CardTargets.None);
        var cosplay = Card("cosplay-stream");
        Assert.Equal(["Mind", "Meme"], _engine.SynergiesFor(state, cosplay).Select(s => s.Tag));

        var after = _engine.ChooseCard(state with { CardOffers = [cosplay] }, cosplay.Id);
        Assert.Equal(["Mind", "Meme"], after.NewSynergies);
        Assert.Contains("Meme", after.ActiveSynergies);
        Assert.Equal(RunPhase.Draft, after.Phase);
    }

    [Fact]
    public void BestCard_CountsTheSynergyBonus()
    {
        var state = AtCardPick();
        state = _engine.TakeCard(state, Card("bootcamp"), new CardTargets(PlayerId: state.Squad.Players[0].Id));
        var advisor = new RunAdvisor(_engine);
        var pro = Card("pro-bootcamp");
        var targets = _engine.DefaultTargets(state, pro);
        Assert.True(advisor.TeamPower(_engine.TakeCard(state, pro, targets)) > advisor.TeamPower(_engine.ApplyCard(state, pro, targets)));
    }
}
