using SkySquad.Core.Models;

namespace SkySquad.Core.Sim;

/// <summary>Everything a match depends on. Same setup + same shotcall choices = same event log.</summary>
public sealed record MatchSetup
{
    public required ulong Seed { get; init; }
    public required Team Blue { get; init; }
    public required Team Red { get; init; }
    public required TeamComp BlueComp { get; init; }
    public required TeamComp RedComp { get; init; }
    /// <summary>How many times the sim pauses for a call (0–2).</summary>
    public int Shotcalls { get; init; } = 1;
    /// <summary>The side the fan controls; shotcalls are offered to it.</summary>
    public Side CallingSide { get; init; } = Side.Blue;
    /// <summary>Series length, for traits like Choker.</summary>
    public int BestOf { get; init; } = 1;
    /// <summary>Tilt carried in from earlier matches, per player id (0..1).</summary>
    public IReadOnlyDictionary<string, double> StartingTilt { get; init; } = new Dictionary<string, double>();
    public IReadOnlyList<RoleSynergy> BlueSynergies { get; init; } = [];
    public IReadOnlyList<RoleSynergy> RedSynergies { get; init; } = [];
    /// <summary>"The Shotcaller Called It": every call this match resolves as the good call, without a prompt.</summary>
    public bool AutoGoodCalls { get; init; }
    /// <summary>Phase 6b: OUTPLAY / SKILLSHOT mini-games planned for this match (RunEngine schedules them).</summary>
    public IReadOnlyList<ScheduledMinigame> Minigames { get; init; } = [];
    /// <summary>0..1, from the opponent's rating (<see cref="MinigameRules.Difficulty"/>).</summary>
    public double MinigameDifficulty { get; init; }
    /// <summary>Phase 6b: a VOD Review's prep, a rating edge for the calling side for the whole match (run.json vodReviewEdge).</summary>
    public double PrepEdge { get; init; }
    /// <summary>Phase 6b: a contest at the Leviathan becomes a SMITE DUEL (the stage's <c>smiteDuel</c>).</summary>
    public bool SmiteDuels { get; init; }

    public Team TeamOf(Side side) => side == Side.Blue ? Blue : Red;
    public TeamComp CompOf(Side side) => side == Side.Blue ? BlueComp : RedComp;
    public IReadOnlyList<RoleSynergy> SynergiesOf(Side side) => side == Side.Blue ? BlueSynergies : RedSynergies;

    public Player? FindPlayer(string id) =>
        Blue.Players.FirstOrDefault(p => p.Id == id) ?? Red.Players.FirstOrDefault(p => p.Id == id);
}

public enum ShotcallKind
{
    /// <summary>An objective is up: A = contest it, B = give it up and take a tower elsewhere.</summary>
    ContestOrTrade,
    /// <summary>Nothing is up: A = force a fight now, B = farm and scale.</summary>
    ForceOrFarm,
}

public enum ShotcallOption { A, B }

/// <summary>
/// A paused decision. <see cref="GoodOption"/> is the call a sharp reader of the game state would make;
/// the UI must not reveal it. <see cref="TimeoutOption"/> is used when the timer runs out: a coin flip (Phase 6b:
/// it used to be the good call when the squad had a Shotcaller, which made not answering almost as good as answering well).
/// </summary>
public sealed record ShotcallPrompt(
    int Index,
    int Minute,
    ShotcallKind Kind,
    ObjectiveKind? Objective,
    Lane TradeLane,
    ShotcallOption GoodOption,
    ShotcallOption TimeoutOption,
    int GoldLead)
{
    /// <summary>The read: when each comp peaks (see <see cref="CompCurves"/>). Late-scaling comps want to farm; early comps want to force.</summary>
    public PowerCurve OurCurve { get; init; } = PowerCurve.Mid;
    public PowerCurve TheirCurve { get; init; } = PowerCurve.Mid;
    /// <summary>When nothing is up: the next objective to spawn and how many minutes until it does.</summary>
    public ObjectiveKind? NextObjective { get; init; }
    public int NextObjectiveIn { get; init; }
    public int KillLead { get; init; }
    /// <summary>
    /// Phase 6b: choosing A (contest) here opens the SMITE DUEL mini-game; pass its result to
    /// <see cref="MatchSim.Choose"/>. A hit steals the Leviathan; a miss is a normal contest.
    /// </summary>
    public bool SmiteDuel { get; init; }

    /// <summary>One line of the read for the prompt, e.g. "Gold +1.2k · Leviathan is up · Your comp scales LATE · Theirs EARLY".</summary>
    public string Read
    {
        get
        {
            string gold = GoldLead == 0 ? "Gold even"
                : string.Create(System.Globalization.CultureInfo.InvariantCulture, $"Gold {(GoldLead > 0 ? "+" : "-")}{Math.Abs(GoldLead) / 1000.0:0.0}k");
            string obj = Objective is { } o ? $"{o} is up"
                : NextObjective is { } n ? $"{n} in {NextObjectiveIn}'" : "Nothing up";
            return $"{gold}  ·  {obj}  ·  Your comp: {CompCurves.Label(OurCurve)}  ·  Theirs: {CompCurves.Label(TheirCurve)}";
        }
    }

    /// <summary>The rule of thumb shown under the read (it's right most of the time, not always: stats and counters are hidden).</summary>
    public string Hint => Kind == ShotcallKind.ContestOrTrade
        ? "Ahead in gold? Contest. Behind? Trade."
        : "Your comp peaks first? Force. Scales later? Farm.";

    public string LabelA => Kind == ShotcallKind.ContestOrTrade ? "Contest" : "Force a fight";
    public string LabelB => Kind == ShotcallKind.ContestOrTrade ? $"Trade {TradeLane} tower" : "Farm and scale";

    public string Question => Kind == ShotcallKind.ContestOrTrade
        ? $"Enemy at the {Objective}!"
        : "Map is quiet. What's the plan?";
}

/// <summary>A finished match. <see cref="EndTilt"/> carries into the next match of the run.</summary>
public sealed record MatchResult(MatchSetup Setup, IReadOnlyList<MatchEvent> Events, Side Winner, IReadOnlyDictionary<string, double> EndTilt)
{
    public bool BlueWon => Winner == Side.Blue;
    public int DurationMinutes => Events[^1].Minute;
}
