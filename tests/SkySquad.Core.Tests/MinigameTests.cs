using System.Text.Json;
using SkySquad.Core.Data;
using SkySquad.Core.Models;
using SkySquad.Core.Run;
using SkySquad.Core.Sim;

namespace SkySquad.Core.Tests;

/// <summary>Phase 6b OUTPLAY / SKILLSHOT mini-games, and the SMITE DUEL's difficulty scaling.</summary>
public class MinigameTests
{
    private static readonly GameData Data = GameData.LoadEmbedded();
    private readonly RunEngine _engine = new(Data);

    private static string LogJson(MatchResult r) => JsonSerializer.Serialize(r.Events, GameData.JsonOptions);

    /// <summary>The matches a decent bot really plays (any stage), as set up before each match.</summary>
    private List<MatchSetup> RunSetups(int runs, ulong baseSeed)
    {
        var setups = new List<MatchSetup>();
        var bot = new RunBot(_engine);
        for (ulong i = 0; i < (ulong)runs; i++)
            bot.Play(baseSeed + i, BotPolicy.Decent, onMatch: s => setups.Add(s.PendingMatch!));
        return setups;
    }

    private static MatchSetup WithGame(ulong seed, MinigameKind kind, Role ours, Role theirs, int minute = 10, string stage = "nationals") =>
        QuickMatch.Create(Data, seed, Data.Stage(stage)) with
        {
            Minigames = [new ScheduledMinigame(kind, minute, ours, theirs)],
            MinigameDifficulty = MinigameRules.Difficulty(Data.Stage(stage).OpponentRating),
        };

    [Fact]
    public void NeverTwoMatchesInARow_WithoutAMinigame()
    {
        // The guarantee, at stages with mini-games (the early stages have none): a match after a match with no
        // OUTPLAY / SKILLSHOT always schedules one, and every scheduled mini-game is played (the window, run.json
        // minigameLastMinute, closes before almost any match ends).
        int matches = 0, stomps = 0, early = 0;
        var bot = new RunBot(_engine);
        for (ulong seed = 0; seed < 400; seed++)
            bot.Play(50_000 + seed, BotPolicy.Decent, onMatch: s =>
            {
                matches++;
                var stage = _engine.StageOf(s);
                if (stage.MinigameChance <= 0)
                {
                    early++;
                    Assert.Empty(s.PendingMatch!.Minigames);
                }
                else
                {
                    if (s.MatchesWithoutMinigame >= 1) Assert.NotEmpty(s.PendingMatch!.Minigames);
                    Assert.True(s.PendingMatch!.Minigames.Count <= stage.MaxMinigames);
                    // Two in a row without one at mini-game stages only after a stomp that ended before the forced minute.
                    if (s.MatchesWithoutMinigame >= 2 && s.LastMatch!.Setup.Minigames.Count > 0)
                        Assert.True(s.LastMatch.DurationMinutes < s.LastMatch.Setup.Minigames[0].Minute);
                }
                // Every scheduled mini-game is played unless the match already ended (a stomp before its minute).
                if (s.LastMatch is { } prev)
                {
                    int reached = prev.Setup.Minigames.Count(g => g.Minute <= prev.DurationMinutes);
                    Assert.Equal(reached, prev.Events.OfType<MinigamePlayed>().Count());
                    if (reached < prev.Setup.Minigames.Count) stomps++;
                }
            });
        Assert.True(matches > 1000 && early > 400);
        Assert.True(stomps <= matches / 200, $"{stomps} of {matches} matches ended before their mini-game.");
    }

    [Fact]
    public void Schedule_IsDeterministic_AvoidsShotcallMinutes_AndForceGivesOne()
    {
        foreach (var stage in Data.Stages.Stages.Where(s => s.Kind == StageKind.Match))
            for (ulong seed = 0; seed < 300; seed++)
            {
                bool force = seed % 2 == 0;
                var a = MinigameRules.Schedule(seed, stage, Data.Run, Data.Sim, force);
                Assert.Equal(a, MinigameRules.Schedule(seed, stage, Data.Run, Data.Sim, force));
                if (stage.MinigameChance <= 0) Assert.Empty(a);
                else if (force) Assert.NotEmpty(a);
                Assert.True(a.Count <= Math.Max(0, stage.MaxMinigames));
                Assert.All(a, g =>
                {
                    Assert.DoesNotContain(g.Minute, Data.Sim.ShotcallMinutes);
                    Assert.InRange(g.Minute, Data.Run.MinigameFirstMinute, Data.Run.MinigameLastMinute);
                    if (g.Kind == MinigameKind.Outplay) Assert.Equal(g.Ours, g.Theirs); // a lane duel
                });
            }
    }

    [Fact]
    public void LaterStages_GetMoreMinigames()
    {
        double Average(string id) => Enumerable.Range(0, 2000)
            .Average(i => MinigameRules.Schedule((ulong)i, Data.Stage(id), Data.Run, Data.Sim, force: false).Count);
        Assert.Equal(0, Average("open-qualifier"));
        Assert.True(Average("promotion") < Average("nationals"));
        Assert.True(Average("nationals") < Average("gc-final"));
        Assert.True(Average("gc-final") >= 1.4);
    }

    [Fact]
    public void SameInputs_SameLog_AndTheResultChangesTheMatch()
    {
        int differ = 0;
        for (ulong seed = 0; seed < 40; seed++)
        {
            var setup = WithGame(seed, seed % 2 == 0 ? MinigameKind.Outplay : MinigameKind.Skillshot, Role.Mid, Role.Mid);
            var a = MatchSim.Simulate(setup, Data, p => p.GoodOption, null, _ => true);
            var b = MatchSim.Simulate(setup, Data, p => p.GoodOption, null, _ => true);
            Assert.Equal(LogJson(a), LogJson(b));
            var c = MatchSim.Simulate(setup, Data, p => p.GoodOption, null, _ => false);
            if (LogJson(a) != LogJson(c)) differ++;
        }
        Assert.True(differ >= 38, $"Only {differ} of 40 logs changed with the mini-game result.");
    }

    [Fact]
    public void Outplay_TheDuelWinnerGetsTheKill()
    {
        for (ulong seed = 0; seed < 30; seed++)
        {
            var setup = WithGame(seed, MinigameKind.Outplay, Role.Top, Role.Top);
            foreach (bool success in new[] { true, false })
            {
                var r = MatchSim.Simulate(setup, Data, p => p.GoodOption, null, _ => success);
                int i = r.Events.ToList().FindIndex(e => e is MinigamePlayed);
                if (i < 0) continue; // the match ended before minute 10
                var game = (MinigamePlayed)r.Events[i];
                var kill = Assert.IsType<LaneKill>(r.Events[i + 1]);
                Assert.Equal(success, game.Success);
                Assert.Equal(Lane.Top, kill.Lane);
                Assert.Equal(success ? Side.Blue : Side.Red, kill.Side);
                Assert.Equal(success ? setup.Blue[Role.Top].Id : setup.Red[Role.Top].Id, kill.KillerId);
                Assert.Equal(success ? setup.Red[Role.Top].Id : setup.Blue[Role.Top].Id, kill.VictimId);
            }
        }
    }

    [Fact]
    public void Skillshot_HitIsAPickOff_MissTiltsTheCaster()
    {
        var setup = WithGame(3, MinigameKind.Skillshot, Role.Mid, Role.Support);
        var hit = MatchSim.Simulate(setup, Data, p => p.GoodOption, null, _ => true);
        int i = hit.Events.ToList().FindIndex(e => e is MinigamePlayed);
        var kill = Assert.IsType<LaneKill>(hit.Events[i + 1]);
        Assert.Equal(Side.Blue, kill.Side);
        Assert.Equal(setup.Red[Role.Support].Id, kill.VictimId);

        var sim = new MatchSim(setup, Data);
        while (sim.PendingMinigame is null) { sim.Advance(); if (sim.PendingShotcall is { } p) sim.Choose(p.GoodOption); }
        int before = sim.Events.Count;
        double tilt = sim.TiltAt(before - 1, setup.Blue[Role.Mid].Id);
        sim.PlayMinigame(false);
        Assert.Single(sim.Events.Skip(before)); // just the MinigamePlayed: no kill
        Assert.True(sim.TiltAt(sim.Events.Count - 1, setup.Blue[Role.Mid].Id) > tilt);
    }

    [Fact]
    public void MinigamesGetHarder_AgainstBetterOpponents()
    {
        var stages = Data.Stages.Stages.Where(s => s.Kind == StageKind.Match).ToList();
        var d = stages.Select(s => MinigameRules.Difficulty(s.OpponentRating)).ToList();
        Assert.True(d.Zip(d.Skip(1)).All(x => x.First <= x.Second), "Difficulty must not drop along the stage path.");
        Assert.True(d[^1] > d[0] + 0.5);
        double easy = d[0], hard = d[^1];
        var p = Data.Pacing;
        Assert.True(MinigameRules.ComboLength(hard) > MinigameRules.ComboLength(easy));
        Assert.True(MinigameRules.OutplaySeconds(p, hard) < MinigameRules.OutplaySeconds(p, easy));
        Assert.True(MinigameRules.TargetSpeed(hard) > MinigameRules.TargetSpeed(easy));
        Assert.True(MinigameRules.TargetRadius(hard) < MinigameRules.TargetRadius(easy));
        Assert.True(MinigameRules.BotMinigameChance(0.8, hard) < MinigameRules.BotMinigameChance(0.8, easy));

        // In real runs, each match carries its stage's difficulty.
        var bot = new RunBot(_engine);
        for (ulong seed = 0; seed < 30; seed++)
            bot.Play(seed, BotPolicy.Decent, onMatch: s =>
                Assert.Equal(MinigameRules.Difficulty(_engine.StageOf(s).OpponentRating), s.PendingMatch!.MinigameDifficulty, 6));
    }

    [Fact]
    public void Combo_IsQwerOnly_SizedByDifficulty_AndDeterministic()
    {
        foreach (double d in new[] { 0, 0.5, 1.0 })
        {
            var combo = MinigameRules.Combo(42, 0, d);
            Assert.Equal(MinigameRules.ComboLength(d), combo.Length);
            Assert.All(combo, c => Assert.Contains(c, "QWER"));
            Assert.Equal(combo, MinigameRules.Combo(42, 0, d));
        }
        Assert.Equal(3, MinigameRules.ComboLength(0));
        Assert.Equal(6, MinigameRules.ComboLength(1));
    }

    [Fact]
    public void SmiteDuel_GetsHarder_AgainstBetterOpponents_AndMechanicsStillHelp()
    {
        Assert.True(MinigameRules.SmiteSegmentDegrees(0.9, 60) < MinigameRules.SmiteSegmentDegrees(0.5, 60));
        Assert.True(MinigameRules.SmiteSegmentDegrees(0.9, 80) > MinigameRules.SmiteSegmentDegrees(0.9, 60));
        Assert.True(MinigameRules.SmiteNeedleSpeed(0.9) > MinigameRules.SmiteNeedleSpeed(0.5));
        Assert.True(MinigameRules.BotSmiteChance(0.45, 0.9) < MinigameRules.BotSmiteChance(0.45, 0.5));
        Assert.InRange(MinigameRules.SmiteSegmentDegrees(1, 0), 22, 64);
        Assert.InRange(MinigameRules.SmiteSegmentDegrees(0, 100), 22, 64);
    }

    [Fact]
    public void WinningEveryMinigame_GreatlyRaisesTheWinChance()
    {
        // The matches a decent player really faces that schedule a mini-game, played with the bot's calls and smites,
        // once winning every mini-game and once losing every one.
        var setups = RunSetups(600, 80_000).Where(s => s.Minigames.Count > 0).ToList();
        Assert.True(setups.Count > 1000);
        int Wins(bool success) => setups.Count(s =>
            MatchSim.Simulate(s, Data, RunBot.Caller(BotPolicy.Decent, s.Seed), RunBot.Smiter(BotPolicy.Decent, s.Seed, s.MinigameDifficulty), _ => success).BlueWon);
        double gap = 100.0 * (Wins(true) - Wins(false)) / setups.Count;
        Assert.True(gap >= 20, $"All-success vs all-fail gap {gap:F1} points over {setups.Count} matches.");
    }
}
