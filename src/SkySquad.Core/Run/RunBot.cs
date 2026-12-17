using SkySquad.Core.Random;
using SkySquad.Core.Sim;

namespace SkySquad.Core.Run;

/// <summary>
/// How a bot plays a run. <see cref="GoodCallChance"/> null = never answers (every shotcall times out).
/// <see cref="BestCard"/> false = takes whatever the card timeout takes.
/// </summary>
public sealed record BotPolicy(string Name, double DraftSkill, double? GoodCallChance, bool BestCard, bool TimeoutDraft = false)
{
    /// <summary>Makes the good call 75% of the time, drafts decently, takes the strongest card.</summary>
    public static readonly BotPolicy Decent = new("decent", 0.6, 0.75, BestCard: true);
    /// <summary>Always makes the good call.</summary>
    public static readonly BotPolicy Good = new("good", 0.6, 1.0, BestCard: true);
    /// <summary>An idle player: every timer runs out.</summary>
    public static readonly BotPolicy Timeout = new("timeout", 0.5, null, BestCard: false, TimeoutDraft: true);
}

/// <summary>What happened in a bot run, for the balance runner's time estimate.</summary>
public sealed record BotRunStats(int Matches, int GameMinutes, int Shotcalls, int CardPicks);

/// <summary>Plays whole runs headlessly through <see cref="RunEngine"/>: balance runner, tests, and later attract mode and soak tests.</summary>
public sealed class RunBot(RunEngine engine)
{
    public (RunState Final, BotRunStats Stats) Play(ulong seed, BotPolicy policy, string username = "BOT")
    {
        var advisor = new RunAdvisor(engine);
        var state = engine.AutoScout(engine.Start(seed, username));
        int matches = 0, minutes = 0, calls = 0, cards = 0;
        while (!state.IsOver)
        {
            switch (state.Phase)
            {
                case RunPhase.Draft:
                    state = engine.AutoDraft(state, policy.TimeoutDraft ? null : policy.DraftSkill);
                    break;
                case RunPhase.Match:
                    var rng = new SeededRng(RunEngine.SubSeed(state.PendingMatch!.Seed, "bot"));
                    Func<ShotcallPrompt, ShotcallOption>? chooser = policy.GoodCallChance is { } chance
                        ? p => rng.Chance(chance) ? p.GoodOption : Other(p.GoodOption)
                        : null;
                    var result = engine.SimulateMatch(state, chooser);
                    matches++;
                    minutes += result.DurationMinutes;
                    calls += result.Events.OfType<ShotcallMade>().Count();
                    state = engine.CompleteMatch(state, result);
                    break;
                case RunPhase.CardPick:
                    cards++;
                    if (policy.BestCard)
                    {
                        var (card, targets) = advisor.BestCard(state);
                        state = engine.ChooseCard(state, card.Id, targets);
                    }
                    else state = engine.TimeoutCard(state);
                    break;
                default:
                    throw new InvalidOperationException($"Bot can't handle phase {state.Phase}.");
            }
        }
        return (state, new BotRunStats(matches, minutes, calls, cards));
    }

    private static ShotcallOption Other(ShotcallOption o) => o == ShotcallOption.A ? ShotcallOption.B : ShotcallOption.A;
}
