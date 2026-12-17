using System.Text.RegularExpressions;

namespace SkySquad.Core.Tests;

/// <summary>
/// The name guard lists, shared by every test that checks player-facing text. Rival teams must stay parody
/// (CLAUDE.md §0b) and Riot names stay out (hackathon Category 3 rule). Matched as whole words, case-insensitive.
/// </summary>
internal static class BannedNames
{
    /// <summary>Real non-Cloud9 orgs and players. Cloud9 alumni (gamer tags) are allowed.</summary>
    public static readonly string[] RealRivals =
    [
        "T1", "SKT", "SK Telecom", "G2", "Fnatic", "Team Liquid", "Liquid", "TSM", "Team SoloMid", "Gen.G", "GenG",
        "DRX", "JD Gaming", "JDG", "Bilibili", "BLG", "Weibo", "100 Thieves", "FlyQuest", "Evil Geniuses", "Dignitas",
        "Faker", "Caps", "Doublelift", "Bjergsen", "Rekkles", "Chovy", "Uzi",
    ];

    /// <summary>Riot league, event, objective and map names.</summary>
    public static readonly string[] Riot =
        ["LCS", "LEC", "LCK", "LPL", "NACL", "MSI", "Worlds", "First Stand", "Baron", "Dragon", "Nexus", "Rift Herald", "Summoner", "Sivir"];

    public static IEnumerable<string> All => RealRivals.Concat(Riot);

    /// <summary>The banned name <paramref name="text"/> contains, or null.</summary>
    public static string? FindIn(string text, IEnumerable<string>? list = null) =>
        (list ?? All).FirstOrDefault(word => Regex.IsMatch(text, $@"\b{Regex.Escape(word)}\b", RegexOptions.IgnoreCase));
}
