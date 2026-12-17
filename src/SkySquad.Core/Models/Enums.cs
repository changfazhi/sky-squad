namespace SkySquad.Core.Models;

public enum Role { Top, Jungle, Mid, Bot, Support }

public enum RankTier { Diamond, Master, Grandmaster, Challenger }

public enum HeroClass { Tank, Bruiser, Assassin, Mage, Marksman, Enchanter }

/// <summary>When a hero is strongest.</summary>
public enum PowerCurve { Early, Mid, Late }

/// <summary>Early (laning), Mid, Late. Indexes into the power-curve tables.</summary>
public enum GamePhase { Early = 0, Mid = 1, Late = 2 }

public enum Trait { Gambler, Wall, Shotcaller, Choker, Clutch, LaneBully }

public enum Side { Blue, Red }

public enum Lane { Top, Mid, Bot }

/// <summary>Original objective names: the Thunderbird is the recurring small objective, the Leviathan the big one.</summary>
public enum ObjectiveKind { Thunderbird, Leviathan }

public static class SideExtensions
{
    public static Side Opponent(this Side side) => side == Side.Blue ? Side.Red : Side.Blue;
}

public static class Roles
{
    public static readonly Role[] All = [Role.Top, Role.Jungle, Role.Mid, Role.Bot, Role.Support];
}
