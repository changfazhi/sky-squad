using System.Text.Json.Serialization;
using SkySquad.Core.Models;

namespace SkySquad.Core.Sim;

/// <summary>
/// One entry in a match's event log. The renderer and the caster only ever read these; they never
/// decide anything. <see cref="Minute"/> is abstract game time; gold totals are snapshots after the event.
/// </summary>
[JsonPolymorphic(TypeDiscriminatorPropertyName = "type")]
[JsonDerivedType(typeof(MatchStarted), "start")]
[JsonDerivedType(typeof(ObjectiveSpawned), "objectiveSpawned")]
[JsonDerivedType(typeof(LaneKill), "laneKill")]
[JsonDerivedType(typeof(ObjectiveTaken), "objectiveTaken")]
[JsonDerivedType(typeof(TeamFight), "teamFight")]
[JsonDerivedType(typeof(TowerDestroyed), "tower")]
[JsonDerivedType(typeof(ShotcallOffered), "shotcallOffered")]
[JsonDerivedType(typeof(ShotcallMade), "shotcallMade")]
[JsonDerivedType(typeof(SmiteDuel), "smiteDuel")]
[JsonDerivedType(typeof(MinigamePlayed), "minigame")]
[JsonDerivedType(typeof(CoreDestroyed), "core")]
[JsonDerivedType(typeof(MatchEnded), "end")]
public abstract record MatchEvent
{
    public int Minute { get; init; }
    public int BlueGold { get; init; }
    public int RedGold { get; init; }
}

public sealed record MatchStarted(string BlueTeam, string RedTeam) : MatchEvent;

public sealed record ObjectiveSpawned(ObjectiveKind Objective) : MatchEvent;

/// <summary>A solo kill in lane, or a gank if the jungler joined. <see cref="Side"/> is the killer's side.</summary>
public sealed record LaneKill(Side Side, Lane Lane, string KillerId, string VictimId, bool IsGank) : MatchEvent;

public sealed record ObjectiveTaken(Side Side, ObjectiveKind Objective, bool Contested) : MatchEvent;

/// <summary>A 5v5. <see cref="MvpId"/> is the winning side's standout player (for the caster and hero moments).</summary>
public sealed record TeamFight(Side Winner, int WinnerKills, int LoserKills, string MvpId, ObjectiveKind? At) : MatchEvent;

/// <summary><see cref="Side"/> destroyed one of the enemy's towers in <see cref="Lane"/>.</summary>
public sealed record TowerDestroyed(Side Side, Lane Lane, int TowersLeftInLane) : MatchEvent;

/// <summary>The sim is paused waiting for a call. Details are in <see cref="MatchSim.PendingShotcall"/>.</summary>
public sealed record ShotcallOffered(int Index, ShotcallKind Kind, Side Side, ObjectiveKind? Objective) : MatchEvent;

/// <summary>A call was made. <see cref="Auto"/>: resolved by "The Shotcaller Called It" card (no prompt, no timer).</summary>
public sealed record ShotcallMade(int Index, ShotcallKind Kind, Side Side, ShotcallOption Choice, bool WasGoodCall, bool TimedOut) : MatchEvent
{
    public bool Auto { get; init; }
}

/// <summary>
/// Phase 6b: the SMITE DUEL after contesting the Leviathan. <see cref="Hit"/>: the needle landed and
/// <see cref="Side"/> steals it. <see cref="Auto"/>: resolved by "The Shotcaller Called It" (always a hit, no mini-game).
/// </summary>
public sealed record SmiteDuel(int Index, Side Side, bool Hit) : MatchEvent
{
    public bool Auto { get; init; }
}

/// <summary>
/// Phase 6b: an OUTPLAY or SKILLSHOT mini-game was played by <see cref="Side"/>'s <see cref="PlayerId"/> against
/// <see cref="OpponentId"/>. The kill it causes follows as a <see cref="LaneKill"/>.
/// </summary>
public sealed record MinigamePlayed(int Index, MinigameKind Kind, Side Side, string PlayerId, string OpponentId, bool Success) : MatchEvent;

public sealed record CoreDestroyed(Side Side) : MatchEvent;

public sealed record MatchEnded(Side Winner, int BlueKills, int RedKills, bool SuddenDeath) : MatchEvent;
