using System.Diagnostics;
using SkySquad.Core.Data;
using SkySquad.Core.Run;
using Core = SkySquad.Core;

/// <summary>--runs mode: plays whole runs with bot policies and prints how far they get.</summary>
internal static class RunReport
{
    private sealed record Outcome(int FurthestStage, bool Champion, int Score, double Seconds, RunState Final, int Smites, int Minigames, int Matches);

    public static void Print(GameData data, int runs, ulong baseSeed)
    {
        var sw = Stopwatch.StartNew();
        var engine = new RunEngine(data);
        var bot = new RunBot(engine);
        BotPolicy[] policies = [BotPolicy.Decent, BotPolicy.Timeout, BotPolicy.Good];
        var stages = data.Stages.Stages;

        var results = policies.Select(policy => Enumerable.Range(0, runs).Select(i =>
        {
            var (final, stats) = bot.Play(baseSeed + (ulong)i, policy);
            // Same pacing values the Godot UI uses (data/pacing.json).
            double seconds = BoothTime.Estimate(stats, data.Pacing, idle: policy.IsIdle);
            return new Outcome(final.StageIndex, final.Status == RunStatus.Champion, engine.Score(final), seconds, final, stats.SmiteDuels, stats.Outplays + stats.Skillshots, stats.Matches);
        }).ToList()).ToList();

        Console.WriteLine($"{runs} runs per policy, base seed {baseSeed}. decent = 75% good calls, draft skill 0.6, best card; timeout = idle player; good = always the good call.");
        Console.WriteLine();
        Console.WriteLine($"{"Reached stage",-38}" + string.Concat(policies.Select(p => $"{p.Name,10}")));
        for (int s = 1; s < stages.Count; s++)
        {
            int stage = s;
            Console.WriteLine($"{stages[s].Name,-38}" + string.Concat(results.Select(r => $"{r.Count(o => o.FurthestStage >= stage) / (double)runs,10:P1}")));
        }
        Row("Champion", r => $"{r.Count(o => o.Champion) / (double)runs:P1}");
        Console.WriteLine();
        Row("Score: average", r => $"{r.Average(o => o.Score):F0}");
        Row("Score: p90", r => $"{Percentile(r.Select(o => (double)o.Score), 0.9):F0}");
        Row("Est. run seconds: average", r => $"{r.Average(o => o.Seconds):F0}");
        Row("Est. run seconds: p90", r => $"{Percentile(r.Select(o => o.Seconds), 0.9):F0}");
        Row("Est. seconds: out at first stage", r => Avg(r.Where(o => o.FurthestStage == 1)));
        Row("Est. seconds: reached Grand Final", r => Avg(r.Where(o => o.FurthestStage == stages.Count - 1)));
        Row("Est. seconds: champion", r => Avg(r.Where(o => o.Champion)));
        Console.WriteLine("Est. seconds by the stage the run ended at (progression curve: early exits quick, deep runs longer):");
        for (int s = 1; s < stages.Count; s++)
        {
            int stage = s;
            Row($"  out at {stages[s].Name}", r => Avg(r.Where(o => o.FurthestStage == stage && !o.Champion)));
        }
        Console.WriteLine();
        Console.WriteLine("Meme features (% of runs; shows how often a playtest meets each one):");
        Row("Tweet posted", r => Pct(r, o => o.Final.History.Any(h => h.Tweeted)));
        Row("Tweet backfired (meme panel)", r => Pct(r, o => o.Final.BackfiredTweets.Any()));
        Row("Tweet cashed in (x1.25)", r => Pct(r, o => o.Final.History.Any(h => h.Tweeted && h.Won)));
        foreach (var legendary in data.Cards.Where(c => c.Rarity == Core.Models.CardRarity.Legendary))
            Row($"Took {legendary.Name}", r => Pct(r, o => o.Final.CardsTaken.Contains(legendary.Id)));
        Row("Any tag synergy fired", r => Pct(r, o => o.Final.ActiveSynergies.Count > 0));
        foreach (var syn in data.TagSynergies)
            Row($"  {syn.Name}", r => Pct(r, o => o.Final.ActiveSynergies.Contains(syn.Tag)));
        Console.WriteLine();
        Row("Smite duel played (Phase 6b)", r => Pct(r, o => o.Smites > 0));
        Row("Mini-games played (OUTPLAY/SKILLSHOT)", r => Pct(r, o => o.Minigames > 0));
        Row("  per match (average)", r => string.Create(System.Globalization.CultureInfo.InvariantCulture,
            $"{r.Sum(o => o.Minigames) / (double)Math.Max(1, r.Sum(o => o.Matches)):0.00}"));
        Console.WriteLine();
        Console.WriteLine("Hook (Phase 6): the run-end near-miss line, shown only when a replay with the bad calls flipped wins:");
        Row("Near-miss: ONE good call from...", r => Pct(r, o => NearMiss.Of(engine, o.Final) is { CallsShort: 1 }));
        Row("Near-miss: 2+ good calls from...", r => Pct(r, o => NearMiss.Of(engine, o.Final) is { CallsShort: > 1 }));
        Console.WriteLine();
        Console.WriteLine($"Time model (data/pacing.json): {BoothTime.Describe(data.Pacing)}");
        Console.WriteLine($"Done in {sw.Elapsed.TotalSeconds:F1}s.");

        void Row(string label, Func<List<Outcome>, string> cell) =>
            Console.WriteLine($"{label,-38}" + string.Concat(results.Select(r => $"{cell(r),10}")));
    }

    private static string Pct(List<Outcome> outcomes, Func<Outcome, bool> pred) => $"{outcomes.Count(pred) / (double)outcomes.Count:P1}";

    private static string Avg(IEnumerable<Outcome> outcomes)
    {
        var list = outcomes.ToList();
        return list.Count == 0 ? "-" : $"{list.Average(o => o.Seconds):F0}";
    }

    private static double Percentile(IEnumerable<double> values, double p)
    {
        var sorted = values.OrderBy(v => v).ToList();
        return sorted.Count == 0 ? 0 : sorted[Math.Min(sorted.Count - 1, (int)(p * sorted.Count))];
    }
}
