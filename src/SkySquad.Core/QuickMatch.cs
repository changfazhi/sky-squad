using SkySquad.Core.Data;
using SkySquad.Core.Draft;
using SkySquad.Core.Generation;
using SkySquad.Core.Models;
using SkySquad.Core.Random;
using SkySquad.Core.Sim;

namespace SkySquad.Core;

/// <summary>
/// Builds a complete match setup from one seed: scouted squad, stage opponent, AI draft for both sides.
/// Used by the balance runner's per-match mode, the tests, and the Godot test slice. Real runs go through <see cref="Run.RunEngine"/>.
/// </summary>
public static class QuickMatch
{
    public static MatchSetup Create(GameData data, ulong seed, StageDefinition stage, double squadDraftSkill = 0.5)
    {
        var rng = new SeededRng(seed);
        var factory = new PlayerFactory(data);
        var squad = PlayerFactory.AutoScout(factory.ScoutingPool(rng.Fork(1)));
        var opponent = factory.OpponentFor(rng.Fork(2), stage);
        var (blueComp, redComp) = new DraftAi(data).DraftBoth(rng.Fork(3), squadDraftSkill, OpponentDraftSkill(stage));

        return new MatchSetup
        {
            Seed = rng.NextULong(),
            Blue = squad,
            Red = opponent,
            BlueComp = blueComp,
            RedComp = redComp,
            Shotcalls = stage.Shotcalls,
            SmiteDuels = stage.SmiteDuel,
            BestOf = stage.BestOf,
        };
    }

    /// <summary>Opponents draft better the further you get.</summary>
    public static double OpponentDraftSkill(StageDefinition stage) => Math.Clamp((stage.OpponentRating - 45) / 35.0, 0.1, 0.9);
}
