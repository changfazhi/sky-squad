using Godot;
using SkySquad.Core.Models;

namespace SkySquad.Game.Battle;

/// <summary>A team's sprite colours: armour (main/dark/light), trim, and an emblem colour.</summary>
public sealed record TeamPalette(Color Main, Color Dark, Color Light, Color Trim, Color Emblem)
{
    public static TeamPalette Of(Color main, Color trim) =>
        new(main, main.Darkened(0.42f), main.Lightened(0.35f), trim, trim);
}

/// <summary>
/// Original pixel art, drawn in code at load time (no image files, nothing ripped): chibi units with a
/// class silhouette (Tank shield, Mage hat, Marksman crossbow...), a per-hero hair/accent colour and a team
/// palette, plus props (towers, cores, objectives) and effect sprites. Every sprite gets a 1-px dark outline and
/// simple bottom-right shading, which is most of what makes it read as pixel art. Textures are cached.
/// </summary>
public static partial class PixelArt
{
    public const int UnitW = 44, UnitH = 52;
    private static readonly Color Outline = new("141420");
    private static readonly Color Clear = new(0, 0, 0, 0);
    private static readonly Color Metal = new("c9d3e0");
    private static readonly Color Wood = new("8a5a35");
    private static readonly Color Eye = new("1b1b2e");
    private static readonly Color[] Skins = [new("ffd9b8"), new("f2c29b"), new("d9a37a"), new("b07a52"), new("8a5a3c")];

    private static readonly Dictionary<string, ImageTexture> Cache = new();

    public static readonly TeamPalette Cloud9 = new(new("3fb6ff"), new("1b6fb3"), new("a8e4ff"), new("ffffff"), new("ffffff"));
    /// <summary>Pizza Delivery uniform: delivery yellow with a red trim and cap (still clearly not a rival red).</summary>
    public static readonly TeamPalette Pizza = new(new("ffc23a"), new("b9771a"), new("ffe39a"), new("e03a2f"), new("e03a2f"));
    private static readonly Color PizzaCap = new("e03a2f");

    /// <summary>Parody rival colours (a nod to the real team's colours; names come from rosters.json).</summary>
    public static TeamPalette Rival(string teamName) => teamName switch
    {
        "Tea One" => TeamPalette.Of(new("e2303c"), new("2a2a33")),
        "G3 Samurai" => TeamPalette.Of(new("4a4a58"), new("ffffff")),
        "Frantic" => TeamPalette.Of(new("ff8a1f"), new("2a2a33")),
        "Team Solid" => TeamPalette.Of(new("2b4fa8"), new("e8eef8")),
        "Team Solo Bot" => TeamPalette.Of(new("dedede"), new("2a2a33")),
        "99 Thieves" => TeamPalette.Of(new("d43333"), new("f5f5f5")),
        "FlyQueso" => TeamPalette.Of(new("2fa84f"), new("1a1a1a")),
        "Billy Billy Gaming" => TeamPalette.Of(new("9b5de5"), new("f5f5f5")),
        "Gen.Z" => TeamPalette.Of(new("c9a227"), new("1a1a1a")),
        _ => Generic[(int)(Hash(teamName) % (uint)Generic.Length)],
    };

    private static readonly TeamPalette[] Generic =
    [
        TeamPalette.Of(new("e0484f"), new("f2f2f2")), TeamPalette.Of(new("e07a2f"), new("2a2a33")),
        TeamPalette.Of(new("a04fd6"), new("f2f2f2")), TeamPalette.Of(new("cf3f7a"), new("2a2a33")),
        TeamPalette.Of(new("7f8a3a"), new("f2f2f2")), TeamPalette.Of(new("8a4a2a"), new("ffd04d")),
    ];

    /// <summary>Hair and accent colour per hero (falls back to a hash so new heroes still get a look).</summary>
    private static (Color Hair, Color Accent) HeroColours(string heroId) => heroId switch
    {
        "granitehorn" => (new("6b5b4b"), new("b0a090")),
        "ironveil" => (new("d8d8e8"), new("7fd1ff")),
        "rustfang" => (new("c4462a"), new("e8903a")),
        "duskmaul" => (new("4b2f6b"), new("a070ff")),
        "nightquill" => (new("2a2a3a"), new("70ffb0")),
        "shadewick" => (new("5a1f4a"), new("ff4fa0")),
        "emberwright" => (new("ff6a2a"), new("ffcf3a")),
        "frostlace" => (new("bfe8ff"), new("5fc8ff")),
        "stormglass" => (new("3a4a8a"), new("ffe94a")),
        "skyhook" => (new("e8c070"), new("4fd0ff")),
        "quickbolt" => (new("ffd04d"), new("ff6a2a")),
        "longshot" => (new("5a3a2a"), new("9adf5a")),
        "petalwind" => (new("ff9ac8"), new("ffffff")),
        "halcyon" => (new("f0e0a0"), new("7fffd0")),
        _ => (Color.FromHsv(Hash(heroId) % 360 / 360f, 0.55f, 0.75f), Color.FromHsv((Hash(heroId) + 120) % 360 / 360f, 0.6f, 1f)),
    };

    // ------------------------------------------------------------------ units

    /// <summary>A unit facing right. <paramref name="attack"/> = weapon thrust pose. Flip the sprite for the right-hand team.</summary>
    public static ImageTexture Unit(Hero hero, TeamPalette team, string handle, bool attack, bool pizza = false)
    {
        bool crown = Crowned(handle);
        string key = $"u|{hero.Id}|{team}|{Hash(handle) % (uint)Skins.Length}|{attack}|{pizza}|{crown}";
        if (Cache.TryGetValue(key, out var cached)) return cached;
        var img = DrawUnit(hero, pizza ? Pizza : team, Skins[Hash(handle) % (uint)Skins.Length], attack, pizza, crown);
        return Cache[key] = ImageTexture.CreateFromImage(img);
    }

    /// <summary>The unit's head and shoulders, for the player panels and the Sky Burst cut-in.</summary>
    public static ImageTexture Portrait(Hero hero, TeamPalette team, string handle, bool pizza = false)
    {
        bool crown = Crowned(handle);
        string key = $"p|{hero.Id}|{team}|{Hash(handle) % (uint)Skins.Length}|{pizza}|{crown}";
        if (Cache.TryGetValue(key, out var cached)) return cached;
        var img = DrawUnit(hero, pizza ? Pizza : team, Skins[Hash(handle) % (uint)Skins.Length], attack: false, pizza, crown);
        var crop = img.GetRegion(new Rect2I(3, 2, 32, 32));
        return Cache[key] = ImageTexture.CreateFromImage(crop);
    }

    /// <summary>The Grand Final boss (Tea One's parody mid, DemonKing) wears a gold crown everywhere he's drawn.</summary>
    public static bool Crowned(string handle) => handle == "DemonKing";

    private static Image DrawUnit(Hero hero, TeamPalette team, Color skin, bool attack, bool pizza, bool crown = false)
    {
        var c = new Canvas(UnitW, UnitH);
        var (hair, accent) = HeroColours(hero.Id);
        const int oy = 4; // headroom for hats and the pizza box
        int ax = attack ? 6 : 0, ay = attack ? -3 : 0; // weapon thrust
        int lean = attack ? 2 : 0;

        // Back arm and back items.
        if (hero.Class == HeroClass.Enchanter) c.Rect(9, 11 + oy, 4, 18, hair); // long hair down the back
        if (hero.Class == HeroClass.Assassin) c.Rect(7, 24 + oy, 4, 10, team.Dark); // cape tail
        c.Rect(10, 25 + oy, 3, 8, team.Dark);
        c.Rect(10, 33 + oy, 3, 2, skin);
        if (hero.Class == HeroClass.Assassin) c.Rect(5, 34 + oy, 6, 1, Metal); // off-hand dagger

        // Legs and boots.
        c.Rect(13, 37 + oy, 4, 6, team.Dark);
        c.Rect(20, 37 + oy, 4, 6, team.Dark);
        c.Rect(12, 42 + oy, 5, 3, Outline.Lightened(0.15f));
        c.Rect(20, 42 + oy, 6, 3, Outline.Lightened(0.15f));

        // Torso with a trim belt and an emblem.
        c.Rect(12, 24 + oy, 13, 13, team.Main);
        c.Rect(12, 24 + oy, 13, 2, team.Light);
        c.Rect(12, 33 + oy, 13, 2, team.Trim);
        c.Rect(17 + lean, 27 + oy, 3, 3, team.Emblem);
        if (hero.Class is HeroClass.Tank or HeroClass.Bruiser) // shoulder pads
        {
            c.Rect(10, 23 + oy, 5, 3, hero.Class == HeroClass.Tank ? Metal : accent);
            c.Rect(22, 23 + oy, 5, 3, hero.Class == HeroClass.Tank ? Metal : accent);
        }
        if (hero.Class == HeroClass.Mage || hero.Class == HeroClass.Enchanter) // robe skirt
            c.Rect(11, 34 + oy, 15, 5, hero.Class == HeroClass.Mage ? team.Dark : team.Light);

        // Head.
        int hx = 18 + lean, hy = 15 + oy;
        c.Ellipse(hx, hy, 10, 9.5f, skin);
        // Hair cap + fringe (most classes), with the back of the head (left) covered.
        c.Ellipse(hx, hy - 3, 10.5f, 7.5f, hair, maxY: hy - 2);
        c.Rect(hx - 10, hy - 4, 4, 11, hair);
        c.Rect(hx + 2, hy - 3, 6, 2, hair);
        // Eyes (facing right), a highlight, and a mouth.
        c.Rect(hx + 2, hy - 1, 2, 4, Eye);
        c.Rect(hx + 6, hy - 1, 2, 4, Eye);
        c.Px(hx + 2, hy - 1, Colors.White);
        c.Px(hx + 6, hy - 1, Colors.White);
        c.Rect(hx + 4, hy + 5, 2, 1, skin.Darkened(0.35f));
        c.Px(hx - 1, hy + 3, skin.Darkened(0.12f)); // cheek

        // Class headgear.
        switch (hero.Class)
        {
            case HeroClass.Tank:
                c.Ellipse(hx, hy - 4, 11, 7, Metal, maxY: hy - 3);
                c.Rect(hx - 11, hy - 4, 3, 10, Metal);
                c.Rect(hx - 2, hy - 13, 4, 3, team.Main); // crest
                break;
            case HeroClass.Bruiser:
                c.Rect(hx - 10, hy - 5, 20, 2, team.Trim); // headband
                c.Px(hx - 6, hy - 12, hair); c.Px(hx - 2, hy - 13, hair); c.Px(hx + 2, hy - 12, hair); // spikes
                c.Rect(hx - 11, hy - 6, 2, 3, accent); // band tails
                break;
            case HeroClass.Assassin:
                c.Ellipse(hx - 1, hy - 1, 11, 10.5f, team.Dark, maxY: hy - 2);
                c.Rect(hx - 11, hy - 2, 4, 11, team.Dark);
                c.Rect(hx - 1, hy + 3, 10, 4, accent); // mask
                break;
            case HeroClass.Mage:
                c.Rect(hx - 12, hy - 5, 24, 2, team.Dark); // brim
                c.Triangle(hx - 8, hy - 5, hx + 7, hy - 5, hx - 5, hy - 17, team.Dark);
                c.Rect(hx - 7, hy - 7, 13, 1, accent);
                c.Px(hx - 5, hy - 17, accent);
                break;
            case HeroClass.Marksman:
                c.Ellipse(hx, hy - 4, 10.5f, 6, team.Main, maxY: hy - 3);
                c.Rect(hx + 4, hy - 4, 9, 2, team.Dark); // visor
                c.Rect(hx + 1, hy - 8, 3, 2, team.Trim);
                break;
            case HeroClass.Enchanter:
                for (int i = -8; i <= 8; i += 4) c.Px(hx + i, hy - 9 + Math.Abs(i) / 3, accent); // flower crown
                c.Px(hx - 6, hy - 9, Colors.White); c.Px(hx + 2, hy - 10, Colors.White);
                break;
        }
        if (crown) DrawCrown(c, hx, hy);

        // Front arm, then the weapon.
        c.Rect(23 + ax / 2, 26 + oy + ay / 2, 3, 7, team.Main);
        int handX = 24 + ax, handY = 33 + oy + ay;
        switch (hero.Class)
        {
            case HeroClass.Tank:
                c.Rect(25 + ax / 2, 20 + oy, 11, 18, Metal); // tower shield
                c.Rect(26 + ax / 2, 21 + oy, 9, 16, team.Main);
                c.Rect(28 + ax / 2, 25 + oy, 5, 6, team.Emblem);
                break;
            case HeroClass.Bruiser:
                c.Rect(handX + 2, handY - 20, 2, 26, Wood);
                c.Ellipse(handX + 7, handY - 16, 5, 6, Metal, minX: handX + 4);
                c.Rect(handX + 4, handY - 17, 2, 3, Metal.Darkened(0.3f));
                break;
            case HeroClass.Assassin:
                c.Rect(handX + 1, handY, 9, 2, Metal);
                c.Px(handX + 10, handY, Metal);
                c.Rect(handX, handY - 1, 2, 4, accent);
                break;
            case HeroClass.Mage:
                c.Rect(handX + 3, handY - 28, 2, 37, Wood);
                c.Ellipse(handX + 4, handY - 30, 3.5f, 3.5f, accent);
                c.Px(handX + 3, handY - 31, Colors.White);
                break;
            case HeroClass.Marksman:
                c.Rect(handX - 2, handY - 3, 16, 3, Outline.Lightened(0.3f)); // crossbow
                c.Rect(handX + 10, handY - 8, 2, 13, Wood);
                c.Rect(handX + 12, handY - 2, 4, 1, accent);
                break;
            case HeroClass.Enchanter:
                c.Rect(handX + 3, handY - 12, 2, 14, Colors.White);
                c.Star(handX + 4, handY - 15, accent);
                break;
        }
        c.Rect(handX, handY - 1, 3, 3, skin);

        if (pizza)
        {
            // Pizza Delivery: delivery cap + the box balanced on the head.
            c.Rect(hx - 9, hy - 8, 18, 4, PizzaCap);
            c.Rect(hx + 5, hy - 5, 7, 2, PizzaCap.Darkened(0.4f));
            int by = hy - 13;
            c.Rect(hx - 10, by, 22, 5, new Color("e8c590"));
            c.Rect(hx - 10, by, 22, 1, new Color("f7e2b8"));
            c.Rect(hx - 4, by + 2, 10, 1, PizzaCap);
        }

        c.Shade();
        c.Outline(Outline);
        return c.Image;
    }

    // ------------------------------------------------------------------ props and effects

    /// <summary>A lane tower; <paramref name="towersLeft"/> 3 = intact, 2/1 = cracked, 0 = rubble.</summary>
    public static ImageTexture Tower(TeamPalette team, int towersLeft) => Cached($"tower|{team}|{towersLeft}", () =>
    {
        var c = new Canvas(16, 34);
        var stone = new Color("8d93a6");
        if (towersLeft <= 0)
        {
            c.Rect(2, 27, 12, 6, stone.Darkened(0.2f));
            c.Rect(4, 24, 5, 3, stone);
            c.Px(11, 25, team.Main);
        }
        else
        {
            c.Rect(3, 10, 10, 23, stone);
            c.Rect(3, 10, 2, 23, stone.Lightened(0.2f));
            c.Rect(1, 30, 14, 3, stone.Darkened(0.25f));
            c.Rect(2, 7, 12, 3, team.Main);
            c.Ellipse(8, 4, 3.5f, 3.5f, team.Light);
            c.Px(7, 3, Colors.White);
            if (towersLeft <= 2) { c.Px(6, 16, Clear); c.Px(7, 17, Clear); c.Px(8, 18, Clear); c.Px(9, 21, Clear); }
            if (towersLeft <= 1) { c.Rect(9, 12, 4, 3, Clear); c.Px(5, 24, Clear); c.Px(6, 25, Clear); c.Px(10, 26, Clear); }
        }
        c.Shade();
        c.Outline(Outline);
        return c.Image;
    });

    /// <summary>The base crystal each team defends.</summary>
    public static ImageTexture Core(TeamPalette team) => Cached($"core|{team}", () =>
    {
        var c = new Canvas(22, 34);
        c.Rect(3, 28, 16, 5, new Color("5b6070"));
        c.Triangle(11, 2, 3, 16, 19, 16, team.Light);
        c.Triangle(3, 16, 19, 16, 11, 28, team.Main);
        c.Rect(10, 6, 2, 16, Colors.White);
        c.Shade();
        c.Outline(Outline);
        return c.Image;
    });

    public static ImageTexture Objective(ObjectiveKind kind) => Cached($"obj|{kind}", () =>
    {
        if (kind == ObjectiveKind.Thunderbird)
        {
            var c = new Canvas(28, 20);
            var body = new Color("ffd84a");
            c.Ellipse(13, 11, 6, 4, body);
            c.Triangle(8, 9, 1, 2, 12, 8, new Color("ffef9a")); // wings
            c.Triangle(16, 8, 26, 2, 18, 10, new Color("ffef9a"));
            c.Ellipse(19, 8, 3, 3, body);
            c.Rect(22, 8, 3, 1, new Color("ff8a1f")); // beak
            c.Px(20, 7, Eye);
            c.Triangle(7, 12, 2, 17, 9, 14, new Color("3fb6ff")); // lightning tail
            c.Shade();
            c.Outline(Outline);
            return c.Image;
        }
        else
        {
            var c = new Canvas(48, 30);
            var scale = new Color("3fa89b");
            c.Ellipse(10, 22, 7, 5, scale);
            c.Ellipse(22, 18, 7, 6, scale);
            c.Ellipse(34, 12, 7, 7, scale);
            c.Rect(36, 6, 9, 7, scale); // head
            c.Rect(42, 11, 5, 2, new Color("f2f2f2")); // fangs
            c.Px(40, 8, new Color("ff4a4a"));
            for (int x = 6; x < 36; x += 5) c.Px(x, 16 - (x - 6) / 4, new Color("a7fff0")); // spines
            c.Shade();
            c.Outline(Outline);
            return c.Image;
        }
    });

    public static ImageTexture Spark(Color colour) => Cached($"spark|{colour}", () =>
    {
        var c = new Canvas(17, 17);
        for (int i = 0; i <= 8; i++)
        {
            c.Px(8, i, colour); c.Px(8, 16 - i, colour); c.Px(i, 8, colour); c.Px(16 - i, 8, colour);
            if (i >= 3) { c.Px(i, i, colour); c.Px(16 - i, i, colour); c.Px(i, 16 - i, colour); c.Px(16 - i, 16 - i, colour); }
        }
        c.Ellipse(8, 8, 2.5f, 2.5f, Colors.White);
        return c.Image;
    });

    public static ImageTexture Shadow() => Cached("shadow", () =>
    {
        var c = new Canvas(26, 7);
        c.Ellipse(13, 3, 12, 3, new Color(0, 0, 0, 0.35f));
        return c.Image;
    });

    /// <summary>
    /// The SMITE DUEL spell icon (32×32): an original design, not Riot's Smite art. A Cloud9-blue framed tile with a
    /// storm cloud on top and a gold bolt striking down into a white burst, so it reads as "strike from the sky".
    /// </summary>
    public static ImageTexture SmiteIcon() => Cached("smite-icon", () =>
    {
        var c = new Canvas(32, 32);
        var frame = new Color("3fb6ff");
        var frameDark = new Color("1b6fb3");
        var bg = new Color("0e1a33");
        var bgLight = new Color("18305a");
        c.Rect(0, 0, 32, 32, frameDark);
        c.Rect(1, 1, 30, 30, frame);
        c.Rect(3, 3, 26, 26, bg);
        for (int y = 3; y < 16; y++) c.Rect(3, y, 26, 1, bgLight.Lerp(bg, (y - 3) / 13f));
        // Storm cloud.
        var cloud = new Color("c9d8ee");
        var cloudShade = new Color("8ea3c4");
        c.Ellipse(10, 7, 5, 3.5f, cloudShade);
        c.Ellipse(16, 6, 6, 4, cloudShade);
        c.Ellipse(22, 7.5f, 4.5f, 3, cloudShade);
        c.Ellipse(10, 6, 5, 3, cloud);
        c.Ellipse(16, 5, 6, 3.5f, cloud);
        c.Ellipse(22, 6.5f, 4.5f, 2.5f, cloud);
        // The bolt: a zig-zag from the cloud down to the ground, gold with a light core.
        var gold = new Color("ffcf3a");
        var goldDark = new Color("c98a12");
        var core = new Color("fff6c8");
        int[][] bolt = [[17, 10], [18, 10], [16, 11], [17, 11], [15, 12], [16, 12], [14, 13], [15, 13], [13, 14], [14, 14],
            [13, 15], [14, 15], [15, 15], [16, 15], [17, 15], [16, 16], [17, 16], [15, 17], [16, 17], [14, 18], [15, 18],
            [13, 19], [14, 19], [12, 20], [13, 20], [12, 21]];
        foreach (var p in bolt)
        {
            c.Px(p[0] + 1, p[1], goldDark);
            c.Px(p[0] - 1, p[1], gold);
        }
        foreach (var p in bolt) c.Px(p[0], p[1], core);
        // Impact burst.
        var burst = new Color("ffffff");
        c.Ellipse(12, 24, 3, 2, gold);
        c.Ellipse(12, 24, 1.6f, 1.1f, burst);
        foreach (var (dx, dy) in new[] { (-5, 0), (5, 0), (-4, -3), (4, -3), (0, -4), (-3, 3), (3, 3) })
            c.Px(12 + dx, 24 + dy, gold);
        c.Rect(4, 27, 24, 1, goldDark.Darkened(0.4f));
        return c.Image;
    });

    /// <summary>An original gold crown (five points, red and blue gems) sitting on top of whatever headgear is there.</summary>
    private static void DrawCrown(Canvas c, int hx, int hy)
    {
        var gold = new Color("ffcf3a");
        var goldDark = new Color("b97d10");
        var goldLight = new Color("fff0a0");
        int top = hy - 17, band = hy - 10;
        c.Rect(hx - 9, band, 18, 4, gold);           // band
        c.Rect(hx - 9, band + 3, 18, 1, goldDark);   // band shadow
        c.Rect(hx - 9, top + 2, 18, band - top - 2, gold);
        // Five points with the gaps cut out between them.
        for (int i = 0; i < 4; i++)
        {
            int gx = hx - 7 + i * 4;
            c.Rect(gx, top + 2, 2, 3, Clear);
            c.Px(gx, top + 5, goldDark); c.Px(gx + 1, top + 5, goldDark);
        }
        for (int i = 0; i < 5; i++) c.Px(hx - 9 + i * 4 + 1, top + 1, goldLight); // point tips
        c.Rect(hx - 9, top + 2, 1, band - top + 2, goldLight);                      // left highlight
        // Gems on the band.
        c.Rect(hx - 1, band + 1, 2, 2, new Color("e2303c"));
        c.Px(hx - 6, band + 1, new Color("3fb6ff")); c.Px(hx + 5, band + 1, new Color("3fb6ff"));
    }

    /// <summary>A 1-px square, for confetti and debris.</summary>
    public static ImageTexture Pixel() => Cached("pixel", () =>
    {
        var c = new Canvas(1, 1);
        c.Px(0, 0, Colors.White);
        return c.Image;
    });

    private static ImageTexture Cached(string key, Func<Image> draw)
    {
        if (!Cache.TryGetValue(key, out var tex)) Cache[key] = tex = ImageTexture.CreateFromImage(draw());
        return tex;
    }

    /// <summary>Stable string hash (FNV-1a), so the same handle always gets the same skin tone on every machine.</summary>
    public static uint Hash(string s)
    {
        uint h = 2166136261;
        foreach (char ch in s) h = (h ^ ch) * 16777619;
        return h;
    }

    /// <summary>A tiny raster helper over a Godot Image (clipped writes, filled shapes, shading, outline).</summary>
    private sealed class Canvas
    {
        public readonly Image Image;
        private readonly int _w, _h;

        public Canvas(int w, int h)
        {
            _w = w;
            _h = h;
            Image = Image.CreateEmpty(w, h, false, Image.Format.Rgba8);
            Image.Fill(Clear);
        }

        public void Px(int x, int y, Color c)
        {
            if (x >= 0 && y >= 0 && x < _w && y < _h) Image.SetPixel(x, y, c);
        }

        public void Rect(int x, int y, int w, int h, Color c)
        {
            for (int j = y; j < y + h; j++)
            for (int i = x; i < x + w; i++) Px(i, j, c);
        }

        public void Ellipse(float cx, float cy, float rx, float ry, Color c, float maxY = float.MaxValue, float minX = float.MinValue)
        {
            for (int y = (int)(cy - ry - 1); y <= (int)(cy + ry + 1); y++)
            for (int x = (int)(cx - rx - 1); x <= (int)(cx + rx + 1); x++)
            {
                float dx = (x + 0.5f - cx - 0.5f) / rx, dy = (y + 0.5f - cy - 0.5f) / ry;
                if (dx * dx + dy * dy <= 1f && y <= maxY && x >= minX) Px(x, y, c);
            }
        }

        public void Triangle(int x1, int y1, int x2, int y2, int x3, int y3, Color c)
        {
            int minX = Math.Min(x1, Math.Min(x2, x3)), maxX = Math.Max(x1, Math.Max(x2, x3));
            int minY = Math.Min(y1, Math.Min(y2, y3)), maxY = Math.Max(y1, Math.Max(y2, y3));
            for (int y = minY; y <= maxY; y++)
            for (int x = minX; x <= maxX; x++)
            {
                float d1 = Sign(x, y, x1, y1, x2, y2), d2 = Sign(x, y, x2, y2, x3, y3), d3 = Sign(x, y, x3, y3, x1, y1);
                bool neg = d1 < 0 || d2 < 0 || d3 < 0, pos = d1 > 0 || d2 > 0 || d3 > 0;
                if (!(neg && pos)) Px(x, y, c);
            }
        }

        private static float Sign(int px, int py, int ax, int ay, int bx, int by) => (px - bx) * (ay - by) - (ax - bx) * (py - by);

        public void Star(int cx, int cy, Color c)
        {
            Rect(cx - 1, cy - 1, 3, 3, c);
            Px(cx, cy - 3, c); Px(cx, cy - 2, c); Px(cx, cy + 2, c); Px(cx - 3, cy, c); Px(cx - 2, cy, c); Px(cx + 2, cy, c); Px(cx + 3, cy, c);
            Px(cx, cy, Colors.White);
        }

        /// <summary>Alpha-blends another image in at (x, y), optionally mirrored.</summary>
        public void Blit(Image src, int x, int y, bool flip = false)
        {
            int w = src.GetWidth(), h = src.GetHeight();
            for (int j = 0; j < h; j++)
            for (int i = 0; i < w; i++)
            {
                var col = src.GetPixel(flip ? w - 1 - i : i, j);
                if (col.A < 0.5f) continue;
                Px(x + i, y + j, col);
            }
        }

        private bool Solid(int x, int y) => x >= 0 && y >= 0 && x < _w && y < _h && Image.GetPixel(x, y).A > 0.5f;

        /// <summary>Darkens pixels whose lower-right neighbour is empty: cheap form shading with a light from the top left.</summary>
        public void Shade()
        {
            var dark = new List<Vector2I>();
            for (int y = 0; y < _h; y++)
            for (int x = 0; x < _w; x++)
                if (Solid(x, y) && (!Solid(x + 1, y) || !Solid(x, y + 1))) dark.Add(new Vector2I(x, y));
            foreach (var p in dark)
            {
                var col = Image.GetPixel(p.X, p.Y);
                Image.SetPixel(p.X, p.Y, new Color(col.Darkened(0.22f), col.A));
            }
        }

        /// <summary>A 1-px outline around every opaque shape (4-neighbourhood).</summary>
        public void Outline(Color c)
        {
            var edge = new List<Vector2I>();
            for (int y = 0; y < _h; y++)
            for (int x = 0; x < _w; x++)
                if (!Solid(x, y) && (Solid(x - 1, y) || Solid(x + 1, y) || Solid(x, y - 1) || Solid(x, y + 1))) edge.Add(new Vector2I(x, y));
            foreach (var p in edge) Image.SetPixel(p.X, p.Y, c);
        }
    }
}
