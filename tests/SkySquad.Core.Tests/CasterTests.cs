using SkySquad.Core.Caster;
using SkySquad.Core.Data;
using SkySquad.Core.Models;
using SkySquad.Core.Sim;

namespace SkySquad.Core.Tests;

/// <summary>data/caster.json: valid placeholders, no banned names, deterministic lines.</summary>
public class CasterTests
{
    private static readonly GameData Data = GameData.LoadEmbedded();

    [Fact]
    public void EveryEventKey_HasLines_AndEveryLineUsesOnlyItsPlaceholders()
    {
        Assert.Equal(CasterLines.Placeholders.Keys.Order(), Data.Caster.Lines.Keys.Order());
        foreach (var (key, lines) in Data.Caster.Lines)
        {
            Assert.NotEmpty(lines);
            foreach (var line in lines)
            {
                Assert.False(string.IsNullOrWhiteSpace(line), $"Empty line for '{key}'.");
                foreach (var ph in CasterLines.PlaceholdersIn(line))
                    Assert.True(CasterLines.Placeholders[key].Contains(ph), $"'{key}' line uses unknown placeholder {{{ph}}}: {line}");
                Assert.Equal(line.Count(c => c == '{'), CasterLines.PlaceholdersIn(line).Count());
            }
        }
    }

    [Fact]
    public void TweetTemplates_UseOnlyTweetPlaceholders()
    {
        var t = Data.Caster.Tweet;
        var all = new[] { t.Prompt, t.Text }.Concat(t.RivalReplies.Values).Concat(t.Replies).Concat(t.Backfire).Concat(t.Cashed);
        foreach (var line in all)
        foreach (var ph in CasterLines.PlaceholdersIn(line))
            Assert.Contains(ph, CasterLines.TweetPlaceholders);
        Assert.NotEmpty(t.Replies);
        Assert.NotEmpty(t.Backfire);
        Assert.NotEmpty(t.Cashed);
        Assert.All(t.RivalReplies.Keys, team => Assert.Contains(Data.Rosters.RivalTeams, r => r.Name == team));
    }

    [Fact]
    public void CasterFile_HasNoRealRivalOrRiotNames()
    {
        string text = File.ReadAllText(Path.Combine(GameDataTests.FindRepoRoot(), "data", "caster.json"));
        Assert.True(BannedNames.FindIn(text) is null, $"caster.json contains '{BannedNames.FindIn(text)}'.");
    }

    [Fact]
    public void RenderedLines_AreFilled_AndDeterministic()
    {
        var caster = new CasterLines(Data);
        var keys = new HashSet<string>();
        for (ulong seed = 0; seed < 300; seed++)
        {
            var stage = Data.Stages.Stages[1 + (int)(seed % 7)];
            var r = MatchSim.Simulate(QuickMatch.Create(Data, seed, stage), Data, p => seed % 2 == 0 ? p.GoodOption : ShotcallOption.A);
            for (int i = 0; i < r.Events.Count; i++)
            {
                string line = caster.Line(r.Events, i, r.Setup);
                Assert.DoesNotContain("{", line);
                Assert.Equal(line, caster.Line(r.Events, i, r.Setup));
                keys.Add(caster.KeyOf(r.Events, i, r.Setup));
            }
        }
        // The common event kinds all show up in 300 matches.
        foreach (var key in new[] { "matchStart", "matchStartRival", "laneKill", "gank", "teamFight", "tower", "goodCall", "badCall", "win", "loss" })
            Assert.Contains(key, keys);
    }

    [Fact]
    public void LegendKills_UseTheLegendsQuip()
    {
        var legend = new Player("legend", "Sneaky", Role.Bot, RankTier.Challenger, new PlayerStats(80, 80, 80, 80), [], IsLegend: true, Quip: "Brought the costume trunk to bootcamp. Again.");
        var setup = QuickMatch.Create(Data, 5, Data.Stage("promotion"));
        setup = setup with { Blue = setup.Blue.ReplacePlayer(setup.Blue[Role.Bot], legend) };
        var events = new List<MatchEvent> { new LaneKill(Side.Blue, Lane.Bot, "legend", setup.Red[Role.Bot].Id, false) };
        var caster = new CasterLines(Data);
        Assert.Equal("legendKill", caster.KeyOf(events, 0, setup));
        // One of the two variants quotes the quip; across indexes both get used.
        var lines = Enumerable.Range(0, 20).Select(i => caster.Line(Enumerable.Repeat(events[0], 20).ToList(), i, setup)).ToList();
        Assert.Contains(lines, l => l.Contains("costume trunk"));
        Assert.All(lines, l => Assert.Contains("Sneaky", l));
    }

    [Fact]
    public void AWinFromFarBehind_GetsAComebackLine()
    {
        var setup = QuickMatch.Create(Data, 9, Data.Stage("promotion"));
        var caster = new CasterLines(Data);
        List<MatchEvent> Log(int worstLead) =>
        [
            new MatchStarted(setup.Blue.Name, setup.Red.Name),
            new TowerDestroyed(Side.Red, Lane.Top, 2) { BlueGold = 5000 - worstLead, RedGold = 5000 },
            new MatchEnded(Side.Blue, 20, 18, false) { BlueGold = 20000, RedGold = 19000 },
        ];
        Assert.Equal("comeback", caster.KeyOf(Log(CasterLines.ComebackGold), 2, setup));
        Assert.Equal("win", caster.KeyOf(Log(1000), 2, setup));
        var loss = new List<MatchEvent> { new MatchEnded(Side.Red, 5, 20, false) };
        Assert.Equal("loss", caster.KeyOf(loss, 0, setup));
        Assert.Contains("5-20", caster.Line(loss, 0, setup));
    }

    [Fact]
    public void TeaOne_RepliesAsDemonKing()
    {
        var caster = new CasterLines(Data);
        Assert.Equal("can't wait to clap Tea One :D", caster.Tweet("Tea One"));
        string reply = caster.TweetReply("Tea One", 1);
        Assert.Contains("DemonKing", reply);
        Assert.Contains("Saw your tweet. Smiled politely.", reply);
        Assert.DoesNotContain("{", caster.TweetReply("Frantic", 1));
        Assert.DoesNotContain("{", caster.TweetCaption("Frantic", won: false, 1));
    }
}
