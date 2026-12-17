using SkySquad.Core.Sim;

namespace SkySquad.Core.Run;

/// <summary>
/// "One good call from the Grand Final": the run-end near-miss line. It is only ever shown when it's <b>true</b>:
/// the losing match is replayed (the sim is deterministic) with the player's own calls, except that bad calls are
/// flipped to the good option. <see cref="CallsShort"/> 1 = flipping a single call wins the match; more = it takes
/// every bad call flipped. Read-only: it never changes the run.
/// </summary>
public sealed record NearMissLine(string Text, int CallsShort, string Prize);

public static class NearMiss
{
    public static NearMissLine? Of(RunEngine engine, RunState final)
    {
        if (final.Status != RunStatus.Eliminated || final.LastMatch is not { BlueWon: false } lost) return null;
        var calls = lost.Events.OfType<ShotcallMade>().Where(c => !c.Auto).ToList();
        var bad = calls.Where(c => !c.WasGoodCall).ToList();
        if (bad.Count == 0) return null;

        var original = calls.ToDictionary(c => c.Index, c => c.Choice);
        // Smite duels keep their original result; a flipped contest that never had a duel counts as a miss.
        var smites = lost.Events.OfType<SmiteDuel>().ToDictionary(s => s.Index, s => s.Hit);
        // OUTPLAY / SKILLSHOT keep their original results too: the line is only about calls.
        var games = lost.Events.OfType<MinigamePlayed>().ToDictionary(g => g.Index, g => g.Success);
        int? short1 = null;
        foreach (var flip in bad)
            if (Replay(engine, lost.Setup, original, smites, games, new HashSet<int> { flip.Index }))
            {
                short1 = 1;
                break;
            }
        int? shortN = short1 ?? (bad.Count > 1 && Replay(engine, lost.Setup, original, smites, games, bad.Select(b => b.Index).ToHashSet()) ? bad.Count : null);
        if (shortN is not { } n) return null;

        string prize = Prize(engine, final);
        string count = n == 1 ? "ONE good call" : $"{Words(n)} good calls";
        return new NearMissLine($"{count} from {prize}!", n, prize);
    }

    /// <summary>What winning that match would have meant: the next stage, the trophy, or just that game.</summary>
    private static string Prize(RunEngine engine, RunState final)
    {
        var stage = engine.StageOf(final);
        bool decides = stage.BestOf == 1 || stage.SeriesAsOneMatch;
        if (!decides) return $"beating {final.Series?.Opponent.Name ?? "them"}";
        int next = final.StageIndex + 1;
        return next >= engine.Stages.Count ? "the trophy" : $"the {engine.Stages[next].Name}";
    }

    /// <summary>Replays the match with the original choices, the <paramref name="flips"/> made good. True if Cloud9 wins.</summary>
    private static bool Replay(RunEngine engine, MatchSetup setup, IReadOnlyDictionary<int, ShotcallOption> original,
        IReadOnlyDictionary<int, bool> smites, IReadOnlyDictionary<int, bool> games, IReadOnlySet<int> flips)
    {
        var result = MatchSim.Simulate(setup, engine.Data, p =>
            flips.Contains(p.Index) ? p.GoodOption
            : original.TryGetValue(p.Index, out var choice) ? choice
            : p.TimeoutOption,
            p => smites.GetValueOrDefault(p.Index),
            g => games.GetValueOrDefault(g.Index));
        return result.BlueWon;
    }

    private static string Words(int n) => n switch { 2 => "TWO", 3 => "THREE", 4 => "FOUR", _ => n.ToString(System.Globalization.CultureInfo.InvariantCulture) };
}
