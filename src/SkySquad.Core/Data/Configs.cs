using SkySquad.Core.Models;

namespace SkySquad.Core.Data;

/// <summary>Match sim tuning, loaded from data/sim.json. See that file for what each knob does.</summary>
public sealed record SimConfig
{
    public int MaxMinutes { get; init; } = 40;
    public int LaningEndsAt { get; init; } = 14;
    /// <summary>Minutes after this use the Late power-curve column.</summary>
    public int LateGameFrom { get; init; } = 26;
    public double SkirmishChance { get; init; } = 0.45;
    public double GankChance { get; init; } = 0.3;
    public int LanePressureForTower { get; init; } = 3;
    public int TeamFightEvery { get; init; } = 3;
    public int ThunderbirdFirstSpawn { get; init; } = 6;
    public int ThunderbirdRespawn { get; init; } = 5;
    public int LeviathanFirstSpawn { get; init; } = 20;
    public int LeviathanRespawn { get; init; } = 6;
    public int LeviathanBuffMinutes { get; init; } = 3;
    public double DuelScale { get; init; } = 9.0;
    public double FightScale { get; init; } = 7.0;
    public double Noise { get; init; } = 4.0;
    public double GamblerNoise { get; init; } = 9.0;
    public double CounterWeight { get; init; } = 1.0;
    public double GoldPerKRating { get; init; } = 1.2;
    public double GoldRatingCap { get; init; } = 8.0;
    public double ThunderbirdStackRating { get; init; } = 1.5;
    public double LeviathanBuffRating { get; init; } = 6.0;
    public double TiltMaxPenalty { get; init; } = 12.0;
    public double TiltPerDeath { get; init; } = 0.08;
    public double TiltPerBadCall { get; init; } = 0.2;
    /// <summary>Rating the calling side gains for the rest of the match after a good call (fights, duels, skirmishes).</summary>
    public double GoodCallMomentum { get; init; }
    /// <summary>Phase 6b: extra rating for the rest of the match after a smite steal (on top of the Leviathan buff).</summary>
    public double SmiteStealMomentum { get; init; } = 2;
    /// <summary>Phase 6b mini-games: rating for the rest of the match after a won OUTPLAY / a lost one / a SKILLSHOT hit.</summary>
    public double OutplayMomentum { get; init; } = 3;
    public double OutplayFailMomentum { get; init; } = 1;
    public double SkillshotMomentum { get; init; } = 3;
    /// <summary>Tilt for the caster who misses the SKILLSHOT.</summary>
    public double SkillshotMissTilt { get; init; } = 0.05;
    /// <summary>Rating the calling side loses for the rest of the match after a bad call.</summary>
    public double BadCallMomentum { get; init; }
    public int KillGold { get; init; } = 300;
    public int TowerGold { get; init; } = 250;
    public int ThunderbirdGold { get; init; } = 150;
    public int LeviathanGold { get; init; } = 500;
    public double CorePushChance { get; init; } = 0.55;
    public double CorePushChanceWithBuff { get; init; } = 0.9;
    /// <summary>Multiplier per power curve for [Early, Mid, Late].</summary>
    public IReadOnlyDictionary<PowerCurve, double[]> Curves { get; init; } = new Dictionary<PowerCurve, double[]>();
    /// <summary>
    /// Game minute of each shotcall, in order: a stage with N calls uses the first N (at SMITE DUEL stages the last one
    /// waits for the Leviathan's first spawn).
    /// </summary>
    public IReadOnlyList<int> ShotcallMinutes { get; init; } = [12, 16, 20];
}

public sealed record SynergyPair(HeroClass A, HeroClass B, int Bonus, string Name);

public sealed record MatchupTable
{
    /// <summary>Counters[A][B] = rating bonus when class A fights class B.</summary>
    public IReadOnlyDictionary<HeroClass, Dictionary<HeroClass, int>> Counters { get; init; } =
        new Dictionary<HeroClass, Dictionary<HeroClass, int>>();
    public IReadOnlyList<SynergyPair> Synergies { get; init; } = [];

    /// <summary>Counter bonus for <paramref name="a"/> against <paramref name="b"/>; falls back to the mirrored entry.</summary>
    public int Counter(HeroClass a, HeroClass b)
    {
        if (Counters.TryGetValue(a, out var row) && row.TryGetValue(b, out int v)) return v;
        if (Counters.TryGetValue(b, out var mirror) && mirror.TryGetValue(a, out int m)) return -m;
        return 0;
    }
}

public sealed record TierConfig(RankTier Tier, int Weight, int StatMin, int StatMax);

public sealed record ScoutingConfig
{
    public IReadOnlyList<TierConfig> Tiers { get; init; } = [];
    public double SecondTraitChance { get; init; }
    public IReadOnlyList<string> HandlePrefixes { get; init; } = [];
    public IReadOnlyList<string> HandleSuffixes { get; init; } = [];
    public IReadOnlyList<string> OpponentNames { get; init; } = [];
}

public sealed record StageTable
{
    public int StartingLives { get; init; } = 2;
    public IReadOnlyList<StageDefinition> Stages { get; init; } = [];
}

/// <summary>Score and meta-progression tuning, loaded from data/scoring.json.</summary>
public sealed record ScoringConfig
{
    public double SweepStep { get; init; } = 0.5;
    public int KillDiffPoints { get; init; } = 10;
    public int GoodCallPoints { get; init; } = 75;
    public int TrophyBonus { get; init; } = 3000;
    /// <summary>Score multiplier for a won series you trash-talked before ("can't wait to clap them :D").</summary>
    public double TweetMultiplier { get; init; } = 1.25;
    public double XpPerPoint { get; init; } = 0.1;
    public int MinXpPerRun { get; init; } = 60;
    public double WelcomeBonusFraction { get; init; } = 0.2;
    /// <summary>XP needed to go from level i+1 to i+2. Past the end, the last value repeats.</summary>
    public IReadOnlyList<int> OrgLevelXp { get; init; } = [100];
    public IReadOnlyList<string> OrgLevelTitles { get; init; } = ["Garage Team"];
}

/// <summary>A named player: a Cloud9 legend, or a parody rival's star.</summary>
/// <summary>
/// A named player: a Cloud9 legend (gamer tag only) or a parody rival's star. Phase 6b: <see cref="Outfit"/> is the
/// legend's chibi tribute look (jersey, maid, cat, wizard, pizza, captain, farmer, viking, professor, chef; original
/// pixel art, never a face likeness) and <see cref="BurstQuote"/> their LEGEND BURST meme line. <see cref="PokeLines"/>:
/// what the legend says when tapped on the title screen (falls back to the quip and burst line).
/// </summary>
public sealed record NamedPlayer(string Handle, Role Role, IReadOnlyList<Trait> Traits, string Quip, string Outfit = "jersey", string BurstQuote = "",
    IReadOnlyList<string>? PokeLines = null);

/// <summary>A parody rival team. Never a real org name.</summary>
public sealed record RivalTeam(string Name, string Region, string Quip, NamedPlayer? Star = null);

public sealed record RosterConfig
{
    /// <summary>Chance that each scouting slot is a Cloud9 legend instead of a generated rookie.</summary>
    public double LegendChance { get; init; }
    public int LegendStatMin { get; init; } = 66;
    public int LegendStatMax { get; init; } = 84;
    public IReadOnlyList<NamedPlayer> Cloud9Legends { get; init; } = [];
    public IReadOnlyList<RivalTeam> RivalTeams { get; init; } = [];
}

/// <summary>How a seriesAsOneMatch stage turns its single match into a series score. See data/run.json.</summary>
public sealed record SeriesDerivationConfig
{
    public double SweepBase { get; init; } = 0.3;
    public double SweepPerKill { get; init; } = 0.03;
    public double SweepMin { get; init; } = 0.15;
    public double SweepMax { get; init; } = 0.85;
}

/// <summary>Run rules (lives, tilt carry-over, cards, roster swaps), loaded from data/run.json.</summary>
public sealed record RunConfig
{
    /// <summary>Share of end-of-match tilt that carries into the next match.</summary>
    public double TiltCarry { get; init; } = 0.5;
    /// <summary>Phase 6b: VOD Review's prep, a rating edge for the whole next match.</summary>
    public double VodReviewEdge { get; init; } = 2;
    /// <summary>
    /// Phase 6b mini-games: the minute window they fall in (it closes before almost any match ends). How many a match
    /// gets is per stage (stages.json minigameChance / extraMinigameChance / maxMinigames).
    /// </summary>
    public int MinigameFirstMinute { get; init; } = 7;
    public int MinigameLastMinute { get; init; } = 27;
    /// <summary>After a lost life, replay the stage against a new opponent (false = move on without a card).</summary>
    public bool RetryStageAfterLostLife { get; init; } = true;
    public int ScoutingPerRole { get; init; } = 3;
    public int CardOffers { get; init; } = 3;
    /// <summary>Draft skill used when the draft timer runs out.</summary>
    public double TimeoutDraftSkill { get; init; } = 0.5;
    public int RosterSwapMinGain { get; init; } = 2;
    public double StarSigningLegendChance { get; init; } = 0.25;
    /// <summary>Tilt your Mid gains when a series you trash-talked before is lost (the tweet backfires).</summary>
    public double TweetLossTilt { get; init; } = 0.4;
    public SeriesDerivationConfig Series { get; init; } = new();
}

/// <summary>
/// Booth pacing, loaded from data/pacing.json: screen timers and playback speed (seconds of real time).
/// The Godot UI uses these exact values, and <see cref="Run.BoothTime"/> turns them into the run-time estimate
/// the balance runner prints, so the two can't drift apart. Pacing never changes an outcome.
/// </summary>
public sealed record PacingConfig
{
    /// <summary>Match playback speed: game minutes shown per real second.</summary>
    public double MinutesPerSecond { get; init; } = 2.5;
    /// <summary>"CLOUD9 vs RIVAL" banner before playback starts.</summary>
    public double MatchIntroSeconds { get; init; } = 1.0;
    /// <summary>"VICTORY" / "DEFEAT" banner after the last event.</summary>
    public double MatchOutroSeconds { get; init; } = 1.5;
    /// <summary>Scouting timer; at zero every empty role is auto-picked.</summary>
    public double ScoutingTimer { get; init; } = 20;
    /// <summary>Full draft timer (the first match of a run only); at zero the rest is auto-picked.</summary>
    public double DraftTimer { get; init; } = 15;
    public double ShotcallTimer { get; init; } = 5;
    /// <summary>Boss matches: the "can't wait to clap them :D" prompt after the intro banner; at zero it doesn't post.</summary>
    public double TweetTimer { get; init; } = 4;
    /// <summary>Result + card pick screen timer; at zero the first card is taken.</summary>
    public double CardTimer { get; init; } = 10;
    /// <summary>Result screen after a lost life (no card), before the replay starts.</summary>
    public double ResultSeconds { get; init; } = 4;
    /// <summary>The run-end screen can't be skipped for this long.</summary>
    public double RunEndLock { get; init; } = 8;
    /// <summary>
    /// Share of a decision timer a typical player uses before answering (estimate; Phase 3 playtests check it).
    /// The autoplay bot waits this long too, so its measured run time is comparable to the estimate.
    /// </summary>
    public double HumanTimerShare { get; init; } = 0.7;
    /// <summary>Phase 6b: the SMITE DUEL mini-game; at zero the needle hasn't been stopped and it's a miss.</summary>
    public double SmiteTimer { get; init; } = 3;
    /// <summary>Phase 6b: OUTPLAY combo time at the easiest difficulty (it shrinks against better opponents) and the SKILLSHOT time to fire.</summary>
    public double OutplayTimer { get; init; } = 3.4;
    public double SkillshotTimer { get; init; } = 4;
    /// <summary>The mini-game's result banner before play goes on.</summary>
    public double MinigameResultSeconds { get; init; } = 0.9;
    /// <summary>The "CHANCE TO SMITE STEAL!" / "CHANCE TO OUTPLAY!" banner shown before each mini-game starts (its timer waits).</summary>
    public double MinigameIntroSeconds { get; init; } = 1.3;
    /// <summary>Phase 6b: the pixel cutscene after a card is picked (tap to skip).</summary>
    public double CardSceneSeconds { get; init; } = 1.6;
    /// <summary>Phase 6b: the Grand Final entrance (DemonKing rolls onto the stage; tap to skip).</summary>
    public double BossIntroSeconds { get; init; } = 3.5;
    /// <summary>Attract mode: seconds of no input on the title before a demo match plays.</summary>
    public double AttractIdleSeconds { get; init; } = 30;
    /// <summary>Attract mode: after a demo, the title (with the leaderboard) shows this long before the next demo.</summary>
    public double AttractTitleSeconds { get; init; } = 12;
    /// <summary>Username entry with no input for this long: the name is cleared and the game returns to the title.</summary>
    public double UsernameIdleSeconds { get; init; } = 30;
}

/// <summary>
/// Offline caster lines, loaded from data/caster.json. <see cref="Lines"/> maps an event key (see
/// <see cref="Caster.CasterLines.Placeholders"/>) to template variants with {placeholders}; one variant is picked
/// deterministically per event. <see cref="Tweet"/> holds the trash-talk tweet texts.
/// </summary>
public sealed record CasterConfig
{
    public IReadOnlyDictionary<string, IReadOnlyList<string>> Lines { get; init; } = new Dictionary<string, IReadOnlyList<string>>();
    public TweetConfig Tweet { get; init; } = new();
}

/// <summary>The trash-talk tweet before boss matches. Templates use {opponent}, {star} and {starQuip}.</summary>
public sealed record TweetConfig
{
    /// <summary>The question on the pre-match prompt.</summary>
    public string Prompt { get; init; } = "Post \"can't wait to clap them :D\"?";
    /// <summary>The tweet itself.</summary>
    public string Text { get; init; } = "can't wait to clap {opponent} :D";
    /// <summary>The opponent's reply on the meme panel, per rival team name (e.g. Tea One's star answers).</summary>
    public IReadOnlyDictionary<string, string> RivalReplies { get; init; } = new Dictionary<string, string>();
    /// <summary>Replies from anyone else.</summary>
    public IReadOnlyList<string> Replies { get; init; } = [];
    /// <summary>Caption under the meme panel when the tweet backfired.</summary>
    public IReadOnlyList<string> Backfire { get; init; } = [];
    /// <summary>Caption when you won after tweeting.</summary>
    public IReadOnlyList<string> Cashed { get; init; } = [];
}

public sealed record TraitInfo(Trait Trait, string Name, string Description);

// File wrappers matching the top-level JSON shape.
internal sealed record HeroFile(IReadOnlyList<Hero> Heroes);
internal sealed record CardFile(
    IReadOnlyList<CardDefinition> Cards,
    IReadOnlyDictionary<CardRarity, int>? RarityWeights,
    IReadOnlyList<TagSynergy>? TagSynergies,
    IReadOnlyList<Cosmetic>? Cosmetics);
internal sealed record TraitFile(IReadOnlyList<TraitInfo> Traits);
