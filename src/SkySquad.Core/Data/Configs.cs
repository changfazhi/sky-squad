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
    public int KillGold { get; init; } = 300;
    public int TowerGold { get; init; } = 250;
    public int ThunderbirdGold { get; init; } = 150;
    public int LeviathanGold { get; init; } = 500;
    public double CorePushChance { get; init; } = 0.55;
    public double CorePushChanceWithBuff { get; init; } = 0.9;
    /// <summary>Multiplier per power curve for [Early, Mid, Late].</summary>
    public IReadOnlyDictionary<PowerCurve, double[]> Curves { get; init; } = new Dictionary<PowerCurve, double[]>();
    /// <summary>Game minute of the 1st and 2nd shotcall.</summary>
    public IReadOnlyList<int> ShotcallMinutes { get; init; } = [16, 20];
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
    public double XpPerPoint { get; init; } = 0.1;
    public int MinXpPerRun { get; init; } = 60;
    public double WelcomeBonusFraction { get; init; } = 0.2;
    /// <summary>XP needed to go from level i+1 to i+2. Past the end, the last value repeats.</summary>
    public IReadOnlyList<int> OrgLevelXp { get; init; } = [100];
    public IReadOnlyList<string> OrgLevelTitles { get; init; } = ["Garage Team"];
}

/// <summary>A named player: a Cloud9 legend, or a parody rival's star.</summary>
public sealed record NamedPlayer(string Handle, Role Role, IReadOnlyList<Trait> Traits, string Quip);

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

public sealed record TraitInfo(Trait Trait, string Name, string Description);

// File wrappers matching the top-level JSON shape.
internal sealed record HeroFile(IReadOnlyList<Hero> Heroes);
internal sealed record CardFile(IReadOnlyList<CardDefinition> Cards);
internal sealed record TraitFile(IReadOnlyList<TraitInfo> Traits);
