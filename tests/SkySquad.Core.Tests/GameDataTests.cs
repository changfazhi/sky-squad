using SkySquad.Core.Data;
using SkySquad.Core.Models;

namespace SkySquad.Core.Tests;

public class GameDataTests
{
    [Fact]
    public void EmbeddedData_Loads()
    {
        var data = GameData.LoadEmbedded();
        Assert.InRange(data.Heroes.Count, 12, 16);
        Assert.Equal(8, data.Stages.Stages.Count);
        Assert.NotEmpty(data.Cards);
        Assert.Equal(3, data.Sim.Curves[PowerCurve.Late].Length);
    }

    [Fact]
    public void RepoDataFolder_MatchesEmbeddedCopy()
    {
        // Guards the SKYSQUAD_DATA_DIR override path: loading /data from disk must give the same values.
        string dir = Path.Combine(FindRepoRoot(), "data");
        var disk = GameData.LoadFromDirectory(dir);
        var embedded = GameData.LoadEmbedded();
        string Json(object o) => System.Text.Json.JsonSerializer.Serialize(o, GameData.JsonOptions);
        Assert.Equal(Json(embedded.Heroes), Json(disk.Heroes));
        Assert.Equal(Json(embedded.Stages), Json(disk.Stages));
        Assert.Equal(Json(embedded.Sim), Json(disk.Sim));
    }

    [Fact]
    public void NoRiotNames_InData()
    {
        // Cheap guard for the hackathon's no-Riot-IP rule. Extend as needed.
        string dir = Path.Combine(FindRepoRoot(), "data");
        foreach (var file in Directory.GetFiles(dir, "*.json"))
        {
            string text = File.ReadAllText(file);
            Assert.True(BannedNames.FindIn(text, BannedNames.Riot) is null, $"{Path.GetFileName(file)} contains '{BannedNames.FindIn(text, BannedNames.Riot)}'.");
        }
    }

    [Fact]
    public void NoChampionNames_InDataOrGameText()
    {
        // Phase 6b decision: heroes get meme flavour, never a champion name (CLAUDE.md §0b).
        string root = FindRepoRoot();
        var files = Directory.GetFiles(Path.Combine(root, "data"), "*.json")
            .Concat(Directory.GetFiles(Path.Combine(root, "game", "scripts"), "*.cs", SearchOption.AllDirectories));
        foreach (var file in files)
        {
            string text = File.ReadAllText(file);
            Assert.True(BannedNames.FindIn(text, BannedNames.Champions) is null, $"{Path.GetFileName(file)} contains the champion name '{BannedNames.FindIn(text, BannedNames.Champions)}'.");
        }
    }

    internal static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "Sky Squad.slnx"))) dir = dir.Parent;
        return dir?.FullName ?? throw new DirectoryNotFoundException("Repo root not found.");
    }
}
