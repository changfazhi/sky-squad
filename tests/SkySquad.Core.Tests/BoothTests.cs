using SkySquad.Core.Data;
using SkySquad.Core.Meta;
using SkySquad.Core.Run;
using SkySquad.Core.Sim;

namespace SkySquad.Core.Tests;

/// <summary>Phase 6: the hook screens' Core logic (near-miss, next unlock, today's rank) and booth hardening (saves, soak).</summary>
public class BoothTests
{
    private static readonly GameData Data = GameData.LoadEmbedded();
    private readonly RunEngine _engine = new(Data);

    private IEnumerable<RunState> Runs(int count, BotPolicy policy, ulong from = 1)
    {
        var bot = new RunBot(_engine);
        for (ulong s = from; s < from + (ulong)count; s++) yield return bot.Play(s, policy).Final;
    }

    // ------------------------------------------------------------------ near-miss

    [Fact]
    public void Replay_WithTheOriginalCalls_ReproducesTheLoss()
    {
        // The near-miss line rests on this: replaying a match with the same calls gives the same result.
        foreach (var run in Runs(60, BotPolicy.Decent).Where(r => r.Status == RunStatus.Eliminated))
        {
            var lost = run.LastMatch!;
            var calls = lost.Events.OfType<ShotcallMade>().ToDictionary(c => c.Index, c => c.Choice);
            var smites = lost.Events.OfType<SmiteDuel>().ToDictionary(d => d.Index, d => d.Hit);
            var games = lost.Events.OfType<MinigamePlayed>().ToDictionary(g => g.Index, g => g.Success);
            var replay = MatchSim.Simulate(lost.Setup, Data, p => calls[p.Index], p => smites.GetValueOrDefault(p.Index), g => games.GetValueOrDefault(g.Index));
            Assert.False(replay.BlueWon);
            Assert.Equal(lost.Events.Count, replay.Events.Count);
        }
    }

    [Fact]
    public void NearMiss_IsOnlyShownWhenTrue()
    {
        int shown = 0;
        foreach (var run in Runs(300, BotPolicy.Decent))
        {
            var line = NearMiss.Of(_engine, run);
            if (run.Status != RunStatus.Eliminated) Assert.Null(line);
            if (line is null) continue;
            shown++;
            var lost = run.LastMatch!;
            var bad = lost.Events.OfType<ShotcallMade>().Where(c => !c.WasGoodCall && !c.Auto).ToList();
            Assert.NotEmpty(bad);
            Assert.InRange(line.CallsShort, 1, bad.Count);
            if (line.CallsShort == bad.Count)
            {
                // Every bad call flipped, the good ones kept (a prompt the original never reached times out): Cloud9 must win.
                var calls = lost.Events.OfType<ShotcallMade>().ToDictionary(c => c.Index, c => c.Choice);
                var smites = lost.Events.OfType<SmiteDuel>().ToDictionary(d => d.Index, d => d.Hit);
                var games = lost.Events.OfType<MinigamePlayed>().ToDictionary(g => g.Index, g => g.Success);
                var flipped = MatchSim.Simulate(lost.Setup, Data, p =>
                    bad.Any(b => b.Index == p.Index) ? p.GoodOption : calls.TryGetValue(p.Index, out var c) ? c : p.TimeoutOption,
                    p => smites.GetValueOrDefault(p.Index),
                    g => games.GetValueOrDefault(g.Index));
                Assert.True(flipped.BlueWon);
            }
            Assert.Contains("good call", line.Text);
        }
        Assert.InRange(shown, 1, 299); // it happens, but not on every loss
    }

    [Fact]
    public void NearMiss_NeverBlamesAPlayerWhoMadeEveryCallRight()
    {
        foreach (var run in Runs(120, BotPolicy.Good))
            Assert.Null(NearMiss.Of(_engine, run));
    }

    [Fact]
    public void NearMiss_NamesTheNextStage()
    {
        var hit = Runs(400, BotPolicy.Decent).Select(r => (Run: r, Line: NearMiss.Of(_engine, r))).First(x => x.Line is not null);
        int next = hit.Run.StageIndex + 1;
        string expected = next >= _engine.Stages.Count ? "the trophy" : $"the {_engine.Stages[next].Name}";
        Assert.Equal(expected, hit.Line!.Prize);
    }

    // ------------------------------------------------------------------ next unlock and today's board

    [Fact]
    public void NextUnlock_CountsDownToTheNextTitle()
    {
        var profiles = new OrgProfiles(Data);
        var steps = Data.Scoring.OrgLevelXp;
        var next = profiles.NextUnlock(steps[0] - 10);
        Assert.Equal(2, next.Level);
        Assert.Equal(Data.Scoring.OrgLevelTitles[1], next.Title);
        Assert.Equal(10, next.XpToGo);
        Assert.Equal(1, next.RunsAway);

        var later = profiles.NextUnlock(steps[0]);
        Assert.Equal(3, later.Level);
        Assert.Equal(steps[1], later.XpToGo);
        Assert.True(later.RunsAway * Data.Scoring.MinXpPerRun >= later.XpToGo);
    }

    [Fact]
    public void NextUnlock_PastTheLastTitle_KeepsTheLastTitle()
    {
        var profiles = new OrgProfiles(Data);
        var next = profiles.NextUnlock(1_000_000);
        Assert.Equal(Data.Scoring.OrgLevelTitles[^1], next.Title);
        Assert.True(next.XpToGo > 0);
    }

    [Fact]
    public void RankOnDay_OnlyCountsThatDay()
    {
        var day1 = new DateTime(2027, 1, 2, 10, 0, 0, DateTimeKind.Utc);
        var day2 = day1.AddDays(1);
        var board = new Leaderboard();
        board.Add(Entry("OLDPRO", 9000, day1));
        board.Add(Entry("EARLY", 500, day2));
        var p = board.Add(Entry("LATE", 1200, day2.AddHours(3)));
        Assert.Equal(2, p.Rank); // all-time: behind OLDPRO
        Assert.Equal((1, 2), board.RankOnDay(p.Entry));
    }

    // ------------------------------------------------------------------ saves

    [Fact]
    public void DamagedLeaderboard_IsSetAside_NotACrash()
    {
        string dir = TempDir();
        string path = Path.Combine(dir, "leaderboard.json");
        File.WriteAllText(path, "{ this is not json");
        var board = Leaderboard.Load(path);
        Assert.Empty(board.Entries);
        Assert.Single(Directory.GetFiles(dir, "leaderboard.json.corrupt-*"));
        board.Add(Entry("AFTER", 100, DateTime.UtcNow));
        Assert.Single(Leaderboard.Load(path).Entries);
    }

    [Fact]
    public void DamagedProfiles_AreSetAside_NotACrash()
    {
        string dir = TempDir();
        string path = Path.Combine(dir, "profiles.json");
        File.WriteAllText(path, "[{\"name\": 5}");
        var profiles = OrgProfiles.Load(Data, path);
        Assert.True(profiles.IsNew("ANYONE"));
        Assert.Single(Directory.GetFiles(dir, "profiles.json.corrupt-*"));
    }

    [Fact]
    public void CrashBetweenWriteAndSwap_KeepsTheNewSave()
    {
        // Alt-F4 after the temp file was written but before it replaced the real one.
        string dir = TempDir();
        string path = Path.Combine(dir, "leaderboard.json");
        var board = new Leaderboard(path: path);
        board.Add(Entry("SAVED", 700, DateTime.UtcNow));
        File.Move(path, path + ".tmp");
        var loaded = Leaderboard.Load(path);
        Assert.Equal("SAVED", Assert.Single(loaded.Entries).Name);
    }

    /// <summary>The booth soak: 50 back-to-back runs (mixed players) through file-backed saves, reloaded after each run.</summary>
    [Fact]
    public void Soak_FiftyRunsBackToBack()
    {
        string dir = TempDir();
        string boardPath = Path.Combine(dir, "leaderboard.json"), profilePath = Path.Combine(dir, "profiles.json");
        var bot = new RunBot(_engine);
        BotPolicy[] policies = [BotPolicy.Decent, BotPolicy.Good, BotPolicy.Timeout];
        string[] names = ["SNEAKYFAN", "ORBIT", "C9 4LIFE", "QUEUE"];
        for (int i = 0; i < 50; i++)
        {
            // A fresh process per run (as after an Alt-F4 restart): load, play, save.
            var board = Leaderboard.Load(boardPath);
            var profiles = OrgProfiles.Load(Data, profilePath);
            string name = names[i % names.Length];
            var (final, _) = bot.Play(9000 + (ulong)i, policies[i % policies.Length], name);
            Assert.True(final.IsOver);
            final = RunEngine.WithRunSeconds(final, 120 + i);
            var entry = _engine.ToLeaderboardEntry(final, DateTime.UtcNow);
            var placement = board.Add(entry);
            profiles.RecordRun(name, entry.Score, final.Unlocks);
            Assert.InRange(placement.Rank, 1, i + 1);
            _ = NearMiss.Of(_engine, final);
            _ = profiles.NextUnlock(profiles.Get(name).Xp);
        }
        Assert.Equal(50, Leaderboard.Load(boardPath).Entries.Count);
        var reloaded = OrgProfiles.Load(Data, profilePath);
        Assert.Equal(50, names.Sum(n => reloaded.Get(n).Runs));
        Assert.Empty(Directory.GetFiles(dir, "*.tmp"));
        Assert.Empty(Directory.GetFiles(dir, "*.corrupt-*"));
    }

    [Fact]
    public void AttractPacing_IsLoaded()
    {
        Assert.True(Data.Pacing.AttractIdleSeconds >= 10);
        Assert.True(Data.Pacing.AttractTitleSeconds > 0);
        Assert.True(Data.Pacing.UsernameIdleSeconds >= 10);
    }

    private static LeaderboardEntry Entry(string name, int score, DateTime at) =>
        new(name, score, "circuit", "Challengers Circuit", false, 150, at);

    private static string TempDir()
    {
        string dir = Path.Combine(Path.GetTempPath(), "skysquad-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        return dir;
    }
}
