using SkySquad.Core.Random;
using SkySquad.Core.Sim;

namespace SkySquad.Core.Run;

/// <summary>
/// How a bot plays a run. <see cref="GoodCallChance"/> null = never answers (every shotcall times out).
/// <see cref="BestCard"/> false = takes whatever the card timeout takes.
/// <see cref="RedraftEveryMatch"/> false = like the booth UI's default: a full draft for the run's first match,
/// then "Keep comp" (<see cref="RunEngine.KeepComp"/>).
/// </summary>
/// <see cref="Tweets"/> false = never posts the trash-talk tweet (the prompt times out on "no"); true = posts it when the squad looks strong enough.
/// <see cref="SmiteChance"/>: how often the bot lands the SMITE DUEL needle (Phase 6b; 0 = never stops it).
/// <see cref="MinigameSkill"/>: chance to win an OUTPLAY / SKILLSHOT at difficulty 0 (it drops by 0.35 at difficulty 1).
public sealed record BotPolicy(string Name, double DraftSkill, double? GoodCallChance, bool BestCard, bool TimeoutDraft = false, bool RedraftEveryMatch = false, bool Tweets = true, double SmiteChance = 0.45, double MinigameSkill = 0.8)
{
    /// <summary>Makes the good call 75% of the time, drafts decently, takes the strongest card, lands 45% of smites.</summary>
    public static readonly BotPolicy Decent = new("decent", 0.6, 0.75, BestCard: true);
    /// <summary>Always makes the good call, lands 75% of smites.</summary>
    public static readonly BotPolicy Good = new("good", 0.6, 1.0, BestCard: true, SmiteChance: 0.75, MinigameSkill: 0.95);
    /// <summary>An idle player: every timer runs out.</summary>
    public static readonly BotPolicy Timeout = new("timeout", 0.5, null, BestCard: false, TimeoutDraft: true, Tweets: false, SmiteChance: 0, MinigameSkill: 0);

    /// <summary>True when this policy never answers a prompt itself (every timer runs out).</summary>
    public bool IsIdle => GoodCallChance is null && TimeoutDraft && !BestCard && !Tweets;
}

/// <summary>
/// What happened in a bot run, for the booth time estimate (<see cref="BoothTime"/>). <see cref="Shotcalls"/> counts
/// prompted calls only (auto-resolved ones don't pause); <see cref="TweetPrompts"/> counts boss-match tweet prompts.
/// </summary>
/// <see cref="BossIntros"/> counts Grand Final entrances (the DemonKing cutscene, Phase 6b); <see cref="SmiteDuels"/> the smite mini-games played;
/// <see cref="Outplays"/> / <see cref="Skillshots"/> the OUTPLAY / SKILLSHOT mini-games, and <see cref="MinigameSeconds"/> their timers
/// added up (<see cref="MinigameRules.TimerSeconds"/>: the OUTPLAY timer shrinks against better opponents).
/// <see cref="PlaybackSeconds"/>: real seconds of match playback at each stage's speed (<see cref="BoothTime.PlaybackSeconds"/>);
/// null = every match at the base speed (GameMinutes / minutesPerSecond).
public sealed record BotRunStats(int Matches, int GameMinutes, int Shotcalls, int CardPicks, int FullDrafts, int TweetPrompts = 0, int BossIntros = 0, int SmiteDuels = 0,
    int Outplays = 0, int Skillshots = 0, double MinigameSeconds = 0, double? PlaybackSeconds = null);

/// <summary>Plays whole runs headlessly through <see cref="RunEngine"/>: balance runner, tests, and the game's autoplay / attract mode.</summary>
public sealed class RunBot(RunEngine engine)
{
    /// <param name="onMatch">Optional hook, called with the state just before each match is played (balance tools).</param>
    public (RunState Final, BotRunStats Stats) Play(ulong seed, BotPolicy policy, string username = "BOT", Action<RunState>? onMatch = null)
    {
        var advisor = new RunAdvisor(engine);
        var state = engine.AutoScout(engine.Start(seed, username));
        int matches = 0, minutes = 0, calls = 0, cards = 0, drafts = 0, tweets = 0, intros = 0, smites = 0, outplays = 0, skillshots = 0;
        double minigameSeconds = 0, playback = 0;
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
                    if (engine.HasBossIntro(state)) intros++;
                    if (engine.CanTweet(state))
                    {
                        tweets++;
                        if (policy.Tweets && advisor.ShouldTweet(state)) state = engine.PostTweet(state);
                    }
                    onMatch?.Invoke(state);
                    var result = engine.SimulateMatch(state, Caller(policy, state.PendingMatch!.Seed), Smiter(policy, state.PendingMatch!.Seed, state.PendingMatch!.MinigameDifficulty), Player(policy, state.PendingMatch!.Seed));
                    smites += PromptedSmites(result);
                    outplays += result.Events.OfType<MinigamePlayed>().Count(g => g.Kind == MinigameKind.Outplay);
                    skillshots += result.Events.OfType<MinigamePlayed>().Count(g => g.Kind == MinigameKind.Skillshot);
                    minigameSeconds += result.Events.OfType<MinigamePlayed>().Sum(g => MinigameRules.TimerSeconds(engine.Data.Pacing, g.Kind, result.Setup.MinigameDifficulty));
                    matches++;
                    minutes += result.DurationMinutes;
                    playback += BoothTime.PlaybackSeconds(engine.Data.Pacing, engine.StageOf(state), result.DurationMinutes);
                    calls += PromptedCalls(result);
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
        return (state, new BotRunStats(matches, minutes, calls, cards, drafts, tweets, intros, smites, outplays, skillshots, minigameSeconds, playback));
    }

    /// <summary>Calls that paused the match for a prompt (not the ones "The Shotcaller Called It" resolved).</summary>
    public static int PromptedCalls(MatchResult result) => result.Events.OfType<ShotcallMade>().Count(c => !c.Auto);

    /// <summary>SMITE DUEL mini-games that were played (not the ones "The Shotcaller Called It" resolved).</summary>
    public static int PromptedSmites(MatchResult result) => result.Events.OfType<SmiteDuel>().Count(s => !s.Auto);

    /// <summary>
    /// The bot's smite timing for one match: hits with <see cref="BotPolicy.SmiteChance"/>, less often against better
    /// opponents (<see cref="MinigameRules.BotSmiteChance"/>), seeded from the match.
    /// </summary>
    public static Func<ShotcallPrompt, bool>? Smiter(BotPolicy policy, ulong matchSeed, double difficulty)
    {
        if (policy.SmiteChance <= 0) return null;
        var rng = new SeededRng(RunEngine.SubSeed(matchSeed, "smite"));
        double chance = MinigameRules.BotSmiteChance(policy.SmiteChance, difficulty);
        return _ => rng.Chance(chance);
    }

    /// <summary>The bot's OUTPLAY / SKILLSHOT results for one match, seeded from the match; harder against better opponents.</summary>
    public static Func<MinigamePrompt, bool>? Player(BotPolicy policy, ulong matchSeed)
    {
        if (policy.MinigameSkill <= 0) return null;
        var rng = new SeededRng(RunEngine.SubSeed(matchSeed, "minigame"));
        return p => rng.Chance(MinigameRules.BotMinigameChance(policy.MinigameSkill, p.Difficulty));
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
