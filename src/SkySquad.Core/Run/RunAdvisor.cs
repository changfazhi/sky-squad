using SkySquad.Core.Models;

namespace SkySquad.Core.Run;

/// <summary>
/// Rough "how strong is this squad" estimate, used to pick card targets on timeout and by the balance runner's bots.
/// It mirrors the sim's player power formulas but never decides outcomes.
/// </summary>
public sealed class RunAdvisor(RunEngine engine)
{
    /// <summary>What a pending VOD Review is worth in team power, for comparing cards.</summary>
    private const double RevealValue = 1.0;
    /// <summary>What a pending "The Shotcaller Called It" is worth in team power.</summary>
    private const double AutoCallValue = 2.0;

    /// <summary>Average player power (half fight, half duel weighting) minus tilt, plus unlocked synergies.</summary>
    public double TeamPower(RunState state)
    {
        if (state.Squad.Players.Count == 0) return 0;
        double tiltPenalty = engine.Data.Sim.TiltMaxPenalty;
        double sum = 0;
        foreach (var p in state.Squad.Players)
        {
            var s = p.Stats;
            double fight = 0.35 * s.Mechanics + 0.25 * s.Macro + 0.40 * s.Teamwork;
            double duel = 0.55 * s.Mechanics + 0.25 * s.Macro + 0.20 * s.Mentality;
            sum += (fight + duel) / 2 - state.Tilt.GetValueOrDefault(p.Id) * tiltPenalty;
        }
        return sum / state.Squad.Players.Count
               + state.UnlockedSynergies.Sum(s => s.Bonus)
               + state.PendingReveals * RevealValue
               + state.PendingPrep * engine.Data.Run.VodReviewEdge * 0.5
               + state.PendingAutoCalls * AutoCallValue;
    }

    /// <summary>The offered card (with default targets, counting any tag synergy it fires) that adds the most team power. Ties go to the earlier offer.</summary>
    public (CardDefinition Card, CardTargets Targets) BestCard(RunState state)
    {
        CardDefinition? best = null;
        CardTargets bestTargets = CardTargets.None;
        double bestPower = double.MinValue;
        foreach (var card in state.CardOffers)
        {
            var targets = engine.DefaultTargets(state, card);
            double power = TeamPower(engine.TakeCard(state, card, targets));
            if (power > bestPower)
            {
                best = card;
                bestTargets = targets;
                bestPower = power;
            }
        }
        return (best ?? throw new InvalidOperationException("No cards on offer."), bestTargets);
    }

    /// <summary>
    /// The decent bot's tweet decision: post it when the squad looks at least as strong as the opponent
    /// (average player power vs the opponent's average overall). Never decides an outcome.
    /// </summary>
    public bool ShouldTweet(RunState state) =>
        engine.CanTweet(state) && TeamPower(state) >= state.Series!.Opponent.AverageOverall;
}
