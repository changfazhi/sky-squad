using SkySquad.Core.Data;
using SkySquad.Core.Meta;

namespace SkySquad.Core.Tests;

public class ScoringTests
{
    private static readonly GameData Data = GameData.LoadEmbedded();
    private readonly Scoring _scoring = new(Data);

    [Theory]
    [InlineData(1, 0, 1.0)]
    [InlineData(3, 0, 1.5)]
    [InlineData(3, 1, 1.0)]
    [InlineData(5, 0, 2.0)]
    [InlineData(5, 1, 1.5)]
    [InlineData(5, 2, 1.0)]
    public void MarginMultiplier_RewardsCleanSeries(int bestOf, int losses, double expected) =>
        Assert.Equal(expected, _scoring.MarginMultiplier(bestOf, losses));

    [Fact]
    public void Sweep_BeatsScrape_InTheSameStage()
    {
        var sweep = Series("gc-final", 5, W, W, W);
        var scrape = Series("gc-final", 5, W, L, W, L, W);
        Assert.True(_scoring.Score(sweep).Total > _scoring.Score(scrape).Total);
        Assert.Equal(2.0, _scoring.Score(sweep).Multiplier);
    }

    [Fact]
    public void GoingFurther_BeatsStylePoints()
    {
        // A scrappy run that reaches the Semifinal should outscore a flashy run that ends at Nationals.
        var flashy = new[] { Series("open-qualifier", 1, Big), Series("circuit", 1, Big), Series("promotion", 1, Big), Series("nationals", 3, L, L) };
        var scrappy = new[] { Series("open-qualifier", 1, W), Series("circuit", 1, W), Series("promotion", 1, W), Series("nationals", 3, W, L, W), Series("gc-qualifiers", 3, W, L, W) };
        Assert.True(_scoring.RunScore(scrappy, false) > _scoring.RunScore(flashy, false));
    }

    [Fact]
    public void LostSeries_StillEarnsStylePoints()
    {
        var lost = _scoring.Score(Series("nationals", 3, Big, L, L));
        Assert.Equal(0, lost.StagePoints);
        Assert.True(lost.Total > 0);
    }

    [Fact]
    public void Chips_ExplainTheScore()
    {
        var chips = _scoring.Chips(Series("gc-final", 5, W, W, W));
        Assert.Equal(["STAGE WIN", "SWEEP", "KILL DIFF", "BIG BRAIN CALLS"], chips.Select(c => c.Label));
        Assert.Equal("x2.0", chips[1].Value);
        Assert.Equal($"+{3 * 3 * Data.Scoring.KillDiffPoints}", chips[2].Value);

        Assert.Equal("CLEAN SERIES", _scoring.Chips(Series("gc-final", 5, W, L, W, W))[1].Label);
        Assert.Empty(_scoring.Chips(Series("open-qualifier", 1, L)));
        var score = _scoring.Score(Series("nationals", 3, Big, W));
        Assert.Equal(score.KillPoints + score.CallPoints, score.StylePoints);
    }

    private static readonly GameStats W = new(true, 3, 1);
    private static readonly GameStats L = new(false, -3, 0);
    private static readonly GameStats Big = new(true, 15, 2);

    private static SeriesStats Series(string stage, int bestOf, params GameStats[] games) => new(stage, bestOf, games);
}

public class LeaderboardTests
{
    private static LeaderboardEntry E(string name, int score, double seconds = 180, int minute = 0) =>
        new(name, score, "nationals", "National Finals", false, seconds, new DateTime(2027, 3, 18, 10, minute, 0, DateTimeKind.Utc));

    [Fact]
    public void Preview_ShowsThePlacement_WithoutAddingTheRun()
    {
        var board = new Leaderboard(Enumerable.Range(1, 10).Select(i => E($"P{i}", i * 100)));
        var p = board.Preview(E("ME", 550));
        Assert.Equal(6, p.Rank);
        Assert.Equal(51, p.PointsToNext);
        Assert.Equal(10, board.Entries.Count);
    }

    [Fact]
    public void Ranks_ByScoreThenFasterRun()
    {
        var board = new Leaderboard([E("A", 100), E("B", 300), E("C", 200, seconds: 150)]);
        board.Add(E("D", 200, seconds: 170));
        Assert.Equal(["B", "C", "D", "A"], board.Entries.Select(e => e.Name));
    }

    [Fact]
    public void Placement_GivesTheSoCloseNumbers()
    {
        var board = new Leaderboard(Enumerable.Range(1, 10).Select(i => E($"P{i}", i * 100)));
        var p = board.Add(E("ME", 550));

        Assert.Equal(6, p.Rank);            // 1000..600 are above
        Assert.Equal(11, p.Total);
        Assert.Equal(0.5, p.PercentBeaten); // beat 5 of the other 10
        Assert.Equal("P6", p.NextUp!.Name);
        Assert.Equal(51, p.PointsToNext);
        Assert.Equal(5, p.Neighbourhood.Count);
        Assert.Contains(p.Neighbourhood, e => e.Name == "ME");
    }

    [Fact]
    public void Clear_EmptiesTheBoard_AndSavesIt()
    {
        string path = Path.Combine(Path.GetTempPath(), $"skysquad-board-{Guid.NewGuid():N}.json");
        try
        {
            var board = Leaderboard.Load(path);
            board.Add(E("A", 100));
            board.Add(E("B", 200));
            board.Clear();
            Assert.Empty(board.Entries);
            Assert.Empty(Leaderboard.Load(path).Entries);
            Assert.Equal(1, board.Add(E("C", 50)).Rank);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void FirstEverRun_IsRankOne()
    {
        var p = new Leaderboard().Add(E("ME", 10));
        Assert.Equal(1, p.Rank);
        Assert.Null(p.NextUp);
        Assert.Equal(1.0, p.PercentBeaten);
    }

    [Fact]
    public void SavesAndReloads()
    {
        string path = Path.Combine(Path.GetTempPath(), $"skysquad-lb-{Guid.NewGuid():N}.json");
        try
        {
            Leaderboard.Load(path).Add(E("A", 100));
            Leaderboard.Load(path).Add(E("B", 200));
            Assert.Equal(["B", "A"], Leaderboard.Load(path).Entries.Select(e => e.Name));
        }
        finally { File.Delete(path); }
    }
}

public class OrgProfileTests
{
    private static readonly GameData Data = GameData.LoadEmbedded();

    [Fact]
    public void NewName_StartsWithWelcomeHeadStart()
    {
        var profiles = new OrgProfiles(Data);
        var level = profiles.LevelOf(profiles.Get("NEWBIE").Xp);
        Assert.Equal(1, level.Level);
        Assert.InRange(level.Progress, 0.1, 0.5);
    }

    [Fact]
    public void EveryRun_EarnsXp_EvenAZeroScore()
    {
        var gain = new OrgProfiles(Data).RecordRun("ME", 0);
        Assert.Equal(Data.Scoring.MinXpPerRun, gain.XpGained);
    }

    [Fact]
    public void FirstRun_UsuallyLevelsUp()
    {
        // With the head start, a modest first run should hit the first level-up: the hook to queue again.
        var gain = new OrgProfiles(Data).RecordRun("ME", 900);
        Assert.True(gain.LeveledUp);
    }

    [Fact]
    public void Names_AreCaseInsensitive()
    {
        var profiles = new OrgProfiles(Data);
        profiles.RecordRun("Sky", 500);
        profiles.RecordRun("SKY", 500);
        Assert.Equal(2, profiles.Get("sky").Runs);
    }
}

public class PlayerNameTests
{
    [Theory]
    [InlineData("  Fa  Zhi ", "Fa Zhi")]
    [InlineData("c9_fan-01", "c9_fan-01")]
    public void Accepts_AndTidies(string raw, string expected)
    {
        Assert.True(PlayerName.TryNormalize(raw, out var name, out _));
        Assert.Equal(expected, name);
    }

    [Theory]
    [InlineData("")]
    [InlineData("ThisNameIsWayTooLong")]
    [InlineData("<script>")]
    [InlineData("sh1t lord")]
    [InlineData("F.U.C.K")]
    public void Rejects(string raw) => Assert.False(PlayerName.TryNormalize(raw, out _, out _));

    [Theory]
    [InlineData("PENIS")]
    [InlineData("P3N1S")]
    [InlineData("big boobs")]
    [InlineData("HORNY_GUY")]
    public void Rejects_BoothUnsafeNames(string raw) => Assert.False(PlayerName.TryNormalize(raw, out _, out _));

    [Theory]
    [InlineData("SKYSQUAD")]
    [InlineData("CUMULUS")]
    [InlineData("ARSENAL FAN")]
    [InlineData("SPICEY")]
    [InlineData("PENNY")]
    public void Accepts_NamesThatOnlyLookClose(string raw) => Assert.True(PlayerName.TryNormalize(raw, out _, out _));
}
