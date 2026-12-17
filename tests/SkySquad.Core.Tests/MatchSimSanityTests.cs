using SkySquad.Core.Data;
using SkySquad.Core.Draft;
using SkySquad.Core.Generation;
using SkySquad.Core.Models;
using SkySquad.Core.Random;
using SkySquad.Core.Sim;

namespace SkySquad.Core.Tests;

/// <summary>Structural rules every match log must follow, plus coarse balance sanity checks.</summary>
public class MatchSimSanityTests
{
    private static readonly GameData Data = GameData.LoadEmbedded();

    public static IEnumerable<object[]> Seeds() => Enumerable.Range(0, 50).Select(i => new object[] { (ulong)i * 7919 });

    [Theory]
    [MemberData(nameof(Seeds))]
    public void Log_IsWellFormed(ulong seed)
    {
        var r = MatchSim.Simulate(QuickMatch.Create(Data, seed, Data.Stage("promotion")), Data);

        Assert.IsType<MatchStarted>(r.Events[0]);
        var end = Assert.IsType<MatchEnded>(r.Events[^1]);
        Assert.Single(r.Events.OfType<MatchEnded>());
        Assert.Equal(r.Winner, end.Winner);
        Assert.True(r.Events.Zip(r.Events.Skip(1)).All(p => p.First.Minute <= p.Second.Minute), "Minutes go backwards.");
        Assert.InRange(r.DurationMinutes, 1, Data.Sim.MaxMinutes + 1);
        Assert.True(r.Events.OfType<TowerDestroyed>().Count(t => t.Side == Side.Blue) <= 9);
        Assert.Equal(r.Events.OfType<ShotcallOffered>().Count(), r.Events.OfType<ShotcallMade>().Count());
        Assert.All(r.EndTilt.Values, t => Assert.InRange(t, 0, 1));
    }

    [Fact]
    public void TiltAt_TracksEachEvent_AndEndsAtEndTilt()
    {
        var setup = QuickMatch.Create(Data, 11, Data.Stage("promotion"));
        var sim = new MatchSim(setup, Data);
        while (!sim.IsFinished)
        {
            sim.Advance();
            if (sim.PendingMinigame is not null) sim.PlayMinigame(false);
            if (sim.PendingShotcall is { } p) sim.Choose(p.TimeoutOption, timedOut: true);
        }
        var r = sim.Result;
        int last = r.Events.Count - 1;
        foreach (var player in setup.Blue.Players.Concat(setup.Red.Players))
        {
            Assert.Equal(r.EndTilt[player.Id], sim.TiltAt(last, player.Id), 6);
            for (int i = 1; i <= last; i++) Assert.True(sim.TiltAt(i, player.Id) >= 0 && sim.TiltAt(i, player.Id) <= 1);
        }
        Assert.Equal(0, sim.TiltAt(-1, setup.Blue.Players[0].Id));
        Assert.Equal(0, sim.TiltAt(last + 1, setup.Blue.Players[0].Id));
    }

    [Fact]
    public void Shotcalls_AreOfferedAsConfigured()
    {
        var setup = QuickMatch.Create(Data, 3, Data.Stage("promotion")) with { Shotcalls = 2 };
        var prompts = new List<ShotcallPrompt>();
        var r = MatchSim.Simulate(setup, Data, p => { prompts.Add(p); return ShotcallOption.A; });

        // Both calls happen unless the match ended before the second call minute.
        int expected = r.DurationMinutes >= Data.Sim.ShotcallMinutes[1] ? 2 : 1;
        Assert.Equal(expected, prompts.Count);
        Assert.Equal(new[] { 0, 1 }.Take(expected), prompts.Select(p => p.Index));
    }

    [Fact]
    public void StrongerTeam_WinsMostOfTheTime()
    {
        int wins = 0;
        const int n = 400;
        for (int i = 0; i < n; i++)
        {
            var setup = EvenSetup((ulong)i, blueRating: 64, redRating: 56);
            if (MatchSim.Simulate(setup, Data).BlueWon) wins++;
        }
        // Clearly favoured, but upsets must still happen or the booth gets boring.
        Assert.InRange(wins / (double)n, 0.65, 0.95);
    }

    [Fact]
    public void EqualTeams_AreRoughlyCoinFlips()
    {
        int wins = 0;
        const int n = 600;
        for (int i = 0; i < n; i++)
            if (MatchSim.Simulate(EvenSetup((ulong)i, 60, 60), Data).BlueWon) wins++;
        Assert.InRange(wins / (double)n, 0.40, 0.60);
    }

    [Fact]
    public void GoodShotcalls_BeatBadShotcalls()
    {
        int good = 0, bad = 0;
        for (int i = 0; i < 400; i++)
        {
            var setup = EvenSetup((ulong)i, 60, 60) with { Shotcalls = 2 };
            if (MatchSim.Simulate(setup, Data, p => p.GoodOption).BlueWon) good++;
            if (MatchSim.Simulate(setup, Data, p => p.GoodOption == ShotcallOption.A ? ShotcallOption.B : ShotcallOption.A).BlueWon) bad++;
        }
        Assert.True(good > bad, $"Good calls won {good}, bad calls won {bad}.");
    }

    [Fact]
    public void CounterMatrix_IsAntisymmetric()
    {
        foreach (var a in Enum.GetValues<HeroClass>())
        foreach (var b in Enum.GetValues<HeroClass>())
            Assert.Equal(Data.Matchups.Counter(a, b), -Data.Matchups.Counter(b, a));
    }

    [Fact]
    public void Draft_GivesEachTeamFiveDistinctHeroes()
    {
        for (ulong seed = 0; seed < 100; seed++)
        {
            var (blue, red) = new DraftAi(Data).DraftBoth(new SeededRng(seed), 0.5, 0.5);
            var all = blue.Picks.Values.Concat(red.Picks.Values).Select(h => h.Id).ToList();
            Assert.Equal(10, all.Distinct().Count());
            Assert.Equal(5, blue.Picks.Count);
            Assert.Equal(5, red.Picks.Count);
        }
    }

    /// <summary>Two generated teams at fixed ratings with the same draft quality, so only ratings differ.</summary>
    private static MatchSetup EvenSetup(ulong seed, int blueRating, int redRating)
    {
        var rng = new SeededRng(seed);
        var factory = new PlayerFactory(Data);
        var blue = factory.Opponent(rng.Fork(1), blueRating, "Blue");
        var red = factory.Opponent(rng.Fork(2), redRating, "Red");
        var (bc, rc) = new DraftAi(Data).DraftBoth(rng.Fork(3), 0.5, 0.5);
        return new MatchSetup { Seed = rng.NextULong(), Blue = blue, Red = red, BlueComp = bc, RedComp = rc };
    }
}
