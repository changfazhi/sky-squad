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
public sealed record SeriesStats(string StageId, int BestOf, IReadOnlyList<GameStats> Games, bool Tweeted = false)
{
    public int Wins => Games.Count(g => g.Won);
    public int Losses => Games.Count(g => !g.Won);
    public bool Won => Wins > BestOf / 2;
}

/// <summary>How a score was built, so the results screen can show each multiplier chip.</summary>
/// <summary>How a score was built, so the results screen can show each multiplier chip. <see cref="TweetMultiplier"/> applies to the whole series score.</summary>
public sealed record SeriesScore(string StageId, int StagePoints, double Multiplier, int KillPoints, int CallPoints, double TweetMultiplier = 1.0)
{
    public int StylePoints => KillPoints + CallPoints;
    public int Total => (int)(((int)(StagePoints * Multiplier) + StylePoints) * TweetMultiplier);
}

/// <summary>One stacking chip on the results screen, e.g. ("SWEEP", "x2.0").</summary>
public sealed record ScoreChip(string Label, string Value);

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
        // Kill points come from won games only; call points count even if the series was lost: every run earns something.
        int kills = series.Games.Where(g => g.Won).Sum(g => Math.Max(0, g.KillDiff) * Cfg.KillDiffPoints);
        int calls = series.Games.Sum(g => g.GoodCalls * Cfg.GoodCallPoints);
        // The trash-talk tweet: a won series you tweeted about is worth more. (Losing it costs tilt instead, see RunEngine.)
        double tweet = series.Won && series.Tweeted ? Cfg.TweetMultiplier : 1.0;
        return series.Won
            ? new SeriesScore(series.StageId, stage.Points, MarginMultiplier(series.BestOf, series.Losses), kills, calls, tweet)
            : new SeriesScore(series.StageId, 0, 1.0, kills, calls);
    }

    /// <summary>The results screen's score chips for one series, in the order they stack.</summary>
    public IReadOnlyList<ScoreChip> Chips(SeriesStats series)
    {
        var score = Score(series);
        var chips = new List<ScoreChip>();
        if (series.Won) chips.Add(new ScoreChip("STAGE WIN", $"+{score.StagePoints}"));
        if (score.Multiplier > 1.0)
            chips.Add(new ScoreChip(series.Losses == 0 ? "SWEEP" : "CLEAN SERIES",
                "x" + score.Multiplier.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture)));
        if (score.KillPoints > 0) chips.Add(new ScoreChip("KILL DIFF", $"+{score.KillPoints}"));
        if (score.CallPoints > 0) chips.Add(new ScoreChip("BIG BRAIN CALLS", $"+{score.CallPoints}"));
        if (score.TweetMultiplier > 1.0)
            chips.Add(new ScoreChip("CLAPPED AS PROMISED", "x" + score.TweetMultiplier.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture)));
        return chips;
    }

    public int RunScore(IEnumerable<SeriesStats> series, bool wonTrophy) =>
        series.Sum(s => Score(s).Total) + (wonTrophy ? Cfg.TrophyBonus : 0);
}
