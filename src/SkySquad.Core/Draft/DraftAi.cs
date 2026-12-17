using SkySquad.Core.Data;
using SkySquad.Core.Models;
using SkySquad.Core.Random;

namespace SkySquad.Core.Draft;

/// <summary>
/// A simple drafting AI. Scores each legal hero by counters against enemy picks and synergy with
/// its own picks; <c>skill</c> (0..1) is the chance it takes the best-scored hero instead of a random legal one.
/// The run's player-facing draft (<c>RunEngine</c>) reuses <see cref="Pick"/>, <see cref="Score"/> and <see cref="Legal"/>.
/// </summary>
public sealed class DraftAi(GameData data)
{
    /// <summary>Snake order: B, R, R, B, B, R, R, B, B, R.</summary>
    public static readonly IReadOnlyList<Side> PickOrder =
        [Side.Blue, Side.Red, Side.Red, Side.Blue, Side.Blue, Side.Red, Side.Red, Side.Blue, Side.Blue, Side.Red];

    public (TeamComp Blue, TeamComp Red) DraftBoth(SeededRng rng, double blueSkill, double redSkill, IReadOnlySet<string>? locked = null)
    {
        var picks = new Dictionary<Side, Dictionary<Role, Hero>> { [Side.Blue] = new(), [Side.Red] = new() };
        var taken = new HashSet<string>(locked ?? new HashSet<string>());

        foreach (var side in PickOrder)
        {
            var mine = picks[side];
            var role = Roles.All.First(r => !mine.ContainsKey(r));
            double skill = side == Side.Blue ? blueSkill : redSkill;
            var hero = Pick(rng, role, mine.Values.ToList(), picks[side.Opponent()].Values.ToList(), taken, skill);
            mine[role] = hero;
            taken.Add(hero.Id);
        }
        return (new TeamComp(picks[Side.Blue]), new TeamComp(picks[Side.Red]));
    }

    public Hero Pick(SeededRng rng, Role role, IReadOnlyList<Hero> allies, IReadOnlyList<Hero> enemies, IReadOnlySet<string> taken, double skill)
    {
        var options = Legal(role, taken);
        if (rng.Chance(skill))
            return options.OrderByDescending(h => Score(h, allies, enemies)).ThenBy(h => h.Id, StringComparer.Ordinal).First();
        return rng.Pick(options);
    }

    /// <summary>Heroes for this role that aren't taken; if none, any free hero (flex pick) so a draft can never dead-end.</summary>
    public IReadOnlyList<Hero> Legal(Role role, IReadOnlySet<string> taken)
    {
        var free = data.Heroes.Where(h => !taken.Contains(h.Id)).ToList();
        var forRole = free.Where(h => h.Roles.Contains(role)).ToList();
        if (forRole.Count > 0) return forRole;
        if (free.Count > 0) return free;
        throw new InvalidOperationException("Hero pool exhausted (too many locked heroes for a full draft).");
    }

    public double Score(Hero hero, IReadOnlyList<Hero> allies, IReadOnlyList<Hero> enemies)
    {
        double score = enemies.Sum(e => data.Matchups.Counter(hero.Class, e.Class));
        foreach (var s in data.Matchups.Synergies)
            if (allies.Any(a => (a.Class == s.A && hero.Class == s.B) || (a.Class == s.B && hero.Class == s.A)))
                score += s.Bonus;
        return score;
    }
}
