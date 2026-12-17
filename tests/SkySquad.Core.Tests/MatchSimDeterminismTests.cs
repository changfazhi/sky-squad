using System.Text.Json;
using SkySquad.Core.Data;
using SkySquad.Core.Sim;

namespace SkySquad.Core.Tests;

public class MatchSimDeterminismTests
{
    private static readonly GameData Data = GameData.LoadEmbedded();

    private static string LogJson(MatchResult r) => JsonSerializer.Serialize(r.Events, GameData.JsonOptions);

    private static MatchSetup Setup(ulong seed, string stage = "circuit") => QuickMatch.Create(Data, seed, Data.Stage(stage));

    [Theory]
    [InlineData(1UL)]
    [InlineData(42UL)]
    [InlineData(0xC9C9C9C9UL)]
    public void SameSeedAndInputs_ProduceIdenticalLog(ulong seed)
    {
        var a = MatchSim.Simulate(Setup(seed), Data);
        var b = MatchSim.Simulate(Setup(seed), Data);

        Assert.Equal(LogJson(a), LogJson(b));
        Assert.Equal(a.Winner, b.Winner);
    }

    [Fact]
    public void SameSeedAndSameChoices_ProduceIdenticalLog()
    {
        var setup = Setup(7, "promotion");
        var a = MatchSim.Simulate(setup, Data, _ => ShotcallOption.B);
        var b = MatchSim.Simulate(setup, Data, _ => ShotcallOption.B);
        Assert.Equal(LogJson(a), LogJson(b));
    }

    [Fact]
    public void SteppingWithAdvance_MatchesOneShotSimulate()
    {
        // The Godot UI steps the sim and pauses for real seconds at each shotcall; that must not change the outcome.
        var setup = Setup(99, "promotion");
        var expected = MatchSim.Simulate(setup, Data, p => p.GoodOption);

        var sim = new MatchSim(setup, Data);
        while (!sim.IsFinished)
        {
            sim.Advance();
            sim.Advance(); // extra calls while paused or finished must be harmless
            if (sim.PendingMinigame is not null) sim.PlayMinigame(false);
            if (sim.PendingShotcall is { } p) sim.Choose(p.GoodOption);
        }
        Assert.Equal(LogJson(expected), LogJson(sim.Result));
    }

    [Fact]
    public void DifferentSeeds_ProduceDifferentMatches()
    {
        var logs = Enumerable.Range(0, 20).Select(i => LogJson(MatchSim.Simulate(Setup((ulong)i), Data))).ToHashSet();
        Assert.True(logs.Count >= 19, $"Only {logs.Count} distinct logs from 20 seeds.");
    }

    [Fact]
    public void ShotcallChoice_ChangesTheMatch()
    {
        int differing = Enumerable.Range(0, 30).Count(i =>
        {
            var setup = Setup((ulong)i, "promotion");
            return LogJson(MatchSim.Simulate(setup, Data, _ => ShotcallOption.A))
                   != LogJson(MatchSim.Simulate(setup, Data, _ => ShotcallOption.B));
        });
        Assert.True(differing >= 25, $"Shotcalls only changed {differing}/30 matches.");
    }

    [Fact]
    public void EventLog_RoundTripsThroughJson()
    {
        // Replays and the LLM caster both consume the serialized log.
        var result = MatchSim.Simulate(Setup(5), Data);
        string json = LogJson(result);
        var back = JsonSerializer.Deserialize<List<MatchEvent>>(json, GameData.JsonOptions)!;
        Assert.Equal(result.Events, back);
    }
}
