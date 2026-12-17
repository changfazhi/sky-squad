using SkySquad.Core.Models;
using SkySquad.Core.Sim;

namespace SkySquad.Core.Caster;

/// <summary>
/// Plain one-line descriptions of log events. This is the seed of the offline caster: M4 adds varied
/// templates and the LLM layer on top, but the game must always be playable with just this.
/// </summary>
public static class EventText
{
    public static string Describe(MatchEvent e, MatchSetup setup)
    {
        string Team(Side s) => setup.TeamOf(s).Name;
        string Name(string id) => setup.FindPlayer(id)?.Handle ?? id;

        return e switch
        {
            MatchStarted m => $"{m.BlueTeam} vs {m.RedTeam}. Here we go!",
            ObjectiveSpawned o => $"The {o.Objective} is up.",
            LaneKill { IsGank: true } k => $"Gank {k.Lane}! {Name(k.KillerId)} ({Team(k.Side)}) takes down {Name(k.VictimId)}.",
            LaneKill k => $"{Name(k.KillerId)} wins the {k.Lane} duel against {Name(k.VictimId)}.",
            ObjectiveTaken { Contested: false } o => $"{Team(o.Side)} take the {o.Objective}.",
            ObjectiveTaken o => $"{Team(o.Side)} secure the {o.Objective} off the fight!",
            TeamFight f => $"Team fight{(f.At is { } at ? $" at the {at}" : "")}: {Team(f.Winner)} win it {f.WinnerKills} for {f.LoserKills}, led by {Name(f.MvpId)}.",
            TowerDestroyed t => $"{Team(t.Side)} knock down a {t.Lane} tower.",
            ShotcallOffered s => $"Shotcall for {Team(s.Side)}!",
            ShotcallMade { TimedOut: true } s => $"No call in time, so the squad improvises: {Option(s)}.",
            ShotcallMade s => $"The call: {Option(s)}.{(s.WasGoodCall ? "" : " Risky...")}",
            CoreDestroyed c => $"{Team(c.Side)} break the core!",
            MatchEnded m => $"{Team(m.Winner)} win{(m.SuddenDeath ? " in sudden death" : "")}! Kills {m.BlueKills}-{m.RedKills}.",
            _ => e.GetType().Name,
        };
    }

    private static string Option(ShotcallMade s) => (s.Kind, s.Choice) switch
    {
        (ShotcallKind.ContestOrTrade, ShotcallOption.A) => "contest",
        (ShotcallKind.ContestOrTrade, ShotcallOption.B) => "trade",
        (ShotcallKind.ForceOrFarm, ShotcallOption.A) => "force the fight",
        _ => "farm and scale",
    };
}
