using SkySquad.Core.Data;
using SkySquad.Core.Draft;
using SkySquad.Core.Models;
using SkySquad.Core.Run;

namespace SkySquad.Core.Tests;

public class DraftHintTests
{
    private static readonly GameData Data = GameData.LoadEmbedded();
    private static Hero Of(HeroClass c) => Data.Heroes.First(h => h.Class == c);

    [Fact]
    public void EmptyBoard_NoVerdictsAndNoBest()
    {
        var hints = DraftHints.For(Data, Data.Heroes, [], []);
        Assert.All(hints, h => Assert.Equal(HintVerdict.Neutral, h.Verdict));
        Assert.DoesNotContain(hints, h => h.Best);
    }

    [Fact]
    public void Assassin_CountersAPickedMarksman_AndTankIsRiskyIntoBruiser()
    {
        var hints = DraftHints.For(Data, Data.Heroes, [], [Of(HeroClass.Marksman), Of(HeroClass.Mage)]);
        var assassin = hints.First(h => h.Hero.Class == HeroClass.Assassin);
        Assert.Equal(HintVerdict.Counter, assassin.Verdict);
        Assert.Equal(Data.Matchups.Counter(HeroClass.Assassin, HeroClass.Marksman) + Data.Matchups.Counter(HeroClass.Assassin, HeroClass.Mage), assassin.Edge);
        Assert.True(assassin.Best);
        Assert.Contains(HeroClass.Marksman, assassin.StrongVs);
        Assert.Contains(HeroClass.Tank, assassin.WeakVs);
    }

    [Fact]
    public void SynergyWithAlly_IsNamed()
    {
        var hints = DraftHints.For(Data, Data.Heroes, [Of(HeroClass.Marksman)], []);
        Assert.Equal("Protect the carry", hints.First(h => h.Hero.Class == HeroClass.Enchanter).Synergy);
    }

    [Fact]
    public void EngineHints_CoverEveryLegalPick()
    {
        var engine = new RunEngine(Data);
        var state = engine.AutoScout(engine.Start(5, "COACH"));
        while (state.Phase == RunPhase.Draft && engine.DraftRole(state) is not null)
        {
            var hints = engine.DraftHintsFor(state);
            Assert.Equal(engine.LegalPicks(state).Select(h => h.Id), hints.Select(h => h.Hero.Id));
            state = engine.DraftPick(state, hints[0].Hero.Id);
        }
    }
}
