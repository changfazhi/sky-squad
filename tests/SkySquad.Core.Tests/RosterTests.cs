using System.Text.RegularExpressions;
using SkySquad.Core.Data;
using SkySquad.Core.Generation;
using SkySquad.Core.Models;
using SkySquad.Core.Random;

namespace SkySquad.Core.Tests;

public class RosterTests
{
    private static readonly GameData Data = GameData.LoadEmbedded();

    [Fact]
    public void Legends_ShowUpRarely_AndNeverTwiceInOnePool()
    {
        int slots = 0, legends = 0;
        for (ulong seed = 0; seed < 2000; seed++)
        {
            var pool = new PlayerFactory(Data).ScoutingPool(new SeededRng(seed));
            slots += pool.Count;
            legends += pool.Count(p => p.IsLegend);
            Assert.Equal(pool.Count, pool.Select(p => p.Handle).Distinct().Count());
            Assert.All(pool.Where(p => p.IsLegend), p => Assert.False(string.IsNullOrWhiteSpace(p.Quip)));
        }
        Assert.InRange(legends / (double)slots, Data.Rosters.LegendChance * 0.8, Data.Rosters.LegendChance * 1.2);
    }

    [Fact]
    public void EveryRole_HasAtLeastOneLegend()
    {
        foreach (var role in Roles.All)
            Assert.Contains(Data.Rosters.Cloud9Legends, l => l.Role == role);
    }

    [Fact]
    public void GrandFinal_IsTeaOne_WithTheirStar()
    {
        var team = new PlayerFactory(Data).OpponentFor(new SeededRng(1), Data.Stage("gc-final"));
        Assert.Equal("Tea One", team.Name);
        Assert.Equal("DemonKing", team[Role.Mid].Handle);
        Assert.True(team[Role.Mid].Stats.Overall > team.Players.Where(p => p.Role != Role.Mid).Average(p => p.Stats.Overall));
    }

    [Fact]
    public void EarlyStages_UseGenericOpponents()
    {
        var rivals = Data.Rosters.RivalTeams.Select(r => r.Name).ToHashSet();
        for (ulong seed = 0; seed < 50; seed++)
            Assert.DoesNotContain(new PlayerFactory(Data).OpponentFor(new SeededRng(seed), Data.Stage("open-qualifier")).Name, rivals);
    }

    [Fact]
    public void Rivals_ArePARODY_NotRealOrgsOrPlayers()
    {
        // Decision 17 Dec 2026: real Cloud9 alumni are allowed; rival teams must be parody (other orgs' trademarks).
        string[] real = ["T1", "SKT", "SK Telecom", "G2", "Fnatic", "Team Liquid", "Liquid", "TSM", "Team SoloMid", "Gen.G", "GenG",
                         "DRX", "JD Gaming", "JDG", "Bilibili", "BLG", "Weibo", "100 Thieves", "FlyQuest", "Evil Geniuses", "Dignitas",
                         "Faker", "Caps", "Doublelift", "Bjergsen", "Rekkles", "Chovy", "Uzi"];
        // Parodies must stay recognisable but never be the real name: the list above is checked as whole words.
        var names = Data.Rosters.RivalTeams.SelectMany(r => new[] { r.Name, r.Quip, r.Star?.Handle ?? "", r.Star?.Quip ?? "" })
            .Concat(Data.Scouting.OpponentNames);
        foreach (var text in names)
        foreach (var word in real)
            Assert.False(Regex.IsMatch(text, $@"\b{Regex.Escape(word)}\b", RegexOptions.IgnoreCase), $"'{text}' contains real name '{word}'.");
    }
}
