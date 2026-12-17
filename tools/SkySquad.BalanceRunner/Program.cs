using System.Diagnostics;
using SkySquad.Core;
using SkySquad.Core.Caster;
using SkySquad.Core.Data;
using SkySquad.Core.Models;
using SkySquad.Core.Run;
using SkySquad.Core.Sim;

// Headless balance runner.
//   dotnet run --project tools/SkySquad.BalanceRunner -- [--matches N] [--seed S] [--log STAGE]
//   dotnet run --project tools/SkySquad.BalanceRunner -- --runs N [--seed S]
// Default mode: per-stage match win rates for a freshly scouted squad (no cards), under three shotcall policies.
// --runs: whole runs through RunEngine with bot policies: how far runs get, score, and estimated run time.

int matches = 2000;
int? runs = null;
ulong baseSeed = 1;
string? logStage = null;
for (int i = 0; i < args.Length; i++)
{
    switch (args[i])
    {
        case "--matches": matches = int.Parse(args[++i]); break;
        case "--seed": baseSeed = ulong.Parse(args[++i]); break;
        case "--log": logStage = args[++i]; break;
        case "--runs": runs = int.Parse(args[++i]); break;
        case "--help" or "-h":
            Console.WriteLine("Options: --matches N (default 2000)  --seed S (default 1)  --log STAGE_ID (print one match's event log)");
            Console.WriteLine("         --runs N (simulate N whole runs per bot policy: stage reach %, champion %, score, estimated run seconds)");
            Console.WriteLine($"Balance data comes from the embedded /data, or from ${GameData.DataDirEnvVar} if set.");
            return;
        default:
            Console.Error.WriteLine($"Unknown option {args[i]}. Try --help.");
            return;
    }
}

var data = GameData.Default;

if (logStage is not null)
{
    var setup = QuickMatch.Create(data, baseSeed, data.Stage(logStage));
    Console.WriteLine($"Seed {baseSeed}, stage {logStage}");
    PrintTeam(setup.Blue, setup.BlueComp);
    PrintTeam(setup.Red, setup.RedComp);
    var result = MatchSim.Simulate(setup, data, p =>
    {
        Console.WriteLine($"   >> {p.Question} [A] {p.LabelA} / [B] {p.LabelB}  (gold lead {p.GoldLead:+#;-#;0}, good call: {p.GoodOption})");
        return p.GoodOption;
    });
    foreach (var e in result.Events)
        Console.WriteLine($"{e.Minute,3}' {e.BlueGold - e.RedGold,6:+#;-#;0}g  {EventText.Describe(e, setup)}");
    return;
}

if (runs is { } runCount)
{
    RunReport.Print(data, runCount, baseSeed);
    return;
}

(string Name, Func<ShotcallPrompt, ShotcallOption>? Policy)[] policies =
[
    ("good calls", p => p.GoodOption),
    ("timeout", null),
    ("bad calls", p => p.GoodOption == ShotcallOption.A ? ShotcallOption.B : ShotcallOption.A),
];

var sw = Stopwatch.StartNew();
Console.WriteLine($"{matches} matches per stage and policy, base seed {baseSeed}. Squad = best of a fresh scouting pool, no cards.");
Console.WriteLine();
Console.WriteLine($"{"Stage",-32}{"Opp",5}  {"good",7}{"timeout",9}{"bad",7}  {"avg min",8}{"kills",7}{"sudden",8}");

foreach (var stage in data.Stages.Stages.Where(s => s.Kind != StageKind.Scouting))
{
    var winRates = new List<double>();
    double minutes = 0, kills = 0, sudden = 0;
    foreach (var (name, policy) in policies)
    {
        int wins = 0;
        for (int i = 0; i < matches; i++)
        {
            var setup = QuickMatch.Create(data, baseSeed + (ulong)i, stage);
            var r = MatchSim.Simulate(setup, data, policy);
            if (r.BlueWon) wins++;
            if (policy is null)
            {
                var end = (MatchEnded)r.Events[^1];
                minutes += r.DurationMinutes;
                kills += end.BlueKills + end.RedKills;
                if (end.SuddenDeath) sudden++;
            }
        }
        winRates.Add(wins / (double)matches);
    }
    Console.WriteLine($"{stage.Name,-32}{stage.OpponentRating,5}  {winRates[0],7:P0}{winRates[1],9:P0}{winRates[2],7:P0}  {minutes / matches,8:F1}{kills / matches,7:F1}{sudden / matches,8:P0}");
}

Console.WriteLine();
Console.WriteLine($"Done in {sw.Elapsed.TotalSeconds:F1}s.");

static void PrintTeam(Team team, TeamComp comp)
{
    Console.WriteLine($"{team.Name} (avg {team.AverageOverall:F0})");
    foreach (var p in team.Players)
        Console.WriteLine($"   {p.Role,-8}{p.Handle,-18}{p.Tier,-12} M{p.Stats.Mechanics} Ma{p.Stats.Macro} T{p.Stats.Teamwork} Me{p.Stats.Mentality}  [{string.Join(", ", p.Traits)}]  on {comp[p.Role].Name} ({comp[p.Role].Class}, {comp[p.Role].Curve})");
}
