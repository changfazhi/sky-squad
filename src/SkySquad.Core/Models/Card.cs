namespace SkySquad.Core.Models;

/// <summary>Card rarity. Display colours: Common grey, Rare blue, Epic purple, Legendary gold.</summary>
public enum CardRarity { Common, Rare, Epic, Legendary }

public enum CardEffectKind
{
    StatBoost,
    ClearTilt,
    UnlockSynergy,
    RevealPick,
    RosterSwap,
    /// <summary>+Amount to every stat of the targets.</summary>
    AllStats,
    /// <summary>The next Amount matches: every shotcall resolves as the good call ("The Shotcaller Called It").</summary>
    AutoGoodCalls,
}

public enum CardTarget { None, ChoosePlayer, WholeTeam, ChooseTwoRoles, WeakestPlayer }

public sealed record CardEffect
{
    public CardEffectKind Kind { get; init; }
    public StatKind? Stat { get; init; }
    public int Amount { get; init; }
    public CardTarget Target { get; init; }
    /// <summary>Also clears the whole squad's tilt after the effect.</summary>
    public bool ClearTilt { get; init; }
    /// <summary>Phase 6b: share of the squad's tilt removed after the effect (0.5 = half), e.g. Team Dinner.</summary>
    public double TiltRelief { get; init; }
    /// <summary>Phase 6b: StatBoost on chosen players also gives everyone else this much.</summary>
    public int SplashAmount { get; init; }
}

/// <summary>A training card offered between matches. MinTier 1 cards unlock after the Promotion Match.</summary>
public sealed record CardDefinition
{
    public required string Id { get; init; }
    public required string Name { get; init; }
    public required string Description { get; init; }
    public CardRarity Rarity { get; init; }
    public int MinTier { get; init; }
    /// <summary>Only offered when the run has at most this many lives left (null = always). Last Seed Miracle uses 1.</summary>
    public int? MaxLives { get; init; }
    /// <summary>Synergy tags ("Mind", "Macro", "Meme"...). Holding enough cards with one tag triggers its <see cref="TagSynergy"/>.</summary>
    public IReadOnlyList<string> Tags { get; init; } = [];
    /// <summary>A cosmetic id (cards.json cosmetics) this card unlocks for the player's username, kept across runs.</summary>
    public string? Unlocks { get; init; }
    public required CardEffect Effect { get; init; }
}

/// <summary>
/// A named bonus that fires once per run when the squad holds <see cref="Count"/> cards with <see cref="Tag"/>
/// (Balatro-style set-up-and-fire). The bonus is an ordinary card effect aimed at the whole team.
/// </summary>
public sealed record TagSynergy
{
    public required string Tag { get; init; }
    public required string Name { get; init; }
    public required string Description { get; init; }
    public int Count { get; init; } = 2;
    public required CardEffect Bonus { get; init; }
}

/// <summary>A cosmetic a username can unlock (shown as a badge until Phase 5 adds the art).</summary>
public sealed record Cosmetic(string Id, string Name, string Description);
