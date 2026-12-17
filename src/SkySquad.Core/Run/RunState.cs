using SkySquad.Core.Draft;
using SkySquad.Core.Meta;
using SkySquad.Core.Models;
using SkySquad.Core.Sim;

namespace SkySquad.Core.Run;

public enum RunStatus { InProgress, Eliminated, Champion }

/// <summary>Which input the run is waiting for. Each phase maps to one screen in the UI.</summary>
public enum RunPhase
{
    /// <summary>Pick one player per role from <see cref="RunState.ScoutingPool"/>.</summary>
    Scouting,
    /// <summary>Your hero pick for <see cref="RunState.Draft"/>'s next role. The opponent is in <see cref="RunState.Series"/>.</summary>
    Draft,
    /// <summary>Play <see cref="RunState.PendingMatch"/> with a <see cref="MatchSim"/>, then hand back the result.</summary>
    Match,
    /// <summary>Choose one of <see cref="RunState.CardOffers"/>.</summary>
    CardPick,
    /// <summary>The run is over; see <see cref="RunState.Status"/>.</summary>
    Ended,
}

/// <summary>One finished series, for the results screen and the run recap. <see cref="Tweeted"/>: you trash-talked them first.</summary>
public sealed record MatchRecord(string StageId, string OpponentName, bool Won, int SeriesWins, int SeriesLosses, ulong Seed, bool Tweeted = false);

public sealed record DraftPick(Side Side, Role Role, Hero Hero);

/// <summary>An opponent pick shown in advance by a VOD Review card. The AI sticks to it unless you take the hero first.</summary>
public sealed record RevealedPick(Role Role, Hero Hero);

/// <summary>A draft in progress: snake order (<see cref="DraftAi.PickOrder"/>), each side fills roles Top → Support.</summary>
public sealed record DraftState
{
    public IReadOnlyList<DraftPick> Picks { get; init; } = [];
    public RevealedPick? Revealed { get; init; }

    public bool IsComplete => Picks.Count >= DraftAi.PickOrder.Count;
    public Side? NextSide => IsComplete ? null : DraftAi.PickOrder[Picks.Count];

    /// <summary>The next role <paramref name="side"/> has to fill, or null when it has all five.</summary>
    public Role? NextRole(Side side)
    {
        foreach (var role in Roles.All)
            if (!Picks.Any(p => p.Side == side && p.Role == role)) return role;
        return null;
    }

    public IReadOnlyList<Hero> HeroesOf(Side side) => Picks.Where(p => p.Side == side).Select(p => p.Hero).ToList();

    public IReadOnlySet<string> Taken => Picks.Select(p => p.Hero.Id).ToHashSet();

    public TeamComp CompOf(Side side) =>
        new(Picks.Where(p => p.Side == side).ToDictionary(p => p.Role, p => p.Hero));
}

/// <summary>The series being played at the current stage (or the one just finished).</summary>
public sealed record SeriesState
{
    public required string StageId { get; init; }
    /// <summary>0 for the first try at this stage; +1 for each replay after a lost life.</summary>
    public int Attempt { get; init; }
    public required ulong Seed { get; init; }
    public required Team Opponent { get; init; }
    public int BestOf { get; init; } = 1;
    /// <summary>Games so far. For a series played as one match this holds the derived games once it's over.</summary>
    public IReadOnlyList<GameStats> Games { get; init; } = [];
    /// <summary>Heroes your team can't pick again this series (Grand Final fearless rule: each game's MVP hero).</summary>
    public IReadOnlyList<string> LockedHeroIds { get; init; } = [];
    /// <summary>Opponent tilt carried between games of this series.</summary>
    public IReadOnlyDictionary<string, double> OpponentTilt { get; init; } = new Dictionary<string, double>();
    /// <summary>You posted "can't wait to clap them :D" before this series (boss stages only).</summary>
    public bool Tweeted { get; init; }

    public int Wins => Games.Count(g => g.Won);
    public int Losses => Games.Count(g => !g.Won);
    public int WinsNeeded => BestOf / 2 + 1;
    public bool IsOver => Wins >= WinsNeeded || Losses >= WinsNeeded;
    /// <summary>Index of the next game to play (0-based).</summary>
    public int GameIndex => Games.Count;
}

/// <summary>
/// Everything about a run. Immutable: <see cref="RunEngine"/> returns new states, so a run is fully
/// determined by its seed plus the list of player inputs (and can be replayed from them).
/// </summary>
public sealed record RunState
{
    public required ulong Seed { get; init; }
    public string Username { get; init; } = "";
    public RunPhase Phase { get; init; }
    public RunStatus Status { get; init; } = RunStatus.InProgress;

    public IReadOnlyList<Player> ScoutingPool { get; init; } = [];
    /// <summary>Player ids picked so far during scouting (at most one per role).</summary>
    public IReadOnlyList<string> ScoutPicks { get; init; } = [];
    /// <summary>Your five players. Empty until scouting is finished.</summary>
    public Team Squad { get; init; } = new("Cloud9", [], IsCloud9: true);

    /// <summary>Index into <c>stages.json</c>. 0 = scouting; when the run ends, the stage it ended at.</summary>
    public int StageIndex { get; init; }
    public int Lives { get; init; }
    /// <summary>0 before the Promotion Match is won, 1 after. Gates card rarity.</summary>
    public int CardTier { get; init; }
    /// <summary>Carry-over tilt per squad player id, 0..1.</summary>
    public IReadOnlyDictionary<string, double> Tilt { get; init; } = new Dictionary<string, double>();
    public IReadOnlyList<RoleSynergy> UnlockedSynergies { get; init; } = [];
    /// <summary>VOD Reviews waiting to be used: the next draft reveals one opponent pick.</summary>
    public int PendingReveals { get; init; }
    /// <summary>VOD Reviews whose prep edge hasn't been used yet: the next match starts with run.json vodReviewEdge.</summary>
    public int PendingPrep { get; init; }
    /// <summary>Matches in a row without an OUTPLAY / SKILLSHOT mini-game; at 1 the next match is guaranteed one.</summary>
    public int MatchesWithoutMinigame { get; init; }
    public IReadOnlyList<string> CardsTaken { get; init; } = [];
    /// <summary>"The Shotcaller Called It" cards waiting: the next match's calls resolve as good calls.</summary>
    public int PendingAutoCalls { get; init; }
    /// <summary>Tags whose <see cref="TagSynergy"/> has fired this run (each fires once).</summary>
    public IReadOnlyList<string> ActiveSynergies { get; init; } = [];
    /// <summary>Synergy tags the last card pick fired, for the UI's flash. Cleared by the next card pick.</summary>
    public IReadOnlyList<string> NewSynergies { get; init; } = [];
    /// <summary>Cosmetic ids unlocked this run (saved to the username's Org profile at run end).</summary>
    public IReadOnlyList<string> Unlocks { get; init; } = [];

    public SeriesState? Series { get; init; }
    public DraftState? Draft { get; init; }
    public MatchSetup? PendingMatch { get; init; }
    public IReadOnlyList<CardDefinition> CardOffers { get; init; } = [];

    /// <summary>The last match played (for the results screen).</summary>
    public MatchResult? LastMatch { get; init; }
    /// <summary>Every finished series, in order. Drives the score.</summary>
    public IReadOnlyList<SeriesStats> SeriesLog { get; init; } = [];
    public IReadOnlyList<MatchRecord> History { get; init; } = [];

    /// <summary>Wall-clock run time as reported by the UI (the engine never reads the clock). Score tie-breaker.</summary>
    public double RunSeconds { get; init; }

    public bool IsOver => Phase == RunPhase.Ended;
    /// <summary>Tweets that backfired (you lost that series), for the run-end meme panel.</summary>
    public IEnumerable<MatchRecord> BackfiredTweets => History.Where(h => h.Tweeted && !h.Won);
    public SeriesStats? LastSeries => SeriesLog.Count > 0 ? SeriesLog[^1] : null;
}
