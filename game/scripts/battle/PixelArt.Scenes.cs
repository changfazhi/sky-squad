using Godot;

namespace SkySquad.Game.Battle;

/// <summary>
/// Card cutscenes (Phase 6b): a 320×180 pixel scene per training card, two frames each (shown ×4, alternating), with
/// the squad as chibis. Original art drawn in code. Drinks are soft drinks (a family booth).
/// </summary>
public static partial class PixelArt
{
    public const int SceneW = 320, SceneH = 180;

    /// <summary>Which scene a card plays (cards share scenes by theme).</summary>
    public static string SceneFor(string cardId) => cardId switch
    {
        "team-dinner" => "dinner",
        "vod-review" or "analyst-hire" or "macro-drills" => "vod",
        "bootcamp" or "pro-bootcamp" => "bootcamp",
        "sports-psych" => "zen",
        "scrim-block" => "highfive",
        "roster-swap" or "star-signing" => "door",
        "cosplay-stream" => "cosplay",
        "shotcaller-called-it" => "galaxy",
        "last-seed-miracle" => "miracle",
        _ => "highfive",
    };

    /// <summary>One frame (0 or 1) of a card scene, with the squad's handles (up to five) as the chibis.</summary>
    public static ImageTexture CardScene(string scene, IReadOnlyList<string> squad, int frame)
    {
        string key = $"scene|{scene}|{string.Join(",", squad)}|{frame}";
        if (Cache.TryGetValue(key, out var cached)) return cached;
        return Cache[key] = ImageTexture.CreateFromImage(DrawScene(scene, squad, frame));
    }

    private static Image DrawScene(string scene, IReadOnlyList<string> squad, int f)
    {
        var c = new Canvas(SceneW, SceneH);
        var wall = new Color("1d2f52");
        var floor = new Color("2a2238");
        string Who(int i) => squad.Count == 0 ? "C9" : squad[i % squad.Count];
        Image Chibi(int i, string outfit = "jersey") => DrawLegend(Who(i), outfit);

        // Room: wall, a window strip, the floor.
        c.Rect(0, 0, SceneW, SceneH, wall);
        c.Rect(0, 120, SceneW, 60, floor);
        c.Rect(0, 118, SceneW, 2, wall.Lightened(0.2f));

        switch (scene)
        {
            case "dinner":
            {
                // Lanterns, the squad behind a long table, food, and glasses that go up on frame 1.
                for (int x = 30; x < SceneW; x += 60) { c.Rect(x, 0, 1, 14, Metal); c.Ellipse(x, 20, 7, 7, new Color("ff8a4d")); c.Rect(x - 3, 17, 6, 2, Gold); }
                for (int i = 0; i < 5; i++) c.Blit(Chibi(i), 30 + i * 56, 62 + (f == 1 && i % 2 == 0 ? -3 : 0));
                c.Rect(10, 104, 300, 10, new Color("8a5a35"));
                c.Rect(10, 104, 300, 2, new Color("b07a4a"));
                c.Rect(20, 114, 6, 40, new Color("5a3a20")); c.Rect(294, 114, 6, 40, new Color("5a3a20"));
                for (int i = 0; i < 5; i++)
                {
                    int px = 40 + i * 56;
                    c.Ellipse(px + 8, 103, 9, 3, Colors.White); // plate
                    c.Ellipse(px + 8, 101, 5, 2, i % 2 == 0 ? new Color("e8a23a") : new Color("7ac36a")); // food
                    var drink = i % 2 == 0 ? new Color("ff9a2a") : new Color("6a3a1a"); // orange soda, cola
                    int gx = px + 24, gy = f == 1 ? 70 : 92;
                    c.Rect(gx, gy, 5, 9, new Color("cfe8ff")); c.Rect(gx + 1, gy + 3, 3, 5, drink);
                    if (f == 1) { c.Px(gx + 2, gy - 3, Gold); c.Px(gx - 1, gy - 2, Gold); c.Px(gx + 5, gy - 2, Gold); }
                }
                c.Ellipse(160, 100, 22, 5, new Color("e8c590")); // big shared pizza
                c.Ellipse(160, 99, 18, 3, new Color("e03a2f"));
                break;
            }
            case "vod":
            {
                // A big screen with a replay; the coach's laser dot moves; the squad on a couch.
                c.Rect(70, 12, 180, 80, Outline);
                c.Rect(74, 16, 172, 72, new Color("1a3a2a"));
                c.Rect(74, 50, 172, 2, new Color("2f5a3a")); // lane lines on the replay
                c.Rect(158, 16, 2, 72, new Color("2f5a3a"));
                c.Ellipse(110, 40, 4, 4, Cloud9.Main); c.Ellipse(130, 60, 4, 4, Cloud9.Main);
                c.Ellipse(200, 35, 4, 4, new Color("ff5c5c")); c.Ellipse(185, 66, 4, 4, new Color("ff5c5c"));
                c.Rect(112 + f * 30, 46 - f * 8, 40, 2, Gold); // an arrow being drawn
                c.Ellipse(f == 0 ? 200 : 186, f == 0 ? 35 : 66, 3, 3, new Color("ff2020")); // laser dot
                c.Rect(20, 120, 280, 24, new Color("7a3a5a")); c.Rect(20, 112, 280, 10, new Color("8a4a6a")); // couch
                for (int i = 0; i < 5; i++) c.Blit(Chibi(i, i == 0 ? "professor" : "jersey"), 30 + i * 56, 74 + (i == 2 && f == 1 ? -2 : 0));
                c.Rect(20, 132, 280, 14, new Color("7a3a5a"));
                break;
            }
            case "bootcamp":
            {
                // A row of desks with monitors; hands blur on keyboards; a sweat drop.
                for (int i = 0; i < 5; i++)
                {
                    int x = 16 + i * 60;
                    // Side view: the player on the left, the monitor in front of them on the right.
                    c.Blit(Chibi(i), x - 2, 58 + (f == 1 && i % 2 == 1 ? 1 : 0));
                    c.Rect(x, 104, 58, 6, new Color("3a3a48")); // desk
                    c.Rect(x + 36, 78, 20, 22, Outline); c.Rect(x + 38, 80, 16, 18, i % 2 == 0 ? new Color("2a5a8a") : new Color("5a2a6a"));
                    c.Rect(x + 44, 100, 4, 4, Outline);
                    c.Rect(x + 24, 101, 14, 3, new Color("1d1d28")); // keyboard
                    if (f == 1) { c.Px(x + 10, 99, Gold); c.Px(x + 18, 98, Gold); c.Px(x + 26, 99, Gold); }
                    if (f == 1 && i % 2 == 0) c.Ellipse(x + 28, 62, 2, 3, new Color("8ad0ff")); // sweat drop
                }
                break;
            }
            case "zen":
            {
                // Meditation: a calm glow that breathes.
                c.Rect(0, 0, SceneW, 120, new Color("2a4a5a"));
                int r = f == 0 ? 40 : 48;
                c.Ellipse(160, 70, r, r, new Color("3a6a7a"));
                c.Ellipse(160, 70, r - 14, r - 14, new Color("4a8a8a"));
                for (int i = 0; i < 5; i++) c.Blit(Chibi(i), 22 + i * 58, 70);
                for (int i = 0; i < 5; i++) c.Ellipse(44 + i * 58, 124, 20, 4, new Color("5a8a5a")); // mats
                break;
            }
            case "highfive":
            {
                // Two players run in and high-five; sparks; the rest cheer behind.
                int[] crowdX = [8, 62, 266];
                for (int i = 2; i < 5; i++) c.Blit(Chibi(i), crowdX[i - 2], 58 + (f == 1 ? -4 : 0));
                int gap = f == 0 ? 40 : 6;
                c.Blit(Chibi(0), 160 - 44 - gap, 76);
                c.Blit(Chibi(1), 160 + gap, 76, flip: true);
                if (f == 1) { c.Star(160, 84, Gold); c.Star(150, 76, Colors.White); c.Star(170, 76, Colors.White); }
                break;
            }
            case "door":
            {
                // The squad waits; the door opens and the new signing walks in with a star.
                c.Rect(250, 40, 50, 80, new Color("5a3a20"));
                if (f == 1)
                {
                    c.Rect(254, 44, 42, 76, new Color("fff3c0"));
                    c.Blit(Chibi(4, "captain"), 252, 66);
                    c.Star(290, 52, Gold);
                }
                else c.Ellipse(290, 82, 2, 2, Gold); // door knob
                for (int i = 0; i < 4; i++) c.Blit(Chibi(i), 20 + i * 54, 68 + (f == 1 && i % 2 == 0 ? -4 : 0));
                break;
            }
            case "cosplay":
            {
                // A stream: webcam frame, the costume, chat hearts drifting up.
                c.Rect(0, 0, SceneW, SceneH, new Color("2a1a3a"));
                c.Rect(90, 16, 140, 120, new Color("e05a8a"));
                c.Rect(94, 20, 132, 112, new Color("3a2a4a"));
                var big = DrawLegend("Sneaky", f == 0 ? "maid" : "cat");
                big.Resize(88, 104, Image.Interpolation.Nearest);
                c.Blit(big, 116, 26);
                c.Rect(240, 20, 70, 140, new Color("1d1d28")); // chat
                for (int i = 0; i < 6; i++) c.Rect(246, 28 + i * 20, 40 + (i * 7 % 18), 4, new Color("8fa6c8"));
                for (int i = 0; i < 5; i++)
                {
                    int hx = 30 + i * 14, hy = 150 - ((i * 23 + f * 18) % 120);
                    c.Ellipse(hx, hy, 3, 3, new Color("ff5c8a")); c.Ellipse(hx + 4, hy, 3, 3, new Color("ff5c8a"));
                    c.Triangle(hx - 3, hy + 1, hx + 7, hy + 1, hx + 2, hy + 7, new Color("ff5c8a"));
                }
                c.Rect(10, 10, 30, 8, new Color("ff2020")); // LIVE
                break;
            }
            case "galaxy":
            {
                // Galaxy brain: a starfield and a glowing captain.
                c.Rect(0, 0, SceneW, SceneH, new Color("0d0a2a"));
                for (int i = 0; i < 60; i++)
                {
                    uint h = Hash($"star{i}");
                    c.Px((int)(h % SceneW), (int)(h / SceneW % SceneH), (i + f) % 3 == 0 ? Gold : Colors.White);
                }
                c.Ellipse(160, 80, f == 0 ? 50 : 62, f == 0 ? 50 : 62, new Color("3a2a8a"));
                c.Ellipse(160, 80, 34, 34, new Color("6a4ad0"));
                var cap = DrawLegend(Who(0), "captain");
                cap.Resize(88, 104, Image.Interpolation.Nearest);
                c.Blit(cap, 116, 30);
                break;
            }
            case "miracle":
            {
                // Last seed miracle: rays of light pour down on the squad.
                c.Rect(0, 0, SceneW, 120, new Color("2a3a6a"));
                for (int i = 0; i < 7; i++)
                {
                    int x = 20 + i * 46 + f * 6;
                    c.Triangle(x, 0, x + 18, 0, x + 40, 120, f == 0 ? new Color("6a6f8a") : new Color("8a8a8a"));
                }
                for (int i = 0; i < 5; i++) c.Blit(Chibi(i), 30 + i * 56, 70 - (f == 1 ? 3 : 0));
                break;
            }
        }
        return c.Image;
    }
}
