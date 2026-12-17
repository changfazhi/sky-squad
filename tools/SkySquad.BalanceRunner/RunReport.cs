using System.Diagnostics;
using SkySquad.Core.Data;
using SkySquad.Core.Run;

/// <summary>--runs mode: plays whole runs with bot policies and prints how far they get.</summary>
internal static class RunReport
{
    // Booth time assumptions (seconds) until Phase 3 measures the real thing.
    private const double ScoutingSeconds = 20;
    private const double DraftSeconds = 15;
    private const double GameMinutesPerSecond = 1.6;
    private const double ShotcallSeconds = 5;
    private const double ResultSeconds = 8;
    private const double CardPickSeconds = 6;
    private const double RunEndSeconds = 8;

    private sealed record Outcome(int FurthestStage, bool Champion, int Score, double Seconds);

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
            double seconds = ScoutingSeconds
                             + stats.Matches * (DraftSeconds + ResultSeconds)
                             + stats.GameMinutes / GameMinutesPerSecond
                             + stats.Shotcalls * ShotcallSeconds
                             + stats.CardPicks * CardPickSeconds
                             + RunEndSeconds;
            return new Outcome(final.StageIndex, final.Status == RunStatus.Champion, engine.Score(final), seconds);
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
        Console.WriteLine();
        Console.WriteLine($"Time model: scouting {ScoutingSeconds}s; per match draft {DraftSeconds}s + game minutes/{GameMinutesPerSecond} + {ShotcallSeconds}s per call + {ResultSeconds}s result; {CardPickSeconds}s per card pick; {RunEndSeconds}s run end.");
        Console.WriteLine($"Done in {sw.Elapsed.TotalSeconds:F1}s.");

        void Row(string label, Func<List<Outcome>, string> cell) =>
            Console.WriteLine($"{label,-38}" + string.Concat(results.Select(r => $"{cell(r),10}")));
    }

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
