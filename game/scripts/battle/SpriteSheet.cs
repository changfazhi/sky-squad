using Godot;
using SkySquad.Core.Data;
using SkySquad.Core.Models;

namespace SkySquad.Game.Battle;

/// <summary>Dev tool (<c>-- --sprite-sheet out.png</c>): every hero as Cloud9 (idle + attack), as a rival, plus the Pizza Delivery skin, props, legend outfits and the cloud wordmark, scaled ×4.</summary>
public static class SpriteSheet
{
    public static void Write(GameData data, string path)
    {
        const int s = 4, cellW = PixelArt.UnitW + 4, cellH = PixelArt.UnitH + 4;
        var heroes = data.Heroes;
        var rival = PixelArt.Rival("Tea One");
        int cols = 5, rows = heroes.Count + 1 + 2 + 1;
        var sheet = Image.CreateEmpty(cols * cellW, rows * cellH, false, Image.Format.Rgba8);
        sheet.Fill(new Color("2a3550"));
        for (int i = 0; i < heroes.Count; i++)
        {
            var h = heroes[i];
            Blit(sheet, PixelArt.Unit(h, PixelArt.Cloud9, "Sneaky", false), 0, i * cellH);
            Blit(sheet, PixelArt.Unit(h, PixelArt.Cloud9, "Sneaky", true), cellW, i * cellH);
            Blit(sheet, PixelArt.Unit(h, rival, "DemonKing", false), cellW * 2, i * cellH);
            Blit(sheet, PixelArt.Unit(h, PixelArt.Cloud9, "Zven", false, pizza: true), cellW * 3, i * cellH);
            Blit(sheet, PixelArt.Portrait(h, PixelArt.Cloud9, "Sneaky"), cellW * 4, i * cellH);
        }
        int y = heroes.Count * cellH;
        Blit(sheet, PixelArt.Tower(PixelArt.Cloud9, 3), 0, y);
        Blit(sheet, PixelArt.Tower(PixelArt.Cloud9, 1), 18, y);
        Blit(sheet, PixelArt.Tower(rival, 0), 36, y);
        Blit(sheet, PixelArt.Core(PixelArt.Cloud9), cellW, y);
        Blit(sheet, PixelArt.Objective(ObjectiveKind.Thunderbird), cellW * 2, y);
        Blit(sheet, PixelArt.Objective(ObjectiveKind.Leviathan), cellW * 3, y);
        Blit(sheet, PixelArt.Spark(UiStyle.Gold), cellW * 4, y);
        // Phase 6b: legend chibi outfits (two rows), then the cloud wordmark.
        for (int i = 0; i < PixelArt.Outfits.Length; i++)
            Blit(sheet, PixelArt.Legend("Sneaky", PixelArt.Outfits[i]), (i % cols) * cellW, y + cellH * (1 + i / cols));
        Blit(sheet, PixelArt.CloudMark(), 0, y + cellH * 3);
        sheet.Resize(sheet.GetWidth() * s, sheet.GetHeight() * s, Image.Interpolation.Nearest);
        sheet.SavePng(path);
        GD.Print($"[sprite-sheet] wrote {path}");
    }

    /// <summary>Dev tool (<c>-- --scene-sheet out.png</c>): every card cutscene, both frames, ×2.</summary>
    public static void WriteScenes(string path)
    {
        string[] scenes = ["dinner", "vod", "bootcamp", "zen", "highfive", "door", "cosplay", "galaxy", "miracle"];
        string[] squad = ["Fudge", "Blaber", "Jensen", "Sneaky", "Vulcan"];
        int w = PixelArt.SceneW, h = PixelArt.SceneH;
        var sheet = Image.CreateEmpty(w * 2 + 4, scenes.Length * (h + 4), false, Image.Format.Rgba8);
        sheet.Fill(Colors.Black);
        for (int i = 0; i < scenes.Length; i++)
        for (int f = 0; f < 2; f++)
            Blit(sheet, PixelArt.CardScene(scenes[i], squad, f), f * (w + 4), i * (h + 4));
        sheet.Resize(sheet.GetWidth() * 2, sheet.GetHeight() * 2, Image.Interpolation.Nearest);
        sheet.SavePng(path);
        GD.Print($"[scene-sheet] wrote {path}");
    }

    private static void Blit(Image dst, Texture2D tex, int x, int y)
    {
        var img = tex.GetImage();
        dst.BlendRect(img, new Rect2I(0, 0, img.GetWidth(), img.GetHeight()), new Vector2I(x, y));
    }
}
