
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

    /// <summary>Loads the board. A damaged file is set aside (<see cref="SaveFile.Quarantine"/>) instead of crashing the booth.</summary>
    public static Leaderboard Load(string path) => new(SaveFile.Read<List<LeaderboardEntry>>(path) ?? [], path);

    // Adds a run, saves (if file-backed) and reports where it landed.
    public Placement Add(LeaderboardEntry entry)
    {
        int index = _entries.FindIndex(e => Order.Compare(entry, e) < 0);
        if (index < 0) index = _entries.Count;
        _entries.Insert(index, entry);
        Save();
        return PlacementAt(index);
    }

    /// <summary>Removes every run and saves the empty board (the booth's CLEAR LEADERBOARD button). Coach profiles are kept.</summary>
    public void Clear()
    {
        _entries.Clear();
        Save();
    }

    /// <summary>Where a run would land if it ended now, without adding or saving it (the results screen between matches).</summary>
    public Placement Preview(LeaderboardEntry entry) => new Leaderboard(_entries).Add(entry);

    public IReadOnlyList<LeaderboardEntry> Top(int n) => _entries.Take(n).ToList();

    // Only runs from one day, for a "Today's best" board that gives late visitors a fair shot.
    public IReadOnlyList<LeaderboardEntry> TopOn(DateOnly dayUtc, int n) =>
        _entries.Where(e => DateOnly.FromDateTime(e.PlayedAtUtc) == dayUtc).Take(n).ToList();

    /// <summary>Rank (1-based) of <paramref name="entry"/> among the runs of its own UTC day, and how many runs that day has.</summary>
    public (int Rank, int Total) RankOnDay(LeaderboardEntry entry)
    {
        var day = DateOnly.FromDateTime(entry.PlayedAtUtc);
        var today = _entries.Where(e => DateOnly.FromDateTime(e.PlayedAtUtc) == day).ToList();
        int i = today.FindIndex(e => ReferenceEquals(e, entry));
        return (i < 0 ? today.Count + 1 : i + 1, today.Count);
    }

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
        SaveFile.Write(_path, _entries);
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
