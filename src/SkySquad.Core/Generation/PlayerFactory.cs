using SkySquad.Core.Data;
using SkySquad.Core.Models;
using SkySquad.Core.Random;

namespace SkySquad.Core.Generation;

/// <summary>
/// Generates players (scouting pool, with rare real Cloud9 legends) and opponent teams (parody rivals late on).
/// Player ids are <c>idPrefix</c> plus a counter; give each factory in one run its own prefix so ids never collide.
/// </summary>
public sealed class PlayerFactory(GameData data, string idPrefix = "p")
{
    private static readonly Trait[] AllTraits = Enum.GetValues<Trait>();
    private int _nextId;

    /// <summary>
    /// A scouting ladder: <paramref name="perRole"/> candidates for each role, tier drawn by rarity weight.
    /// Each slot has a small chance to be a real Cloud9 legend instead (never the same legend twice).
    /// </summary>
    public IReadOnlyList<Player> ScoutingPool(SeededRng rng, int perRole = 3)
    {
        var pool = new List<Player>();
        var usedHandles = new HashSet<string>();
        var rosters = data.Rosters;
        foreach (var role in Roles.All)
            for (int i = 0; i < perRole; i++)
            {
                // Always draw both, so the RNG stream doesn't depend on which branch is taken.
                bool legendRoll = rng.Chance(rosters.LegendChance);
                var tier = DrawTier(rng);
                var legends = rosters.Cloud9Legends.Where(l => l.Role == role && !usedHandles.Contains(l.Handle)).ToList();
                if (legendRoll && legends.Count > 0)
                {
                    var legend = rng.Pick(legends);
                    usedHandles.Add(legend.Handle);
                    pool.Add(Named(rng, legend, RankTier.Challenger, () => rng.NextInt(rosters.LegendStatMin, rosters.LegendStatMax), isLegend: true));
                    continue;
                }
                var cfg = data.Scouting.Tiers.First(t => t.Tier == tier);
                pool.Add(Create(rng, role, tier, () => rng.NextInt(cfg.StatMin, cfg.StatMax), usedHandles));
            }
        return pool;
    }

    /// <summary>The opponent for a stage: a parody rival from the stage's pool if it has one, with their star player.</summary>
    public Team OpponentFor(SeededRng rng, StageDefinition stage)
    {
        string name = stage.OpponentPool.Count > 0 ? rng.Pick(stage.OpponentPool) : rng.Pick(data.Scouting.OpponentNames);
        var team = Opponent(rng, stage.OpponentRating, name);
        var rival = data.Rosters.RivalTeams.FirstOrDefault(r => r.Name == name);
        if (rival?.Star is not { } star) return team;
        int top = Math.Min(100, stage.OpponentRating + 8);
        var starPlayer = Named(rng, star, RankTier.Challenger, () => rng.NextInt(top - 4, top), isLegend: false);
        return team.ReplacePlayer(team[star.Role], starPlayer);
    }

    /// <summary>
    /// A signing for a Roster Swap card: a <paramref name="tier"/> player whose every stat is at least <paramref name="minStat"/>,
    /// or (with <paramref name="legendChance"/>) a Cloud9 legend not already in <paramref name="excludeHandles"/>.
    /// </summary>
    public Player Recruit(SeededRng rng, Role role, RankTier tier, int minStat, double legendChance, IReadOnlySet<string> excludeHandles)
    {
        bool legendRoll = rng.Chance(legendChance);
        var legends = data.Rosters.Cloud9Legends.Where(l => l.Role == role && !excludeHandles.Contains(l.Handle)).ToList();
        if (legendRoll && legends.Count > 0)
        {
            var legend = rng.Pick(legends);
            int legendLo = Math.Min(100, Math.Max(data.Rosters.LegendStatMin, minStat));
            int legendHi = Math.Min(100, Math.Max(data.Rosters.LegendStatMax, legendLo));
            return Named(rng, legend, RankTier.Challenger, () => rng.NextInt(legendLo, legendHi), isLegend: true);
        }
        var cfg = data.Scouting.Tiers.First(t => t.Tier == tier);
        int lo = Math.Min(100, Math.Max(cfg.StatMin, minStat));
        int hi = Math.Min(100, Math.Max(cfg.StatMax, lo));
        return Create(rng, role, tier, () => rng.NextInt(lo, hi), new HashSet<string>(excludeHandles));
    }

    private Player Named(SeededRng rng, NamedPlayer named, RankTier tier, Func<int> stat, bool isLegend) =>
        new($"{idPrefix}{_nextId++}", named.Handle, named.Role, tier, new PlayerStats(stat(), stat(), stat(), stat()), named.Traits, isLegend, named.Quip);

    /// <summary>The strongest candidate per role. Stand-in for a human scout in tests and the balance runner.</summary>
    public static Team AutoScout(IReadOnlyList<Player> pool, string name = "Cloud9") =>
        new(name, Roles.All.Select(r => pool.Where(p => p.Role == r).MaxBy(p => p.Stats.Overall)!).ToList(), IsCloud9: true);

    /// <summary>An opponent whose stats average around <paramref name="rating"/>.</summary>
    public Team Opponent(SeededRng rng, int rating, string? name = null)
    {
        var usedHandles = new HashSet<string>();
        var players = Roles.All
            .Select(role => Create(rng, role, TierFor(rating), () => Math.Clamp(rating + rng.NextInt(-6, 6), 1, 100), usedHandles))
            .ToList();
        return new Team(name ?? rng.Pick(data.Scouting.OpponentNames), players);
    }

    private Player Create(SeededRng rng, Role role, RankTier tier, Func<int> stat, HashSet<string> usedHandles)
    {
        var stats = new PlayerStats(stat(), stat(), stat(), stat());
        var traits = new List<Trait> { rng.Pick(AllTraits) };
        if (rng.Chance(data.Scouting.SecondTraitChance))
        {
            var second = rng.Pick(AllTraits);
            if (second != traits[0]) traits.Add(second);
        }
        return new Player($"{idPrefix}{_nextId++}", Handle(rng, usedHandles), role, tier, stats, traits);
    }

    private string Handle(SeededRng rng, HashSet<string> used)
    {
        for (int attempt = 0; ; attempt++)
        {
            string h = rng.Pick(data.Scouting.HandlePrefixes) + rng.Pick(data.Scouting.HandleSuffixes);
            if (attempt > 20) h += rng.NextInt(2, 99);
            if (used.Add(h)) return h;
        }
    }

    private RankTier DrawTier(SeededRng rng)
    {
        int total = data.Scouting.Tiers.Sum(t => t.Weight);
        int roll = rng.NextInt(total);
        foreach (var t in data.Scouting.Tiers)
        {
            if (roll < t.Weight) return t.Tier;
            roll -= t.Weight;
        }
        return data.Scouting.Tiers[^1].Tier;
    }

    private RankTier TierFor(int rating) =>
        data.Scouting.Tiers.LastOrDefault(t => rating >= (t.StatMin + t.StatMax) / 2)?.Tier ?? data.Scouting.Tiers[0].Tier;
}
