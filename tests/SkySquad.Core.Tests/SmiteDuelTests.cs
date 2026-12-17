using SkySquad.Core.Data;
using SkySquad.Core.Models;
using SkySquad.Core.Run;
using SkySquad.Core.Sim;

namespace SkySquad.Core.Tests;

/// <summary>Phase 6b SMITE DUEL: when it's offered, what a hit and a miss do, and that it stays deterministic.</summary>
public class SmiteDuelTests
{
    private static readonly GameData Data = GameData.LoadEmbedded();

    private static MatchSetup Setup(ulong seed, string stage = "nationals") => QuickMatch.Create(Data, seed, Data.Stage(stage)) with { Shotcalls = 2 };

    /// <summary>Setups whose match offers at least one smite duel when every call contests.</summary>
    private static IEnumerable<MatchSetup> DuelSetups(string stage = "nationals")
    {
        for (ulong seed = 1; seed < 400; seed++)
        {
            var setup = Setup(seed, stage);
            bool duel = false;
            MatchSim.Simulate(setup, Data, p => { duel |= p.SmiteDuel; return ShotcallOption.A; });
            if (duel) yield return setup;
        }
    }

    [Fact]
    public void Stages_FromNationalFinalsOn_HaveSmiteDuels()
    {
        var stages = Data.Stages.Stages;
        int nationals = stages.ToList().FindIndex(s => s.Id == "nationals");
        for (int i = 1; i < stages.Count; i++) Assert.Equal(i >= nationals, stages[i].SmiteDuel);
    }

    [Fact]
    public void OnlyALeviathanContest_IsADuel()
    {
        foreach (var setup in DuelSetups().Take(30))
            MatchSim.Simulate(setup, Data, p =>
            {
                Assert.Equal(p.Kind == ShotcallKind.ContestOrTrade && p.Objective == ObjectiveKind.Leviathan, p.SmiteDuel);
                return ShotcallOption.A;
            });
        // Before National Finals there are no duels.
        Assert.Empty(DuelSetups("promotion"));
    }

    [Fact]
    public void AHit_StealsTheLeviathan_AMiss_IsANormalContest()
    {
        int checkedDuels = 0;
        foreach (var setup in DuelSetups().Take(40))
        {
            var hit = MatchSim.Simulate(setup, Data, _ => ShotcallOption.A, _ => true);
            var miss = MatchSim.Simulate(setup, Data, _ => ShotcallOption.A, _ => false);
            var plain = MatchSim.Simulate(setup, Data, _ => ShotcallOption.A);

            int duel = hit.Events.ToList().FindIndex(e => e is SmiteDuel);
            var steal = Assert.IsType<SmiteDuel>(hit.Events[duel]);
            Assert.True(steal.Hit);
            var taken = Assert.IsType<ObjectiveTaken>(hit.Events[duel + 1]);
            Assert.Equal((Side.Blue, ObjectiveKind.Leviathan), (taken.Side, taken.Objective));

            // A miss plays out exactly like no mini-game at all (same events apart from the SmiteDuel marker).
            Assert.Equal(plain.Events.Where(e => e is not SmiteDuel).Select(e => e.ToString()),
                miss.Events.Where(e => e is not SmiteDuel).Select(e => e.ToString()));
            checkedDuels++;
        }
        Assert.True(checkedDuels >= 10);
    }

    [Fact]
    public void Hits_WinMoreOften_ThanMisses()
    {
        var setups = DuelSetups().Take(150).ToList();
        int hits = setups.Count(s => MatchSim.Simulate(s, Data, _ => ShotcallOption.A, _ => true).BlueWon);
        int misses = setups.Count(s => MatchSim.Simulate(s, Data, _ => ShotcallOption.A, _ => false).BlueWon);
        Assert.True(hits > misses, $"hits {hits} vs misses {misses} of {setups.Count}");
    }

    [Fact]
    public void SameInputs_SameMatch()
    {
        foreach (var setup in DuelSetups().Take(10))
        {
            var a = MatchSim.Simulate(setup, Data, p => p.GoodOption, p => p.Index % 2 == 0);
            var b = MatchSim.Simulate(setup, Data, p => p.GoodOption, p => p.Index % 2 == 0);
            Assert.Equal(a.Events.Select(e => e.ToString()), b.Events.Select(e => e.ToString()));
        }
    }

    [Fact]
    public void AutoCalls_LandTheSmite_WithoutAPrompt()
    {
        var setup = DuelSetups().First() with { AutoGoodCalls = true };
        var r = MatchSim.Simulate(setup, Data, _ => throw new InvalidOperationException("no prompt expected"));
        Assert.All(r.Events.OfType<SmiteDuel>(), d => Assert.True(d.Auto && d.Hit));
    }
}
