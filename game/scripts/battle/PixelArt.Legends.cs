using Godot;

namespace SkySquad.Game.Battle;

/// <summary>
/// Legend chibi tributes (Phase 6b): original pixel chibis in Cloud9 blue, labelled with a Cloud9 alumnus's gamer tag
/// elsewhere. Only the outfit and props say who it is (Sneaky's cosplays, Hai's captain hat, Meteos's farm gear…);
/// faces are the same generic chibi face as every unit, never a likeness of the real person.
/// </summary>
public static partial class PixelArt
{
    /// <summary>Outfits a legend can wear (rosters.json "outfit"); unknown names fall back to the jersey.</summary>
    public static readonly string[] Outfits = ["jersey", "maid", "cat", "wizard", "pizza", "captain", "farmer", "viking", "professor", "chef"];

    /// <summary>Sneaky's title-screen wardrobe, rotated every few seconds.</summary>
    public static readonly string[] CosplayRotation = ["maid", "cat", "wizard", "pizza"];

    private static readonly Color[] HairTones = [new("2a1d17"), new("5b3a24"), new("1d1d28"), new("a66a3a"), new("d9b25a")];

    /// <summary>A full-body legend chibi facing right (44×52), or its head and shoulders (32×32) with <paramref name="portrait"/>.</summary>
    public static ImageTexture Legend(string handle, string outfit, bool portrait = false)
    {
        string key = $"legend|{handle}|{outfit}|{portrait}";
        if (Cache.TryGetValue(key, out var cached)) return cached;
        var img = DrawLegend(handle, outfit);
        if (portrait) img = img.GetRegion(new Rect2I(3, 2, 32, 32));
        return Cache[key] = ImageTexture.CreateFromImage(img);
    }

    private static Image DrawLegend(string handle, string outfit)
    {
        var c = new Canvas(UnitW, UnitH);
        var skin = Skins[Hash(handle) % (uint)Skins.Length];
        var hair = HairTones[Hash(handle + "h") % (uint)HairTones.Length];
        var team = Cloud9;
        const int oy = 4;
        int hx = 18, hy = 15 + oy;

        Color body = team.Main, trim = team.Trim, legs = team.Dark;
        switch (outfit)
        {
            case "maid": body = new Color("1d1d28"); legs = new Color("1d1d28"); trim = Colors.White; break;
            case "wizard": body = new Color("5a3fb0"); legs = new Color("3a2878"); trim = Gold; break;
            case "pizza": body = Pizza.Main; trim = PizzaCap; legs = Pizza.Dark; break;
            case "farmer": body = new Color("e8e0d0"); legs = new Color("3d6fb0"); break;
            case "chef": body = Colors.White; trim = new Color("c9d3e0"); legs = new Color("1d1d28"); break;
            case "professor": body = new Color("7a5a3a"); trim = new Color("c9a36a"); legs = new Color("3a3a48"); break;
        }

        // Back arm, legs, boots.
        c.Rect(10, 25 + oy, 3, 8, legs);
        c.Rect(10, 33 + oy, 3, 2, skin);
        c.Rect(13, 37 + oy, 4, 6, legs);
        c.Rect(20, 37 + oy, 4, 6, legs);
        c.Rect(12, 42 + oy, 5, 3, Outline.Lightened(0.15f));
        c.Rect(20, 42 + oy, 6, 3, Outline.Lightened(0.15f));

        // Torso.
        c.Rect(12, 24 + oy, 13, 13, body);
        c.Rect(12, 33 + oy, 13, 2, trim);
        switch (outfit)
        {
            case "maid":
                c.Rect(10, 33 + oy, 17, 6, body); // flared skirt
                c.Rect(14, 26 + oy, 9, 12, Colors.White); // apron
                c.Rect(12, 38 + oy, 13, 1, Colors.White); // petticoat frill
                c.Rect(16, 24 + oy, 5, 2, Colors.White); // collar
                break;
            case "wizard":
                c.Rect(11, 34 + oy, 15, 5, body); // robe
                c.Star(18, 29 + oy, Gold);
                break;
            case "farmer":
                c.Rect(13, 28 + oy, 11, 9, legs); // overalls bib
                c.Px(14, 28 + oy, Gold); c.Px(22, 28 + oy, Gold);
                break;
            case "chef":
                for (int y = 26; y <= 34; y += 4) { c.Px(15, y + oy, Outline); c.Px(21, y + oy, Outline); } // double buttons
                break;
            case "professor":
                c.Rect(16, 24 + oy, 5, 8, Colors.White); // shirt
                c.Rect(18, 25 + oy, 1, 6, new Color("b03a3a")); // tie
                break;
            case "cat":
                c.Rect(17, 26 + oy, 3, 3, team.Emblem);
                c.Rect(16, 24 + oy, 5, 1, new Color("e05a8a")); // collar
                c.Px(18, 25 + oy, Gold); // bell
                break;
            default:
                c.Rect(12, 24 + oy, 13, 2, team.Light);
                c.Rect(17, 27 + oy, 3, 3, team.Emblem); // the jersey's emblem
                break;
        }

        // Head, hair, face (the shared generic chibi face).
        c.Ellipse(hx, hy, 10, 9.5f, skin);
        c.Ellipse(hx, hy - 3, 10.5f, 7.5f, hair, maxY: hy - 2);
        c.Rect(hx - 10, hy - 4, 4, 11, hair);
        c.Rect(hx + 2, hy - 3, 6, 2, hair);
        c.Rect(hx + 2, hy - 1, 2, 4, Eye);
        c.Rect(hx + 6, hy - 1, 2, 4, Eye);
        c.Px(hx + 2, hy - 1, Colors.White);
        c.Px(hx + 6, hy - 1, Colors.White);
        c.Rect(hx + 4, hy + 5, 2, 1, skin.Darkened(0.35f));
        c.Px(hx - 1, hy + 3, new Color("ff9aa8")); // blush

        // Headwear.
        switch (outfit)
        {
            case "maid":
                c.Rect(hx - 8, hy - 9, 16, 2, Colors.White); // frilly headband
                for (int i = -8; i <= 6; i += 2) c.Px(hx + i, hy - 10, Colors.White);
                c.Rect(hx - 12, hy - 2, 3, 3, Colors.White); // bow
                break;
            case "cat":
                c.Triangle(hx - 9, hy - 7, hx - 3, hy - 8, hx - 8, hy - 15, hair);
                c.Triangle(hx + 2, hy - 8, hx + 8, hy - 7, hx + 7, hy - 15, hair);
                c.Px(hx - 7, hy - 11, new Color("ff9aa8")); c.Px(hx + 6, hy - 11, new Color("ff9aa8"));
                break;
            case "wizard":
                c.Rect(hx - 12, hy - 5, 24, 2, body);
                c.Triangle(hx - 8, hy - 5, hx + 7, hy - 5, hx - 5, hy - 17, body);
                c.Star(hx - 2, hy - 10, Gold);
                break;
            case "pizza":
                c.Rect(hx - 9, hy - 8, 18, 4, PizzaCap);
                c.Rect(hx + 5, hy - 5, 7, 2, PizzaCap.Darkened(0.4f));
                c.Rect(hx - 10, hy - 13, 22, 5, new Color("e8c590"));
                c.Rect(hx - 4, hy - 11, 10, 1, PizzaCap);
                break;
            case "captain":
                c.Rect(hx - 10, hy - 9, 20, 5, Colors.White); // captain's hat
                c.Rect(hx - 9, hy - 5, 22, 2, Outline); // brim
                c.Rect(hx - 2, hy - 8, 4, 2, Gold); // badge
                break;
            case "farmer":
                c.Rect(hx - 14, hy - 5, 28, 2, new Color("e8c45a")); // straw hat brim
                c.Ellipse(hx, hy - 8, 7, 4, new Color("e8c45a"), maxY: hy - 4);
                c.Rect(hx - 6, hy - 6, 12, 1, new Color("b03a3a"));
                break;
            case "viking":
                c.Ellipse(hx, hy - 4, 11, 7, Metal, maxY: hy - 3);
                c.Triangle(hx - 11, hy - 5, hx - 8, hy - 6, hx - 14, hy - 14, Colors.White); // horns
                c.Triangle(hx + 8, hy - 6, hx + 11, hy - 5, hx + 14, hy - 14, Colors.White);
                break;
            case "professor":
                c.Rect(hx + 1, hy - 2, 4, 4, Outline); c.Rect(hx + 2, hy - 1, 2, 2, new Color("cfe8ff")); // glasses
                c.Rect(hx + 5, hy - 2, 4, 4, Outline); c.Rect(hx + 6, hy - 1, 2, 2, new Color("cfe8ff"));
                break;
            case "chef":
                c.Rect(hx - 7, hy - 9, 14, 3, Colors.White);
                c.Ellipse(hx, hy - 14, 8, 6, Colors.White);
                break;
            default: // jersey: a gaming headset
                c.Rect(hx - 11, hy - 9, 22, 2, Outline.Lightened(0.25f));
                c.Rect(hx - 12, hy - 3, 4, 6, Outline.Lightened(0.25f));
                c.Rect(hx - 9, hy + 3, 7, 1, Outline.Lightened(0.25f)); // mic
                break;
        }

        // Front arm and prop.
        c.Rect(23, 26 + oy, 3, 7, body);
        int handX = 24, handY = 33 + oy;
        switch (outfit)
        {
            case "maid":
                c.Rect(handX + 1, handY - 4, 9, 1, Metal); // serving tray
                c.Rect(handX + 4, handY - 8, 3, 4, new Color("f2c29b")); // tea
                break;
            case "wizard":
                c.Rect(handX + 3, handY - 26, 2, 34, Wood);
                c.Star(handX + 4, handY - 28, Gold);
                break;
            case "captain":
                c.Triangle(handX + 2, handY - 2, handX + 2, handY + 2, handX + 12, handY - 5, new Color("e8e8f0")); // megaphone
                c.Triangle(handX + 2, handY - 2, handX + 2, handY + 2, handX + 12, handY + 5, new Color("e8e8f0"));
                break;
            case "farmer":
                c.Rect(handX + 3, handY - 22, 2, 30, Wood); // pitchfork
                c.Rect(handX, handY - 24, 8, 1, Metal);
                c.Px(handX, handY - 26, Metal); c.Px(handX + 4, handY - 26, Metal); c.Px(handX + 7, handY - 26, Metal);
                break;
            case "viking":
                c.Rect(handX + 2, handY - 18, 2, 24, Wood); // axe
                c.Ellipse(handX + 7, handY - 15, 5, 6, Metal, minX: handX + 4);
                break;
            case "professor":
                c.Rect(handX + 1, handY - 8, 8, 10, Colors.White); // notepad
                for (int y = handY - 6; y < handY + 1; y += 2) c.Rect(handX + 2, y, 6, 1, new Color("8fa6c8"));
                break;
            case "chef":
                c.Rect(handX + 2, handY - 12, 2, 14, Metal); // ladle
                c.Ellipse(handX + 3, handY - 13, 3, 2, Metal);
                break;
            case "pizza":
                c.Rect(handX, handY - 3, 10, 3, new Color("e8c590"));
                break;
            default:
                c.Rect(handX + 1, handY - 5, 4, 4, Gold); // a little trophy
                c.Rect(handX + 2, handY - 1, 2, 2, Gold.Darkened(0.3f));
                break;
        }
        c.Rect(handX, handY - 1, 3, 3, skin);

        c.Shade();
        c.Outline(Outline);
        return c.Image;
    }

    private static readonly Color Gold = new("ffd04d");

    /// <summary>The title wordmark's cloud: an original puffy pixel cloud in Cloud9 blue (not the real logo).</summary>
    public static ImageTexture CloudMark() => Cached("cloudmark", () =>
    {
        var c = new Canvas(64, 34);
        var fill = new Color("a8e4ff");
        c.Ellipse(20, 20, 12, 10, fill);
        c.Ellipse(34, 14, 14, 12, fill);
        c.Ellipse(48, 21, 11, 9, fill);
        c.Rect(12, 22, 44, 9, fill);
        c.Ellipse(34, 12, 9, 7, Colors.White);
        c.Ellipse(20, 18, 6, 5, Colors.White);
        c.Shade();
        c.Outline(new Color("1b6fb3"));
        return c.Image;
    });
}
