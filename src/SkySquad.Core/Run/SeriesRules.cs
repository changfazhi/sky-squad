using SkySquad.Core.Data;
using SkySquad.Core.Meta;
using SkySquad.Core.Models;
using SkySquad.Core.Random;
using SkySquad.Core.Sim;

namespace SkySquad.Core.Run;

/// <summary>Series maths: turning one match into a series score, and finding a game's MVP for the fearless lock.</summary>
public static class SeriesRules
{
    /// <summary>
    /// The games of a series that was played as one match. The match winner always wins the series; a bigger kill
    /// margin makes a sweep more likely. The real match is the first game; the others are placeholders (no style points).
    /// </summary>
    public static IReadOnlyList<GameStats> Derive(MatchResult match, int bestOf, ulong seed, SeriesDerivationConfig cfg, Side us = Side.Blue)
    {
        var real = GameStats.From(match, us);
        int needed = bestOf / 2 + 1;
        var end = (MatchEnded)match.Events[^1];
        int winnerKills = match.Winner == Side.Blue ? end.BlueKills : end.RedKills;
        int loserKills = match.Winner == Side.Blue ? end.RedKills : end.BlueKills;
        int margin = Math.Max(0, winnerKills - loserKills);
        double keepGoing = Math.Clamp(cfg.SweepBase + cfg.SweepPerKill * margin, cfg.SweepMin, cfg.SweepMax);

        // Each game the winner could have dropped: it either takes it too, or the loser steals one.
        var rng = new SeededRng(seed);
        int loserWins = 0;
        while (loserWins < needed - 1 && !rng.Chance(keepGoing)) loserWins++;

        var games = new List<GameStats> { real };
        // Losing side's games first, winning side's last, so the series is only decided by the final game.
        bool weWon = real.Won;
        for (int i = 0; i < loserWins; i++) games.Add(new GameStats(!weWon, 0, 0));
        for (int i = 1; i < needed; i++) games.Add(new GameStats(weWon, 0, 0));
        return games;
    }

    /// <summary>
    /// Your standout player in a game: most team-fight MVPs, then most lane kills, then role order (Top first).
    /// </summary>
    public static Player Mvp(MatchResult match, Side side = Side.Blue)
    {
        var team = match.Setup.TeamOf(side);
        var fights = match.Events.OfType<TeamFight>().ToList();
        var kills = match.Events.OfType<LaneKill>().ToList();
        return team.Players
            .OrderByDescending(p => fights.Count(f => f.MvpId == p.Id))
            .ThenByDescending(p => kills.Count(k => k.KillerId == p.Id))
            .ThenBy(p => (int)p.Role)
            .First();
    }

    /// <summary>The hero <see cref="Mvp"/> played: the one the fearless rule locks.</summary>
    public static Hero MvpHero(MatchResult match, Side side = Side.Blue) =>
        match.Setup.CompOf(side)[Mvp(match, side).Role];
}
