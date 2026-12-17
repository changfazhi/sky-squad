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

    /// <summary>
    /// Every champion name (Phase 6b: heroes keep original names; meme flavour must never name a champion). Twitch is
    /// also a champion, so it isn't listed here: "Twitch chat" is fine in caster lines.
    /// </summary>
    public static readonly string[] Champions = ["Aatrox", "Ahri", "Akali", "Akshan", "Alistar", "Ambessa", "Amumu", "Anivia", "Annie", "Aphelios", "Ashe", "Aurelion", "Aurora", "Azir", "Bard", "Bel'Veth", "Blitzcrank", "Brand", "Braum", "Briar", "Caitlyn", "Camille", "Cassiopeia", "Cho'Gath", "Corki", "Darius", "Diana", "Draven", "Ekko", "Elise", "Evelynn", "Ezreal", "Fiddlesticks", "Fiora", "Fizz", "Galio", "Gangplank", "Garen", "Gnar", "Gragas", "Graves", "Gwen", "Hecarim", "Heimerdinger", "Hwei", "Illaoi", "Irelia", "Ivern", "Janna", "Jarvan", "Jax", "Jayce", "Jhin", "Jinx", "Kai'Sa", "Kalista", "Karma", "Karthus", "Kassadin", "Katarina", "Kayle", "Kayn", "Kennen", "Kha'Zix", "Kindred", "Kled", "Kog'Maw", "K'Sante", "LeBlanc", "Lee Sin", "Leona", "Lillia", "Lissandra", "Lucian", "Lulu", "Lux", "Malphite", "Malzahar", "Maokai", "Master Yi", "Mel", "Milio", "Miss Fortune", "Mordekaiser", "Morgana", "Naafiri", "Nami", "Nasus", "Nautilus", "Neeko", "Nidalee", "Nilah", "Nocturne", "Nunu", "Olaf", "Orianna", "Ornn", "Pantheon", "Poppy", "Pyke", "Qiyana", "Quinn", "Rakan", "Rammus", "Rek'Sai", "Rell", "Renata", "Renekton", "Rengar", "Riven", "Rumble", "Ryze", "Samira", "Sejuani", "Senna", "Seraphine", "Sett", "Shaco", "Shen", "Shyvana", "Singed", "Sion", "Sivir", "Skarner", "Smolder", "Sona", "Soraka", "Swain", "Sylas", "Syndra", "Tahm Kench", "Taliyah", "Talon", "Taric", "Teemo", "Thresh", "Tristana", "Trundle", "Tryndamere", "Twisted Fate", "Udyr", "Urgot", "Varus", "Vayne", "Veigar", "Vel'Koz", "Vex", "Viego", "Viktor", "Vladimir", "Volibear", "Warwick", "Wukong", "Xayah", "Xerath", "Xin Zhao", "Yasuo", "Yone", "Yorick", "Yuumi", "Zac", "Zed", "Zeri", "Ziggs", "Zilean", "Zoe", "Zyra"];

    public static IEnumerable<string> All => RealRivals.Concat(Riot).Concat(Champions);

    /// <summary>The banned name <paramref name="text"/> contains, or null.</summary>
    public static string? FindIn(string text, IEnumerable<string>? list = null) =>
        (list ?? All).FirstOrDefault(word => Regex.IsMatch(text, $@"\b{Regex.Escape(word)}\b", RegexOptions.IgnoreCase));
}
