namespace SkySquad.Core.Models;

public enum RunStatus { InProgress, Eliminated, Champion }

/// <summary>A role-pair synergy unlocked by a Scrim Block card.</summary>
public sealed record RoleSynergy(Role A, Role B, int Bonus);

public sealed record MatchRecord(string StageId, string OpponentName, bool Won, int SeriesWins, int SeriesLosses, ulong Seed);

/// <summary>
/// Everything about a run in progress. Immutable: progression logic (M2) returns new states,
/// which keeps runs replayable from the seed plus the list of player inputs.
/// </summary>
public sealed record RunState
{
    public required ulong Seed { get; init; }
    public required Team Squad { get; init; }
    public int StageIndex { get; init; }
    public int Lives { get; init; }
    public int SwissWins { get; init; }
    public int SwissLosses { get; init; }
    /// <summary>0 before the Promotion Match, 1 after. Gates card rarity.</summary>
    public int CardTier { get; init; }
    /// <summary>Carry-over tilt per player id, 0..1.</summary>
    public IReadOnlyDictionary<string, double> Tilt { get; init; } = new Dictionary<string, double>();
    public IReadOnlyList<RoleSynergy> UnlockedSynergies { get; init; } = [];
    public IReadOnlyList<MatchRecord> History { get; init; } = [];
    public RunStatus Status { get; init; } = RunStatus.InProgress;
}
