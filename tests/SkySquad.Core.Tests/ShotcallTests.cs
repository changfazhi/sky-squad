using SkySquad.Core.Data;
using SkySquad.Core.Generation;
using SkySquad.Core.Draft;
using SkySquad.Core.Models;
using SkySquad.Core.Random;
using SkySquad.Core.Run;
using SkySquad.Core.Sim;

namespace SkySquad.Core.Tests;

/// <summary>Phase 4 shotcall depth: the prompt shows the read, and good calls clearly beat bad ones.</summary>
public class ShotcallTests
{
    private static readonly GameData Data = GameData.LoadEmbedded();

    private static ShotcallOption Bad(ShotcallPrompt p) => p.GoodOption == ShotcallOption.A ? ShotcallOption.B : ShotcallOption.A;

    [Fact]
    public void CompCurve_IsTheAverageOfTheHeroesCurves()
    {
        TeamComp Comp(params string[] ids) => new(Roles.All.Zip(ids).ToDictionary(x => x.First, x => Data.Hero(x.Second)));
        Assert.Equal(PowerCurve.Late, CompCurves.Of(Comp("ironveil", "duskmaul", "frostlace", "skyhook", "petalwind")));
        Assert.Equal(PowerCurve.Early, CompCurves.Of(Comp("rustfang", "nightquill", "stormglass", "quickbolt", "halcyon")));
        Assert.Equal(PowerCurve.Mid, CompCurves.Of(Comp("granitehorn", "duskmaul", "emberwright", "longshot", "halcyon")));
    }

    [Fact]
    public void Prompt_ShowsTheRead()
    {
        int prompts = 0;
        for (ulong seed = 0; seed < 100; seed++)
        {
            // The Grand Final: 3 calls a match, so every call minute is covered.
            var setup = QuickMatch.Create(Data, seed, Data.Stage("gc-final"));
            MatchSim.Simulate(setup, Data, p =>
            {
                prompts++;
                Assert.Equal(CompCurves.Of(setup.BlueComp), p.OurCurve);
                Assert.Equal(CompCurves.Of(setup.RedComp), p.TheirCurve);
                Assert.Contains(CompCurves.Label(p.OurCurve), p.Read);
                Assert.Contains("Gold", p.Read);
                if (p.Objective is { } o) Assert.Contains($"{o} is up", p.Read);
                else Assert.NotNull(p.NextObjective);
                Assert.False(string.IsNullOrWhiteSpace(p.Hint));
                return p.GoodOption;
            });
        }
        Assert.True(prompts > 200);
    }

    [Fact]
    public void GoodCalls_BeatBadCalls_ByAtLeast12Points_InEvenMatches()
    {
        int good = 0, bad = 0;
        const int n = 600;
        for (int i = 0; i < n; i++)
        {
            var setup = EvenSetup((ulong)i, 62, 62) with { Shotcalls = 1 };
            if (MatchSim.Simulate(setup, Data, p => p.GoodOption).BlueWon) good++;
            if (MatchSim.Simulate(setup, Data, Bad).BlueWon) bad++;
        }
        Assert.True((good - bad) * 100.0 / n >= 12, $"One call: good {good}, bad {bad} of {n}.");
    }

    [Fact]
    public void GoodCalls_BeatBadCalls_ByAtLeast12Points_InRealRuns_FromPromotionOn()
    {
        // The matches a decent player really faces from the Promotion Match on (card-boosted squads, carried tilt),
        // replayed with good and with bad calls. Same measurement as the balance runner's in-run table.
        int promo = StageIndexOf("promotion");
        var setups = new List<(int Stage, MatchSetup Setup)>();
        var bot = new RunBot(new RunEngine(Data));
        for (ulong seed = 0; seed < 1500; seed++)
            bot.Play(70_000 + seed, BotPolicy.Decent, onMatch: s =>
            {
                if (s.StageIndex >= promo) setups.Add((s.StageIndex, s.PendingMatch! with { AutoGoodCalls = false }));
            });

        double Gap(IReadOnlyCollection<MatchSetup> list) =>
            100.0 * (list.Count(s => MatchSim.Simulate(s, Data, p => p.GoodOption).BlueWon) - list.Count(s => MatchSim.Simulate(s, Data, Bad).BlueWon)) / list.Count;

        var atPromotion = setups.Where(x => x.Stage == promo).Select(x => x.Setup).ToList();
        var later = setups.Where(x => x.Stage > promo).Select(x => x.Setup).ToList();
        Assert.True(atPromotion.Count > 300 && later.Count > 300);
        Assert.True(Gap(atPromotion) >= 12, $"Promotion gap {Gap(atPromotion):F1}");
        Assert.True(Gap(later) >= 12, $"Later stages gap {Gap(later):F1}");
    }

    [Fact]
    public void GoodCall_GivesMomentum_ThatOutlastsTheCall()
    {
        // Same match, same choice except the call: a good call leaves the squad stronger for the rest of the game,
        // so it wins more fights after the call minute than the bad call does.
        int goodFights = 0, badFights = 0;
        for (ulong seed = 0; seed < 300; seed++)
        {
            var setup = EvenSetup(seed, 60, 60);
            int After(Func<ShotcallPrompt, ShotcallOption> chooser)
            {
                var r = MatchSim.Simulate(setup, Data, chooser);
                int callMinute = r.Events.OfType<ShotcallMade>().FirstOrDefault()?.Minute ?? int.MaxValue;
                return r.Events.OfType<TeamFight>().Count(f => f.Minute > callMinute && f.Winner == Side.Blue);
            }
            goodFights += After(p => p.GoodOption);
            badFights += After(Bad);
        }
        Assert.True(goodFights > badFights * 1.2, $"Fights won after the call: good {goodFights}, bad {badFights}.");
    }

    private static int StageIndexOf(string id) => Data.Stages.Stages.ToList().FindIndex(s => s.Id == id);

    private static MatchSetup EvenSetup(ulong seed, int blueRating, int redRating)
    {
        var rng = new SeededRng(seed);
        var factory = new PlayerFactory(Data);
        var blue = factory.Opponent(rng.Fork(1), blueRating, "Blue");
        var red = factory.Opponent(rng.Fork(2), redRating, "Red");
        var (bc, rc) = new DraftAi(Data).DraftBoth(rng.Fork(3), 0.5, 0.5);
        return new MatchSetup { Seed = rng.NextULong(), Blue = blue, Red = red, BlueComp = bc, RedComp = rc };
    }
}
