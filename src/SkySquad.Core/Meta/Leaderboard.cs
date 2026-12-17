using System.Text.Json;
using SkySquad.Core.Data;

namespace SkySquad.Core.Meta;

public sealed record LeaderboardEntry(
    string Name,
    int Score,
    string FurthestStageId,
    string FurthestStageName,
    bool Champion,
    double RunSeconds,
    DateTime PlayedAtUtc);

/// <summary>Where a new run landed, with everything the results screen needs to say "so close!".</summary>
public sealed record Placement(
    int Rank,
    int Total,
    LeaderboardEntry Entry,
    // Share of other runs this one beat, 0..1 ("You beat 73% of players").
    double PercentBeaten,
    // The entry directly above, and how many points it would take to pass it.
    LeaderboardEntry? NextUp,
    int PointsToNext,
    // Up to 2 entries above and 2 below, including this one, in rank order.
    IReadOnlyList<LeaderboardEntry> Neighbourhood);

/// <summary>
/// The booth leaderboard. Higher score wins; a faster run breaks ties. Stored as a JSON file next to the game
/// so it survives restarts and works offline. Not thread-safe; the game has one writer.
/// </summary>
public sealed class Leaderboard
{
    private readonly List<LeaderboardEntry> _entries;
    private readonly string? _path;

    public Leaderboard(IEnumerable<LeaderboardEntry>? entries = null, string? path = null)
    {
        _entries = (entries ?? []).OrderBy(e => e, Order).ToList();
        _path = path;
    }

    public IReadOnlyList<LeaderboardEntry> Entries => _entries;

    public static Leaderboard Load(string path)
    {
        if (!File.Exists(path)) return new Leaderboard(path: path);
        var entries = JsonSerializer.Deserialize<List<LeaderboardEntry>>(File.ReadAllText(path), GameData.JsonOptions) ?? [];
        return new Leaderboard(entries, path);
    }

    // Adds a run, saves (if file-backed) and reports where it landed.
    public Placement Add(LeaderboardEntry entry)
    {
        int index = _entries.FindIndex(e => Order.Compare(entry, e) < 0);
        if (index < 0) index = _entries.Count;
        _entries.Insert(index, entry);
        Save();
        return PlacementAt(index);
    }

    /// <summary>Where a run would land if it ended now, without adding or saving it (the results screen between matches).</summary>
    public Placement Preview(LeaderboardEntry entry) => new Leaderboard(_entries).Add(entry);

    public IReadOnlyList<LeaderboardEntry> Top(int n) => _entries.Take(n).ToList();

    // Only runs from one day, for a "Today's best" board that gives late visitors a fair shot.
    public IReadOnlyList<LeaderboardEntry> TopOn(DateOnly dayUtc, int n) =>
        _entries.Where(e => DateOnly.FromDateTime(e.PlayedAtUtc) == dayUtc).Take(n).ToList();

    private Placement PlacementAt(int index)
    {
        var entry = _entries[index];
        int others = _entries.Count - 1;
        int beaten = _entries.Count - 1 - index;
        var next = index > 0 ? _entries[index - 1] : null;
        int from = Math.Max(0, index - 2);
        int to = Math.Min(_entries.Count, index + 3);
        return new Placement(
            Rank: index + 1,
            Total: _entries.Count,
            Entry: entry,
            PercentBeaten: others == 0 ? 1.0 : beaten / (double)others,
            NextUp: next,
            PointsToNext: next is null ? 0 : next.Score - entry.Score + 1,
            Neighbourhood: _entries.GetRange(from, to - from));
    }

    private void Save()
    {
        if (_path is null) return;
        // Write to a temp file and swap it in, so a crash mid-write can't wipe the day's leaderboard.
        string tmp = _path + ".tmp";
        File.WriteAllText(tmp, JsonSerializer.Serialize(_entries, GameData.JsonOptions));
        File.Move(tmp, _path, overwrite: true);
    }

    // Score descending, then faster run, then earlier run (first to set a score keeps the spot).
    private static readonly Comparer<LeaderboardEntry> Order = Comparer<LeaderboardEntry>.Create((a, b) =>
    {
        int c = b.Score.CompareTo(a.Score);
        if (c != 0) return c;
        c = a.RunSeconds.CompareTo(b.RunSeconds);
        return c != 0 ? c : a.PlayedAtUtc.CompareTo(b.PlayedAtUtc);
    });
}
