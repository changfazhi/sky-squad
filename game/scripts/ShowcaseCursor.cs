using Godot;

namespace SkySquad.Game;

/// <summary>
/// A drawn mouse pointer for video recordings (<c>--showcase</c>). Godot's Movie Maker records only the game's own
/// picture, so the real OS cursor never appears in the footage; this one glides to what the bot is about to tap and
/// shows a click ripple, so viewers can see what was pressed. Presentation only: it never sends input.
/// </summary>
public partial class ShowcaseCursor : Control
{
    // An arrow pointer, tip at (0, 0), in screen pixels.
    private static readonly Vector2[] Arrow =
    [
        new(0, 0), new(0, 46), new(12, 35), new(20, 54), new(29, 50), new(21, 32), new(36, 32),
    ];

    private Tween? _move;
    private double _ripple = -1;

    public ShowcaseCursor()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        Size = new Vector2(48, 64);
        Position = new Vector2(1560, 900);
    }

    /// <summary>Glides the pointer's tip to <paramref name="target"/> (screen coordinates) over <paramref name="seconds"/>.</summary>
    public void MoveTo(Vector2 target, double seconds)
    {
        _move?.Kill();
        _move = CreateTween();
        _move.TweenProperty(this, "position", target, seconds).SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.InOut);
    }

    /// <summary>The click: a quick press of the pointer and a ripple at its tip.</summary>
    public void Click()
    {
        _ripple = 0;
        var t = CreateTween();
        t.TweenProperty(this, "scale", new Vector2(0.82f, 0.82f), 0.06);
        t.TweenProperty(this, "scale", Vector2.One, 0.12);
    }

    public override void _Process(double delta)
    {
        if (_ripple >= 0)
        {
            _ripple += delta;
            if (_ripple > 0.45) _ripple = -1;
        }
        QueueRedraw();
    }

    public override void _Draw()
    {
        if (_ripple >= 0)
        {
            float k = (float)(_ripple / 0.45);
            DrawArc(Vector2.Zero, 10 + 34 * k, 0, Mathf.Tau, 40, new Color(1, 0.85f, 0.3f, 1 - k), 5);
        }
        var shadow = new Vector2[Arrow.Length];
        for (int i = 0; i < Arrow.Length; i++) shadow[i] = Arrow[i] + new Vector2(3, 3);
        DrawColoredPolygon(shadow, new Color(0, 0, 0, 0.35f));
        DrawColoredPolygon(Arrow, Colors.White);
        var outline = new Vector2[Arrow.Length + 1];
        Arrow.CopyTo(outline, 0);
        outline[^1] = Arrow[0];
        DrawPolyline(outline, new Color("07080f"), 3);
    }

    /// <summary>The middle of a control on screen, where the pointer's tip should land to "tap" it.</summary>
    public static Vector2 CentreOf(Control c) => c.GetGlobalRect().GetCenter();
}
