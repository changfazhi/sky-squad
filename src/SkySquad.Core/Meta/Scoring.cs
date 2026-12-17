using SkySquad.Core.Data;
using SkySquad.Core.Models;
using SkySquad.Core.Sim;

namespace SkySquad.Core.Meta;

/// <summary>One game the squad played: enough to score it.</summary>
public sealed record GameStats(bool Won, int KillDiff, int GoodCalls)
{
    public static GameStats From(MatchResult result, Side us)
    {
        var end = (MatchEnded)result.Events[^1];
        int ours = us == Side.Blue ? end.BlueKills : end.RedKills;
        int theirs = us == Side.Blue ? end.RedKills : end.BlueKills;
        int goodCalls = result.Events.OfType<ShotcallMade>().Count(c => c.Side == us && c.WasGoodCall);
        return new GameStats(result.Winner == us, ours - theirs, goodCalls);
    }
}

/// <summary>A finished series at one stage.</summary>
public sealed record SeriesStats(string StageId, int BestOf, IReadOnlyList<GameStats> Games)
{
    public int Wins => Games.Count(g => g.Won);
    public int Losses => Games.Count(g => !g.Won);
    public bool Won => Wins > BestOf / 2;
}

/// <summary>How a score was built, so the results screen can show each multiplier chip.</summary>
public sealed record SeriesScore(string StageId, int StagePoints, double Multiplier, int StylePoints)
{
    public int Total => (int)(StagePoints * Multiplier) + StylePoints;
}

/// <summary>
/// The scoring rules. Winning further matters most; winning cleanly multiplies it
/// (a 3-0 sweep is worth twice a 3-2 scrape), and kills and good calls add a little on top.
/// </summary>
public sealed class Scoring(GameData data)
{
    private ScoringConfig Cfg => data.Scoring;

    /// <summary>Bo1 = x1.0. Otherwise +sweepStep for every game you could have dropped but didn't.</summary>
    public double MarginMultiplier(int bestOf, int losses)
    {
        int allowedLosses = bestOf / 2;
        return 1.0 + Cfg.SweepStep * Math.Max(0, allowedLosses - losses);
    }

    public SeriesScore Score(SeriesStats series)
    {
        var stage = data.Stage(series.StageId);
        // Style points come from won games only, but count even if the series was lost: every run earns something.
        int style = series.Games.Where(g => g.Won).Sum(g => Math.Max(0, g.KillDiff) * Cfg.KillDiffPoints)
                    + series.Games.Sum(g => g.GoodCalls * Cfg.GoodCallPoints);
        return series.Won
            ? new SeriesScore(series.StageId, stage.Points, MarginMultiplier(series.BestOf, series.Losses), style)
            : new SeriesScore(series.StageId, 0, 1.0, style);
    }

    public int RunScore(IEnumerable<SeriesStats> series, bool wonTrophy) =>
        series.Sum(s => Score(s).Total) + (wonTrophy ? Cfg.TrophyBonus : 0);
}
