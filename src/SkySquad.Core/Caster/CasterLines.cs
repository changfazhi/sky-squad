using System.Globalization;
using System.Text.RegularExpressions;
using SkySquad.Core.Data;
using SkySquad.Core.Models;
using SkySquad.Core.Random;
using SkySquad.Core.Sim;

namespace SkySquad.Core.Caster;

/// <summary>
/// The offline caster: turns log events into one-liners from the templates in data/caster.json. Each event key has
/// a few variants; which one plays is picked from the match seed and the event's index in the log, so a replay
/// reads the same. The game must always be playable with just these lines (the LLM caster is optional, Phase 6).
/// The caster only describes events; it never decides anything.
/// </summary>
public sealed partial class CasterLines(GameData data)
{
    /// <summary>Every event key and the placeholders its templates may use. data/caster.json must cover every key.</summary>
    public static readonly IReadOnlyDictionary<string, string[]> Placeholders = new Dictionary<string, string[]>
    {
        ["matchStart"] = ["blue", "red"],
        ["matchStartRival"] = ["blue", "red", "teamQuip", "region"],
        ["objectiveSpawned"] = ["objective"],
        ["laneKill"] = ["team", "enemy", "player", "victim", "lane"],
        ["gank"] = ["team", "enemy", "player", "victim", "lane"],
        ["legendKill"] = ["team", "enemy", "player", "victim", "lane", "quip"],
        ["rivalStarKill"] = ["team", "enemy", "player", "victim", "lane"],
        ["objectiveTaken"] = ["team", "enemy", "objective"],
        ["objectiveSecured"] = ["team", "enemy", "objective"],
        ["teamFight"] = ["team", "enemy", "kills", "deaths", "mvp"],
        ["ace"] = ["team", "enemy", "kills", "deaths", "mvp"],
        ["supportMvp"] = ["team", "enemy", "kills", "deaths", "mvp"],
        ["tower"] = ["team", "enemy", "lane", "left"],
        ["shotcallOffered"] = ["team"],
        ["goodCall"] = ["team", "call"],
        ["badCall"] = ["team", "call"],
        ["timeoutCall"] = ["team", "call"],
        ["autoCall"] = ["team", "call"],
        ["outplayWin"] = ["team", "enemy", "player", "victim"],
        ["outplayLose"] = ["team", "enemy", "player", "victim"],
        ["skillshotHit"] = ["team", "enemy", "player", "victim"],
        ["skillshotMiss"] = ["team", "enemy", "player", "victim"],
        ["smiteSteal"] = ["team", "enemy"],
        ["smiteMiss"] = ["team", "enemy"],
        ["core"] = ["team", "enemy"],
        ["win"] = ["team", "enemy", "score"],
        ["comeback"] = ["team", "enemy", "score"],
        ["loss"] = ["team", "enemy", "score"],
    };

    /// <summary>Placeholders the tweet templates may use.</summary>
    public static readonly string[] TweetPlaceholders = ["opponent", "star", "starQuip"];

    /// <summary>A winner who was this far behind in gold at some point gets a comeback line.</summary>
    public const int ComebackGold = 3000;

    private CasterConfig Cfg => data.Caster;

    /// <summary>The caster line for <c>events[index]</c>. Earlier events give context (e.g. a comeback).</summary>
    public string Line(IReadOnlyList<MatchEvent> events, int index, MatchSetup setup)
    {
        var (key, values) = Describe(events, index, setup);
        return Fill(Pick(key, setup.Seed, index), values);
    }

    /// <summary>The event key <c>events[index]</c> uses (for tests and the log printout).</summary>
    public string KeyOf(IReadOnlyList<MatchEvent> events, int index, MatchSetup setup) => Describe(events, index, setup).Key;

    /// <summary>Fills {placeholders}; unknown ones stay as written (the caster tests catch them).</summary>
    public static string Fill(string template, IReadOnlyDictionary<string, string> values) =>
        PlaceholderRegex().Replace(template, m => values.TryGetValue(m.Groups[1].Value, out var v) ? v : m.Value);

    /// <summary>The placeholder names used in a template.</summary>
    public static IEnumerable<string> PlaceholdersIn(string template) =>
        PlaceholderRegex().Matches(template).Select(m => m.Groups[1].Value);

    // ------------------------------------------------------------------ the trash-talk tweet

    /// <summary>The question on the pre-match prompt.</summary>
    public string TweetPrompt => Cfg.Tweet.Prompt;

    /// <summary>The tweet you post before a boss match.</summary>
    public string Tweet(string opponent) => Fill(Cfg.Tweet.Text, TweetValues(opponent));

    /// <summary>The opponent's reply on the meme panel (Tea One's star has a personal one).</summary>
    public string TweetReply(string opponent, ulong seed) =>
        Fill(Cfg.Tweet.RivalReplies.TryGetValue(opponent, out var own) ? own : Variant(Cfg.Tweet.Replies, seed, "reply"), TweetValues(opponent));

    /// <summary>The caption under the tweet: backfired (lost) or cashed in (won).</summary>
    public string TweetCaption(string opponent, bool won, ulong seed) =>
        Fill(Variant(won ? Cfg.Tweet.Cashed : Cfg.Tweet.Backfire, seed, won ? "cashed" : "backfire"), TweetValues(opponent));

    private Dictionary<string, string> TweetValues(string opponent)
    {
        var star = data.Rosters.RivalTeams.FirstOrDefault(r => r.Name == opponent)?.Star;
        return new Dictionary<string, string>
        {
            ["opponent"] = opponent,
            ["star"] = star?.Handle ?? opponent,
            ["starQuip"] = star?.Quip ?? "",
        };
    }

    // ------------------------------------------------------------------ internals

    private (string Key, Dictionary<string, string> Values) Describe(IReadOnlyList<MatchEvent> events, int index, MatchSetup setup)
    {
        var e = events[index];
        var us = setup.CallingSide;
        string Team(Side s) => setup.TeamOf(s).Name;
        Player? Find(string id) => setup.FindPlayer(id);
        string Name(string id) => Find(id)?.Handle ?? id;
        Dictionary<string, string> Sides(Side team) => new() { ["team"] = Team(team), ["enemy"] = Team(team.Opponent()) };

        switch (e)
        {
            case MatchStarted m:
            {
                var rival = data.Rosters.RivalTeams.FirstOrDefault(r => r.Name == setup.TeamOf(us.Opponent()).Name);
                var v = new Dictionary<string, string> { ["blue"] = m.BlueTeam, ["red"] = m.RedTeam };
                if (rival is null) return ("matchStart", v);
                v["teamQuip"] = rival.Quip;
                v["region"] = rival.Region;
                return ("matchStartRival", v);
            }
            case ObjectiveSpawned o:
                return ("objectiveSpawned", new() { ["objective"] = o.Objective.ToString() });
            case LaneKill k:
            {
                var v = Sides(k.Side);
                v["player"] = Name(k.KillerId);
                v["victim"] = Name(k.VictimId);
                v["lane"] = k.Lane.ToString();
                var killer = Find(k.KillerId);
                if (killer is { IsLegend: true, Quip: { } quip })
                {
                    v["quip"] = quip;
                    return ("legendKill", v);
                }
                if (killer is not null && IsRivalStar(killer, setup.TeamOf(k.Side))) return ("rivalStarKill", v);
                return (k.IsGank ? "gank" : "laneKill", v);
            }
            case ObjectiveTaken o:
            {
                var v = Sides(o.Side);
                v["objective"] = o.Objective.ToString();
                return (o.Contested ? "objectiveSecured" : "objectiveTaken", v);
            }
            case TeamFight f:
            {
                var v = Sides(f.Winner);
                v["kills"] = Num(f.WinnerKills);
                v["deaths"] = Num(f.LoserKills);
                v["mvp"] = Name(f.MvpId);
                string key = f.WinnerKills >= 5 ? "ace"
                    : f.Winner == us && Find(f.MvpId)?.Role == Role.Support ? "supportMvp"
                    : "teamFight";
                return (key, v);
            }
            case TowerDestroyed t:
            {
                var v = Sides(t.Side);
                v["lane"] = t.Lane.ToString();
                v["left"] = Num(t.TowersLeftInLane);
                return ("tower", v);
            }
            case ShotcallOffered s:
                return ("shotcallOffered", Sides(s.Side));
            case ShotcallMade s:
            {
                var v = Sides(s.Side);
                v["call"] = CallName(s.Kind, s.Choice);
                string key = s.Auto ? "autoCall" : s.TimedOut ? "timeoutCall" : s.WasGoodCall ? "goodCall" : "badCall";
                return (key, v);
            }
            case MinigamePlayed g:
            {
                var v = Sides(g.Side);
                v["player"] = Name(g.PlayerId);
                v["victim"] = Name(g.OpponentId);
                string key = (g.Kind, g.Success) switch
                {
                    (MinigameKind.Outplay, true) => "outplayWin",
                    (MinigameKind.Outplay, false) => "outplayLose",
                    (MinigameKind.Skillshot, true) => "skillshotHit",
                    _ => "skillshotMiss",
                };
                return (key, v);
            }
            case SmiteDuel d:
                return (d.Hit ? "smiteSteal" : "smiteMiss", Sides(d.Side));
            case CoreDestroyed c:
                return ("core", Sides(c.Side));
            case MatchEnded m:
            {
                var v = Sides(us);
                int ours = us == Side.Blue ? m.BlueKills : m.RedKills;
                int theirs = us == Side.Blue ? m.RedKills : m.BlueKills;
                v["score"] = $"{Num(ours)}-{Num(theirs)}";
                if (m.Winner != us) return ("loss", v);
                int worst = events.Take(index + 1).Min(x => us == Side.Blue ? x.BlueGold - x.RedGold : x.RedGold - x.BlueGold);
                return (worst <= -ComebackGold ? "comeback" : "win", v);
            }
            default:
                return ("shotcallOffered", Sides(us));
        }
    }

    private bool IsRivalStar(Player p, Team team) =>
        data.Rosters.RivalTeams.FirstOrDefault(r => r.Name == team.Name)?.Star?.Handle == p.Handle;

    /// <summary>"contest", "trade", "force the fight", "farm and scale".</summary>
    public static string CallName(ShotcallKind kind, ShotcallOption choice) => (kind, choice) switch
    {
        (ShotcallKind.ContestOrTrade, ShotcallOption.A) => "contest",
        (ShotcallKind.ContestOrTrade, ShotcallOption.B) => "trade",
        (ShotcallKind.ForceOrFarm, ShotcallOption.A) => "force the fight",
        _ => "farm and scale",
    };

    private string Pick(string key, ulong seed, int index) =>
        Cfg.Lines.TryGetValue(key, out var lines) && lines.Count > 0 ? Variant(lines, seed, $"{key}|{index}") : key;

    private static string Variant(IReadOnlyList<string> lines, ulong seed, string salt) =>
        lines.Count == 0 ? "" : lines[(int)(SeededRng.Hash(seed.ToString(CultureInfo.InvariantCulture) + "|" + salt) % (ulong)lines.Count)];

    private static string Num(int n) => n.ToString(CultureInfo.InvariantCulture);

    [GeneratedRegex(@"\{(\w+)\}")]
    private static partial Regex PlaceholderRegex();
}
