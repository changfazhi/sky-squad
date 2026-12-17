using SkySquad.Core.Models;

namespace SkySquad.Core.Sim;

/// <summary>Everything a match depends on. Same setup + same shotcall choices = same event log.</summary>
public sealed record MatchSetup
{
    public required ulong Seed { get; init; }
    public required Team Blue { get; init; }
    public required Team Red { get; init; }
    public required TeamComp BlueComp { get; init; }
    public required TeamComp RedComp { get; init; }
    /// <summary>How many times the sim pauses for a call (0–2).</summary>
    public int Shotcalls { get; init; } = 1;
    /// <summary>The side the fan controls; shotcalls are offered to it.</summary>
    public Side CallingSide { get; init; } = Side.Blue;
    /// <summary>Series length, for traits like Choker.</summary>
    public int BestOf { get; init; } = 1;
    /// <summary>Tilt carried in from earlier matches, per player id (0..1).</summary>
    public IReadOnlyDictionary<string, double> StartingTilt { get; init; } = new Dictionary<string, double>();
    public IReadOnlyList<RoleSynergy> BlueSynergies { get; init; } = [];
    public IReadOnlyList<RoleSynergy> RedSynergies { get; init; } = [];

    public Team TeamOf(Side side) => side == Side.Blue ? Blue : Red;
    public TeamComp CompOf(Side side) => side == Side.Blue ? BlueComp : RedComp;
    public IReadOnlyList<RoleSynergy> SynergiesOf(Side side) => side == Side.Blue ? BlueSynergies : RedSynergies;

    public Player? FindPlayer(string id) =>
        Blue.Players.FirstOrDefault(p => p.Id == id) ?? Red.Players.FirstOrDefault(p => p.Id == id);
}

public enum ShotcallKind
{
    /// <summary>An objective is up: A = contest it, B = give it up and take a tower elsewhere.</summary>
    ContestOrTrade,
    /// <summary>Nothing is up: A = force a fight now, B = farm and scale.</summary>
    ForceOrFarm,
}

public enum ShotcallOption { A, B }

/// <summary>
/// A paused decision. <see cref="GoodOption"/> is the call a sharp reader of the game state would make;
/// the UI must not reveal it. <see cref="TimeoutOption"/> is used when the timer runs out
/// (the squad's Shotcaller makes the good call; without one it's a coin flip).
/// </summary>
public sealed record ShotcallPrompt(
    int Index,
    int Minute,
    ShotcallKind Kind,
    ObjectiveKind? Objective,
    Lane TradeLane,
    ShotcallOption GoodOption,
    ShotcallOption TimeoutOption,
    int GoldLead)
{
    public string LabelA => Kind == ShotcallKind.ContestOrTrade ? "Contest" : "Force a fight";
    public string LabelB => Kind == ShotcallKind.ContestOrTrade ? $"Trade {TradeLane} tower" : "Farm and scale";

    public string Question => Kind == ShotcallKind.ContestOrTrade
        ? $"Enemy at the {Objective}!"
        : "Map is quiet. What's the plan?";
}

/// <summary>A finished match. <see cref="EndTilt"/> carries into the next match of the run.</summary>
public sealed record MatchResult(MatchSetup Setup, IReadOnlyList<MatchEvent> Events, Side Winner, IReadOnlyDictionary<string, double> EndTilt)
{
    public bool BlueWon => Winner == Side.Blue;
    public int DurationMinutes => Events[^1].Minute;
}
