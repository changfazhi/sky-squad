namespace SkySquad.Core.Models;

public sealed record PlayerStats(int Mechanics, int Macro, int Teamwork, int Mentality)
{
    public double Overall => (Mechanics + Macro + Teamwork + Mentality) / 4.0;

    public PlayerStats Add(StatKind stat, int amount) => stat switch
    {
        StatKind.Mechanics => this with { Mechanics = Clamp(Mechanics + amount) },
        StatKind.Macro => this with { Macro = Clamp(Macro + amount) },
        StatKind.Teamwork => this with { Teamwork = Clamp(Teamwork + amount) },
        StatKind.Mentality => this with { Mentality = Clamp(Mentality + amount) },
        _ => this,
    };

    private static int Clamp(int v) => Math.Clamp(v, 0, 100);
}

public enum StatKind { Mechanics, Macro, Teamwork, Mentality }

/// <summary>
/// A pro player. Most handles are generated. <see cref="IsLegend"/> marks a real Cloud9 alumnus (gamer tag only,
/// from data/rosters.json); <see cref="Quip"/> is their light-hearted one-liner for cards and the caster.
/// </summary>
public sealed record Player(
    string Id,
    string Handle,
    Role Role,
    RankTier Tier,
    PlayerStats Stats,
    IReadOnlyList<Trait> Traits,
    bool IsLegend = false,
    string? Quip = null)
{
    public bool Has(Trait trait) => Traits.Contains(trait);
}
