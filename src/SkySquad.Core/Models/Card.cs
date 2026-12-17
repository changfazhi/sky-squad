namespace SkySquad.Core.Models;

public enum CardRarity { Common, Rare, Epic }

public enum CardEffectKind { StatBoost, ClearTilt, UnlockSynergy, RevealPick, RosterSwap }

public enum CardTarget { None, ChoosePlayer, WholeTeam, ChooseTwoRoles, WeakestPlayer }

public sealed record CardEffect
{
    public CardEffectKind Kind { get; init; }
    public StatKind? Stat { get; init; }
    public int Amount { get; init; }
    public CardTarget Target { get; init; }
}

/// <summary>A training card offered between matches. MinTier 1 cards unlock after the Promotion Match.</summary>
public sealed record CardDefinition
{
    public required string Id { get; init; }
    public required string Name { get; init; }
    public required string Description { get; init; }
    public CardRarity Rarity { get; init; }
    public int MinTier { get; init; }
    public required CardEffect Effect { get; init; }
}
