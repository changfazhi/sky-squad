using SkySquad.Core.Data;
using SkySquad.Core.Models;
using SkySquad.Core.Run;
using SkySquad.Core.Sim;

namespace SkySquad.Core.Tests;

/// <summary>Phase 6b "do choices matter" fixes: timeouts cost something, VOD Review preps the team, Team Dinner calms tilt.</summary>
public class ChoicesMatterTests
{
    private static readonly GameData Data = GameData.LoadEmbedded();
    private readonly RunEngine _engine = new(Data);

    [Fact]
    public void Timeout_IsACoinFlip_EvenWithAShotcaller()
    {
        int prompts = 0, timeoutIsGood = 0;
        for (ulong seed = 1; seed <= 300; seed++)
        {
            var setup = QuickMatch.Create(Data, seed, Data.Stage("promotion"));
            if (!setup.Blue.Players.Any(p => p.Has(Trait.Shotcaller))) continue;
            MatchSim.Simulate(setup, Data, p =>
            {
                prompts++;
                if (p.TimeoutOption == p.GoodOption) timeoutIsGood++;
                return p.GoodOption;
            });
        }
        Assert.True(prompts >= 30, $"only {prompts} prompts with a Shotcaller");
        Assert.InRange(timeoutIsGood / (double)prompts, 0.3, 0.7);
    }

    [Fact]
    public void Answering_BeatsLettingTheTimerRunOut()
    {
        int good = 0, idle = 0;
        for (ulong seed = 1; seed <= 600; seed++)
        {
            var setup = QuickMatch.Create(Data, seed, Data.Stage("promotion"));
            if (MatchSim.Simulate(setup, Data, p => p.GoodOption).BlueWon) good++;
            if (MatchSim.Simulate(setup, Data).BlueWon) idle++;
        }
        Assert.True(good - idle >= 30, $"good {good} vs idle {idle} of 600");
    }

    private RunState FirstCardPick(ulong from = 1)
    {
        for (ulong s = from; ; s++)
        {
            var st = _engine.AutoScout(_engine.Start(s, "COACH"));
            while (st.Phase is RunPhase.Draft or RunPhase.Match)
                st = st.Phase == RunPhase.Draft ? _engine.AutoDraft(st, 0.6) : _engine.CompleteMatch(st, _engine.SimulateMatch(st, p => p.GoodOption));
            if (st.Phase == RunPhase.CardPick) return st;
        }
    }

    [Fact]
    public void VodReview_PrepsOnlyTheNextMatch()
    {
        var card = Data.Card("vod-review");
        var st = _engine.ChooseCard(FirstCardPick() with { CardOffers = [card] }, card.Id);
        Assert.NotNull(st.Draft!.Revealed);
        st = _engine.AutoDraft(st, 0.6);
        Assert.Equal(Data.Run.VodReviewEdge, st.PendingMatch!.PrepEdge);
        Assert.Equal(0, st.PendingPrep);
        // ...and only that one: the match after starts unprepared (checked by the engine decrementing PendingPrep).
    }

    [Fact]
    public void VodReview_WinsMoreThanNoPrep()
    {
        int prepped = 0, plain = 0;
        for (ulong seed = 1; seed <= 400; seed++)
        {
            var setup = QuickMatch.Create(Data, seed, Data.Stage("nationals"));
            if (MatchSim.Simulate(setup with { PrepEdge = Data.Run.VodReviewEdge }, Data).BlueWon) prepped++;
            if (MatchSim.Simulate(setup, Data).BlueWon) plain++;
        }
        Assert.True(prepped > plain, $"prepped {prepped} vs plain {plain}");
    }

    [Fact]
    public void TeamDinner_HalvesTilt_SportsPsychClearsIt()
    {
        var st = FirstCardPick();
        var tilted = st with { Tilt = st.Squad.Players.ToDictionary(p => p.Id, _ => 0.6) };
        var dinner = _engine.ApplyCard(tilted, Data.Card("team-dinner"), CardTargets.None);
        Assert.All(dinner.Squad.Players, p => Assert.Equal(0.3, dinner.Tilt[p.Id], 6));
        var psych = _engine.ApplyCard(tilted, Data.Card("sports-psych"), CardTargets.None);
        Assert.Empty(psych.Tilt);
    }
}
