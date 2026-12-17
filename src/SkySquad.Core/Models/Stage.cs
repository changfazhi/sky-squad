namespace SkySquad.Core.Models;

public enum StageKind { Scouting, Match, Swiss }

/// <summary>What losing a match at this stage costs.</summary>
public enum LossRule { None, EndRun, LoseLife, SwissRecord }

public sealed record StageDefinition
{
    public required string Id { get; init; }
    public required string Name { get; init; }
    public StageKind Kind { get; init; }
    public int BestOf { get; init; } = 1;
    public LossRule LossRule { get; init; } = LossRule.None;
    /// <summary>Average stat rating of generated opponents.</summary>
    public int OpponentRating { get; init; }
    /// <summary>Shotcalls offered per simulated match.</summary>
    public int Shotcalls { get; init; } = 1;
    /// <summary>Simulate the whole series as one match plus a series score (keeps the run short).</summary>
    public bool SeriesAsOneMatch { get; init; }
    public bool Fearless { get; init; }
    public bool IsBoss { get; init; }
    public int? UnlocksCardTier { get; init; }
    /// <summary>Base score for winning this stage, before the series-margin multiplier.</summary>
    public int Points { get; init; }
    /// <summary>Team names this stage draws opponents from (parody rivals late on). Empty = generic names.</summary>
    public IReadOnlyList<string> OpponentPool { get; init; } = [];
    /// <summary>
    /// Phase 6b: when Cloud9 contests the Leviathan here, the player gets the SMITE DUEL timing mini-game. A hit steals
    /// the Leviathan whoever wins the fight; a miss plays exactly like a normal contest.
    /// </summary>
    public bool SmiteDuel { get; init; }
    /// <summary>
    /// Progression curve (Phase 6b, Fa Zhi's second playtest): chance a match here gets an OUTPLAY / SKILLSHOT mini-game,
    /// the chance of each extra one, and the most per match. 0 = none at this stage (the early stages stay short).
    /// At stages with mini-games, a match after one without any always gets one (<see cref="Sim.MinigameRules.Schedule"/>).
    /// </summary>
    public double MinigameChance { get; init; }
    public double ExtraMinigameChance { get; init; }
    public int MaxMinigames { get; init; } = 2;
    /// <summary>
    /// Playback speed multiplier for this stage's matches (on pacing.json minutesPerSecond): above 1 = faster (short
    /// early games), below 1 = slower (the finals breathe). UI and booth-time model only: it never changes an outcome.
    /// </summary>
    public double PlaybackSpeed { get; init; } = 1.0;
    /// <summary>Music loop for this stage: "chill" (menus, early stages), "tense" (National Finals on) or "final".</summary>
    public string Music { get; init; } = "chill";
    public int SwissWinsNeeded { get; init; }
    public int SwissLossesAllowed { get; init; }
}
