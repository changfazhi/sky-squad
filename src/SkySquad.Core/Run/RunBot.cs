using SkySquad.Core.Random;
using SkySquad.Core.Sim;

namespace SkySquad.Core.Run;

/// <summary>
/// How a bot plays a run. <see cref="GoodCallChance"/> null = never answers (every shotcall times out).
/// <see cref="BestCard"/> false = takes whatever the card timeout takes.
/// <see cref="RedraftEveryMatch"/> false = like the booth UI's default: a full draft for the run's first match,
/// then "Keep comp" (<see cref="RunEngine.KeepComp"/>).
/// </summary>
public sealed record BotPolicy(string Name, double DraftSkill, double? GoodCallChance, bool BestCard, bool TimeoutDraft = false, bool RedraftEveryMatch = false)
{
    /// <summary>Makes the good call 75% of the time, drafts decently, takes the strongest card.</summary>
    public static readonly BotPolicy Decent = new("decent", 0.6, 0.75, BestCard: true);
    /// <summary>Always makes the good call.</summary>
    public static readonly BotPolicy Good = new("good", 0.6, 1.0, BestCard: true);
    /// <summary>An idle player: every timer runs out.</summary>
    public static readonly BotPolicy Timeout = new("timeout", 0.5, null, BestCard: false, TimeoutDraft: true);

    /// <summary>True when this policy never answers a prompt itself (every timer runs out).</summary>
    public bool IsIdle => GoodCallChance is null && TimeoutDraft && !BestCard;
}

/// <summary>What happened in a bot run, for the booth time estimate (<see cref="BoothTime"/>).</summary>
public sealed record BotRunStats(int Matches, int GameMinutes, int Shotcalls, int CardPicks, int FullDrafts);

/// <summary>Plays whole runs headlessly through <see cref="RunEngine"/>: balance runner, tests, and the game's autoplay / attract mode.</summary>
public sealed class RunBot(RunEngine engine)
{
    public (RunState Final, BotRunStats Stats) Play(ulong seed, BotPolicy policy, string username = "BOT")
    {
        var advisor = new RunAdvisor(engine);
        var state = engine.AutoScout(engine.Start(seed, username));
        int matches = 0, minutes = 0, calls = 0, cards = 0, drafts = 0;
        while (!state.IsOver)
        {
            switch (state.Phase)
            {
                case RunPhase.Draft:
                    if (FullDraft(state, policy))
                    {
                        drafts++;
                        state = engine.AutoDraft(state, policy.TimeoutDraft ? null : policy.DraftSkill);
                    }
                    else state = engine.KeepComp(state);
                    break;
                case RunPhase.Match:
                    var result = engine.SimulateMatch(state, Caller(policy, state.PendingMatch!.Seed));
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
        return (state, new BotRunStats(matches, minutes, calls, cards, drafts));
    }

    /// <summary>Whether the bot does a full draft now (first match of the run, or a policy that always redrafts).</summary>
    public bool FullDraft(RunState state, BotPolicy policy) => policy.RedraftEveryMatch || engine.PreviousComp(state) is null;

    /// <summary>
    /// The bot's shotcall chooser for one match (null = let every call time out). Seeded from the match seed,
    /// so the same match gets the same answers.
    /// </summary>
    public static Func<ShotcallPrompt, ShotcallOption>? Caller(BotPolicy policy, ulong matchSeed)
    {
        if (policy.GoodCallChance is not { } chance) return null;
        var rng = new SeededRng(RunEngine.SubSeed(matchSeed, "bot"));
        return p => rng.Chance(chance) ? p.GoodOption : Other(p.GoodOption);
    }

    private static ShotcallOption Other(ShotcallOption o) => o == ShotcallOption.A ? ShotcallOption.B : ShotcallOption.A;
}
