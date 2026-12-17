using Godot;

namespace SkySquad.Game.Battle;

/// <summary>Where the match is played. It grows with the run: garage → LAN hall → arena → world stage.</summary>
public enum Venue { Garage, LanHall, Arena, WorldStage }

/// <summary>
/// The battle backdrop, drawn in code on the 640×240 pixel canvas as three parallax layers (far wall, mid props,
/// floor). <see cref="Pan"/> slides the layers at different speeds, which is all the camera "moves".
/// </summary>
public partial class Backdrop : Node2D
{
    public const int W = BattleStage.CanvasW, H = BattleStage.CanvasH, Horizon = 128;

    private readonly Venue _venue;
    private readonly Layer _far, _mid, _floor;
    private float _time;

    /// <summary>Camera offset in canvas pixels (positive = the view slides right).</summary>
    public float Pan { get; set; }

    public Backdrop(Venue venue)
    {
        _venue = venue;
        AddChild(_far = new Layer(DrawFar));
        AddChild(_floor = new Layer(DrawFloor));
        AddChild(_mid = new Layer(DrawMid));
    }

    public static Venue VenueFor(string stageId) => stageId switch
    {
        "promotion" or "nationals" => Venue.LanHall,
        "gc-qualifiers" or "gc-semifinal" => Venue.Arena,
        "gc-final" => Venue.WorldStage,
        _ => Venue.Garage,
    };

    public override void _Process(double delta)
    {
        _time += (float)delta;
        _far.Position = new Vector2(Mathf.Round(Pan * 0.3f), 0);
        _mid.Position = new Vector2(Mathf.Round(Pan * 0.65f), 0);
        _floor.Position = new Vector2(Mathf.Round(Pan), 0);
        // Only the animated layers redraw (lights, crowd, beams).
        _far.QueueRedraw();
        if (_venue == Venue.WorldStage) _mid.QueueRedraw();
    }

    private partial class Layer : Node2D
    {
        private readonly Action<Layer> _paint;
        public Layer(Action<Layer> paint) => _paint = paint;
        public override void _Draw() => _paint(this);
    }

    private static void R(CanvasItem c, int x, int y, int w, int h, Color col) => c.DrawRect(new Rect2(x, y, w, h), col);

    /// <summary>Vertical gradient in 8-px bands (banding is part of the pixel look).</summary>
    private static void Bands(CanvasItem c, int y0, int y1, Color top, Color bottom)
    {
        for (int y = y0; y < y1; y += 8)
            R(c, -60, y, W + 120, Math.Min(8, y1 - y), top.Lerp(bottom, (y - y0) / (float)Math.Max(1, y1 - y0)));
    }

    // ------------------------------------------------------------------ far layer

    private void DrawFar(Layer c)
    {
        switch (_venue)
        {
            case Venue.Garage:
                Bands(c, 0, Horizon, new Color("4a2f2a"), new Color("6a4136"));
                for (int y = 4; y < Horizon; y += 8) // bricks
                for (int x = -60 + (y / 8 % 2) * 8; x < W + 60; x += 16)
                    R(c, x, y, 15, 1, new Color("3a2420"));
                R(c, 380, 26, 170, Horizon - 26, new Color("7b8088")); // garage door
                for (int y = 30; y < Horizon; y += 7) R(c, 382, y, 166, 1, new Color("5d626b"));
                R(c, 90, 30, 60, 40, new Color("2a3550")); // window at night
                R(c, 90, 49, 60, 2, new Color("4a2f2a"));
                R(c, 119, 30, 2, 40, new Color("4a2f2a"));
                R(c, 175, 36, 34, 46, new Color("3fb6ff")); // posters
                R(c, 179, 40, 26, 18, new Color("ffffff"));
                R(c, 222, 44, 28, 36, new Color("ffd04d"));
                for (int i = 0; i < 26; i++) // string lights
                {
                    int x = -40 + i * 28, y = 14 + (int)(4 * Mathf.Sin(i * 0.9f));
                    var bulb = (i % 3) switch { 0 => new Color("ffd04d"), 1 => new Color("ff6b6b"), _ => new Color("5ee08a") };
                    float tw = 0.6f + 0.4f * Mathf.Sin(_time * 3 + i);
                    R(c, x, y, 2, 2, bulb * new Color(tw, tw, tw, 1));
                }
                break;

            case Venue.LanHall:
                Bands(c, 0, Horizon, new Color("0f1730"), new Color("1d2850"));
                for (int x = -40; x < W + 40; x += 48) // truss lights
                {
                    R(c, x, 8, 30, 3, new Color("2b3352"));
                    float a = 0.5f + 0.5f * Mathf.Sin(_time * 2 + x);
                    R(c, x + 4, 11, 4, 2, new Color(1f, 0.9f, 0.6f, a));
                    R(c, x + 22, 11, 4, 2, new Color(0.6f, 0.85f, 1f, 1 - a));
                }
                R(c, 230, 26, 180, 52, new Color("13294a")); // the event banner
                R(c, 232, 28, 176, 48, new Color("3fb6ff"));
                R(c, 236, 32, 168, 40, new Color("13294a"));
                for (int i = 0; i < 6; i++) R(c, 250 + i * 26, 44, 14, 14, i % 2 == 0 ? new Color("ffffff") : new Color("ffd04d"));
                for (int x = -40; x < W + 40; x += 64) // side flags
                {
                    R(c, x, 30, 18, 40, x / 64 % 2 == 0 ? new Color("3fb6ff") : new Color("ff6b6b"));
                    R(c, x + 4, 66, 10, 6, new Color("0f1730"));
                }
                break;

            case Venue.Arena:
                Bands(c, 0, Horizon, new Color("070b18"), new Color("161f3d"));
                for (int row = 0; row < 6; row++) // crowd rows
                {
                    int y = 52 + row * 12;
                    R(c, -60, y + 8, W + 120, 4, new Color("0b1022"));
                    for (int x = -60 + row * 3; x < W + 60; x += 7)
                    {
                        uint h = PixelArt.Hash($"{x}:{row}");
                        bool stick = h % 9 == 0;
                        float wave = Mathf.Sin(_time * 4 + x * 0.05f + row);
                        int dy = wave > 0.7f ? -1 : 0;
                        R(c, x, y + 3 + dy, 4, 5, new Color("1f2747"));
                        if (stick) R(c, x + 1, y - 1 + dy, 2, 3, h % 2 == 0 ? new Color("3fb6ff") : new Color("ffd04d"));
                    }
                }
                R(c, 220, 6, 200, 40, new Color("1b2238")); // big screen
                for (int x = 0; x < 192; x += 8)
                {
                    float hue = (x / 192f + _time * 0.15f) % 1f;
                    R(c, 224 + x, 10, 8, 32, Color.FromHsv(hue, 0.55f, 0.55f));
                }
                break;

            case Venue.WorldStage:
                Bands(c, 0, Horizon, new Color("1a0b33"), new Color("3a1a5c"));
                for (int i = 0; i < 4; i++) // light beams
                {
                    float sweep = Mathf.Sin(_time * 0.8f + i * 1.7f) * 90;
                    float x0 = 80 + i * 160;
                    var beam = new Color(0.7f, 0.85f, 1f, 0.12f);
                    c.DrawPolygon([new Vector2(x0, 0), new Vector2(x0 + 10, 0), new Vector2(x0 + sweep + 40, Horizon), new Vector2(x0 + sweep - 30, Horizon)], [beam, beam, beam, beam]);
                }
                R(c, 160, 14, 320, 70, new Color("0d0f22")); // LED wall
                for (int y = 0; y < 62; y += 4)
                for (int x = 0; x < 312; x += 4)
                {
                    float v = 0.5f + 0.5f * Mathf.Sin(x * 0.04f + y * 0.08f + _time * 2.2f);
                    R(c, 164 + x, 18 + y, 3, 3, new Color(0.15f + 0.2f * v, 0.35f + 0.4f * v, 0.7f + 0.3f * v));
                }
                // The trophy silhouette in the middle of the wall.
                R(c, 312, 30, 16, 14, new Color("ffd04d"));
                R(c, 306, 30, 6, 6, new Color("ffd04d"));
                R(c, 328, 30, 6, 6, new Color("ffd04d"));
                R(c, 317, 44, 6, 8, new Color("e0b030"));
                R(c, 310, 52, 20, 4, new Color("e0b030"));
                for (int x = -60; x < W + 60; x += 6) // crowd silhouettes with lightsticks
                {
                    uint h = PixelArt.Hash($"w{x}");
                    int y = 96 + (int)(h % 6);
                    R(c, x, y, 5, Horizon - y, new Color("120724"));
                    if (h % 4 == 0)
                    {
                        float bob = Mathf.Sin(_time * 5 + x) > 0 ? -2 : 0;
                        R(c, x + 2, y - 5 + (int)bob, 1, 4, h % 8 == 0 ? new Color("ffd04d") : new Color("3fb6ff"));
                    }
                }
                break;
        }
    }

    // ------------------------------------------------------------------ mid layer (props in front of the wall)

    private void DrawMid(Layer c)
    {
        switch (_venue)
        {
            case Venue.Garage:
                R(c, 30, 98, 96, 30, new Color("7a3a3a")); // couch
                R(c, 30, 90, 96, 12, new Color("8f4646"));
                R(c, 26, 96, 10, 32, new Color("6a3030"));
                R(c, 120, 96, 10, 32, new Color("6a3030"));
                R(c, 470, 92, 120, 6, new Color("5a4030")); // desk + monitors
                R(c, 478, 98, 4, 30, new Color("4a3020"));
                R(c, 578, 98, 4, 30, new Color("4a3020"));
                R(c, 486, 66, 40, 24, new Color("1a1a24"));
                R(c, 489, 69, 34, 18, new Color("3fb6ff"));
                R(c, 534, 66, 40, 24, new Color("1a1a24"));
                R(c, 537, 69, 34, 18, new Color("5ee08a"));
                for (int i = 0; i < 4; i++) R(c, 150 - i, 116 - i * 4, 22, 4, new Color("e8c590")); // pizza boxes
                break;

            case Venue.LanHall:
                for (int x = -40; x < W + 40; x += 90) // tables of players
                {
                    R(c, x, 104, 70, 5, new Color("2b3352"));
                    R(c, x + 6, 109, 3, 19, new Color("1d2238"));
                    R(c, x + 61, 109, 3, 19, new Color("1d2238"));
                    for (int k = 0; k < 2; k++)
                    {
                        R(c, x + 8 + k * 32, 88, 24, 16, new Color("0d0f1a"));
                        R(c, x + 10 + k * 32, 90, 20, 12, k == 0 ? new Color("3a7bd5") : new Color("4ab07a"));
                        R(c, x + 14 + k * 32, 96, 12, 10, new Color("0a0d18")); // a head in front of the screen
                    }
                }
                break;

            case Venue.Arena:
                R(c, -60, 116, W + 120, 12, new Color("0d1226")); // stage lip with an LED strip
                for (int x = -60; x < W + 60; x += 4) R(c, x, 118, 3, 2, (x / 4 % 2 == 0) ? new Color("3fb6ff") : new Color("1b6fb3"));
                break;

            case Venue.WorldStage:
                R(c, -60, 114, W + 120, 14, new Color("140a26"));
                for (int x = -60; x < W + 60; x += 4)
                {
                    float v = 0.5f + 0.5f * Mathf.Sin(x * 0.1f - _time * 6);
                    R(c, x, 116, 3, 2, new Color(1f, 0.82f * v + 0.1f, 0.3f * v));
                }
                for (int i = 0; i < 40; i++) // confetti
                {
                    uint h = PixelArt.Hash($"c{i}");
                    float x = (h % 700) - 30 + Mathf.Sin(_time * 2 + i) * 6;
                    float y = ((h / 700 % 130) + _time * (14 + h % 10)) % 130;
                    var col = (h % 3) switch { 0 => new Color("ffd04d"), 1 => new Color("3fb6ff"), _ => new Color("ffffff") };
                    R(c, (int)x, (int)y, 2, 2, col);
                }
                break;
        }
    }

    // ------------------------------------------------------------------ floor

    private void DrawFloor(Layer c)
    {
        switch (_venue)
        {
            case Venue.Garage:
                Bands(c, Horizon, H, new Color("6b6b72"), new Color("55555c"));
                R(c, 200, 170, 240, 52, new Color("2b5d8a")); // rug
                R(c, 204, 174, 232, 44, new Color("3fb6ff"));
                R(c, 208, 178, 224, 36, new Color("2b5d8a"));
                R(c, 90, 150, 26, 6, new Color("4a4a50")); // oil stains
                R(c, 520, 200, 34, 7, new Color("4a4a50"));
                break;
            case Venue.LanHall:
                Bands(c, Horizon, H, new Color("1f2a55"), new Color("141c3a"));
                for (int y = Horizon + 6; y < H; y += 12)
                for (int x = -60 + (y / 12 % 2) * 12; x < W + 60; x += 24) R(c, x, y, 4, 4, new Color("2a3870"));
                break;
            case Venue.Arena:
                Bands(c, Horizon, H, new Color("1b2238"), new Color("0d1226"));
                for (int y = Horizon + 10; y < H; y += 18) R(c, -60, y, W + 120, 1, new Color("2b3558"));
                R(c, 316, Horizon, 8, H - Horizon, new Color("222b48"));
                break;
            case Venue.WorldStage:
                Bands(c, Horizon, H, new Color("2a1648"), new Color("120a24"));
                for (int x = -60; x < W + 60; x += 32) c.DrawLine(new Vector2(320 + (x - 320) * 0.35f, Horizon), new Vector2(x, H), new Color("4a2a7a"));
                for (int y = Horizon + 8; y < H; y += (y - Horizon) / 4 + 6) R(c, -60, y, W + 120, 1, new Color("4a2a7a"));
                break;
        }
    }
}
