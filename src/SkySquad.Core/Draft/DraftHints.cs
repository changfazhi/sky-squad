using SkySquad.Core.Data;
using SkySquad.Core.Models;

namespace SkySquad.Core.Draft;

/// <summary>How a hero lines up, for the draft screen. Read-only: it shows the sim's own counter and synergy numbers.</summary>
public enum HintVerdict { Neutral, Counter, Risky }

/// <summary>
/// One hero's draft hint. <see cref="StrongVs"/>/<see cref="WeakVs"/>: classes it clearly beats or loses to (the counter
/// matrix, |value| ≥ <see cref="DraftHints.ClearEdge"/>). <see cref="Edge"/>: its counter total against the enemy heroes
/// already picked, the same number the draft AI and the team-fight maths use. <see cref="Synergy"/>: a class synergy it
/// completes with your picks. <see cref="Best"/>: the top-scoring legal pick right now.
/// </summary>
public sealed record HeroHint(
    Hero Hero,
    IReadOnlyList<HeroClass> StrongVs,
    IReadOnlyList<HeroClass> WeakVs,
    int Edge,
    string? Synergy,
    HintVerdict Verdict,
    bool Best);

public static class DraftHints
{
    /// <summary>A counter value at least this big is shown as "strong vs" / "weak vs".</summary>
    public const int ClearEdge = 3;

    public static IReadOnlyList<HeroHint> For(GameData data, IReadOnlyList<Hero> legal, IReadOnlyList<Hero> allies, IReadOnlyList<Hero> enemies)
    {
        var classes = Enum.GetValues<HeroClass>();
        var ai = new DraftAi(data);
        var scores = legal.Select(h => ai.Score(h, allies, enemies)).ToList();
        double top = scores.Count > 0 ? scores.Max() : 0;
        // Only call something "best" when it actually stands out (not on an empty board where everything scores 0).
        bool anyEdge = scores.Any(s => Math.Abs(s) > 1e-9);
        var hints = new List<HeroHint>();
        for (int i = 0; i < legal.Count; i++)
        {
            var hero = legal[i];
            var strong = classes.Where(c => c != hero.Class && data.Matchups.Counter(hero.Class, c) >= ClearEdge).ToList();
            var weak = classes.Where(c => c != hero.Class && data.Matchups.Counter(hero.Class, c) <= -ClearEdge).ToList();
            int edge = enemies.Sum(e => data.Matchups.Counter(hero.Class, e.Class));
            string? synergy = data.Matchups.Synergies
                .Where(s => allies.Any(a => (a.Class == s.A && hero.Class == s.B) || (a.Class == s.B && hero.Class == s.A)))
                .OrderByDescending(s => s.Bonus).Select(s => s.Name).FirstOrDefault();
            var verdict = edge >= ClearEdge ? HintVerdict.Counter : edge <= -ClearEdge ? HintVerdict.Risky : HintVerdict.Neutral;
            hints.Add(new HeroHint(hero, strong, weak, edge, synergy, verdict, anyEdge && Math.Abs(scores[i] - top) < 1e-9));
        }
        return hints;
    }
}
