using SkySquad.Core.Data;

namespace SkySquad.Core.Meta;

/// <summary>
/// Per-username progress that survives between runs ("every run counts"). Each run earns Org XP even on a loss,
/// so re-queuing always has a payoff. Brand-new names start partway up level 1 (endowed progress: people
/// finish a bar they've already started).
/// </summary>
public sealed record OrgProfile(string Name, int Xp, int Runs, int BestScore, IReadOnlyList<string>? Unlocks = null)
{
    /// <summary>Cosmetic ids this username has unlocked (e.g. "pizza-delivery" from the Cosplay Stream card).</summary>
    public IReadOnlyList<string> Cosmetics => Unlocks ?? [];
}

public sealed record OrgLevel(int Level, string Title, int XpIntoLevel, int XpForLevel)
{
    public double Progress => XpForLevel == 0 ? 0 : XpIntoLevel / (double)XpForLevel;
    public int XpToNext => XpForLevel - XpIntoLevel;
}

/// <summary>
/// The "next unlock" teaser: the next Org level title and how far away it is, in XP and in typical runs
/// (<see cref="RunsAway"/> uses the minimum XP per run, so it never over-promises).
/// </summary>
public sealed record NextUnlock(int Level, string Title, int XpToGo, int RunsAway);

/// <summary>What a finished run did to the profile, for the results screen's XP bar animation.</summary>
public sealed record XpGain(OrgProfile Before, OrgProfile After, OrgLevel LevelBefore, OrgLevel LevelAfter, int XpGained)
{
    public bool LeveledUp => LevelAfter.Level > LevelBefore.Level;
}

public sealed class OrgProfiles
{
    private readonly GameData _data;
    private readonly Dictionary<string, OrgProfile> _profiles;
    private readonly string? _path;

    public OrgProfiles(GameData data, IEnumerable<OrgProfile>? profiles = null, string? path = null)
    {
        _data = data;
        _profiles = (profiles ?? []).ToDictionary(p => Key(p.Name));
        _path = path;
    }

    /// <summary>Loads the profiles. A damaged file is set aside (<see cref="SaveFile.Quarantine"/>) instead of crashing the booth.</summary>
    public static OrgProfiles Load(GameData data, string path) =>
        new(data, SaveFile.Read<List<OrgProfile>>(path) ?? [], path);

    /// <summary>Existing profile, or a new one with the welcome head start.</summary>
    public OrgProfile Get(string name) =>
        _profiles.TryGetValue(Key(name), out var p)
            ? p
            : new OrgProfile(name, (int)(_data.Scoring.OrgLevelXp[0] * _data.Scoring.WelcomeBonusFraction), 0, 0);

    public bool IsNew(string name) => !_profiles.ContainsKey(Key(name));

    /// <summary>Records a finished run: XP, best score, and any cosmetics the run unlocked (kept forever).</summary>
    public XpGain RecordRun(string name, int score, IEnumerable<string>? unlocks = null)
    {
        var before = Get(name);
        int gained = Math.Max(_data.Scoring.MinXpPerRun, (int)(score * _data.Scoring.XpPerPoint));
        var cosmetics = before.Cosmetics.Concat(unlocks ?? []).Distinct().ToList();
        var after = before with
        {
            Name = name, Xp = before.Xp + gained, Runs = before.Runs + 1, BestScore = Math.Max(before.BestScore, score),
            Unlocks = cosmetics.Count > 0 ? cosmetics : null,
        };
        _profiles[Key(name)] = after;
        Save();
        return new XpGain(before, after, LevelOf(before.Xp), LevelOf(after.Xp), gained);
    }

    public OrgLevel LevelOf(int xp)
    {
        var steps = _data.Scoring.OrgLevelXp;
        var titles = _data.Scoring.OrgLevelTitles;
        int level = 1;
        int remaining = xp;
        while (true)
        {
            int need = steps[Math.Min(level - 1, steps.Count - 1)];
            if (remaining < need) return new OrgLevel(level, titles[Math.Min(level - 1, titles.Count - 1)], remaining, need);
            remaining -= need;
            level++;
        }
    }

    /// <summary>The next level up for <paramref name="xp"/>: its title, the XP to go, and at most how many runs away.</summary>
    public NextUnlock NextUnlock(int xp)
    {
        var now = LevelOf(xp);
        var titles = _data.Scoring.OrgLevelTitles;
        int perRun = Math.Max(1, _data.Scoring.MinXpPerRun);
        return new NextUnlock(now.Level + 1, titles[Math.Min(now.Level, titles.Count - 1)], now.XpToNext, (now.XpToNext + perRun - 1) / perRun);
    }

    private void Save()
    {
        if (_path is null) return;
        SaveFile.Write(_path, _profiles.Values.OrderBy(p => p.Name, StringComparer.Ordinal).ToList());
    }

    private static string Key(string name) => name.Trim().ToUpperInvariant();
}
