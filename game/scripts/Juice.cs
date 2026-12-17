using Godot;
using SkySquad.Game.Audio;

namespace SkySquad.Game;

/// <summary>
/// Small reusable UI effects (Phase 6 juice): punch a label, pop a panel in, count a number up with coin ticks,
/// throw confetti. Tweens are bound to the node they move, so they die with their screen. Cosmetic only.
/// </summary>
public static class Juice
{
    /// <summary>Scales a control up and back (a number that just changed, a kill counter).</summary>
    public static void Punch(Control c, float scale = 1.3f, float seconds = 0.22f)
    {
        c.PivotOffset = c.Size / 2;
        var t = c.CreateTween();
        t.TweenProperty(c, "scale", new Vector2(scale, scale), seconds * 0.3f).SetTrans(Tween.TransitionType.Back).SetEase(Tween.EaseType.Out);
        t.TweenProperty(c, "scale", Vector2.One, seconds * 0.7f).SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.In);
    }

    /// <summary>Pops a control in from small and transparent (after layout, so the pivot is the centre).</summary>
    public static void PopIn(Control c, float seconds = 0.25f, float delay = 0)
    {
        c.Scale = new Vector2(0.4f, 0.4f);
        c.Modulate = new Color(1, 1, 1, 0);
        var t = c.CreateTween();
        if (delay > 0) t.TweenInterval(delay);
        t.TweenCallback(Callable.From(() => c.PivotOffset = c.Size / 2));
        t.TweenProperty(c, "scale", Vector2.One, seconds).SetTrans(Tween.TransitionType.Back).SetEase(Tween.EaseType.Out);
        t.Parallel().TweenProperty(c, "modulate:a", 1f, seconds * 0.5f);
    }

    /// <summary>
    /// Counts <paramref name="label"/> from <paramref name="from"/> to <paramref name="to"/> with a coin tick every few
    /// steps, then punches it. <paramref name="format"/> turns the value into text.
    /// </summary>
    public static void CountUp(Label label, int from, int to, float seconds, Func<int, string> format, float delay = 0, bool sound = true)
    {
        label.Text = format(from);
        if (to == from)
        {
            label.Text = format(to);
            return;
        }
        int lastTick = from;
        int stride = Math.Max(1, Math.Abs(to - from) / 14);
        var t = label.CreateTween();
        if (delay > 0) t.TweenInterval(delay);
        t.TweenMethod(Callable.From<int>(v =>
        {
            label.Text = format(v);
            if (sound && Math.Abs(v - lastTick) >= stride)
            {
                lastTick = v;
                GameFlow.Instance.Sound.Play(Sfx.Coin, 0.9f + 0.4f * (v - from) / Math.Max(1, to - from));
            }
        }), from, to, seconds).SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
        t.TweenCallback(Callable.From(() => Punch(label, 1.2f)));
    }

    /// <summary>Gold confetti bursting from the centre of <paramref name="from"/> (level-up, champion).</summary>
    public static void Confetti(Control parent, Vector2 at, int count = 40, Color? colour = null)
    {
        var rng = new RandomNumberGenerator { Seed = (ulong)Time.GetTicksUsec() }; // cosmetic only, never the sim
        Color[] colours = [colour ?? UiStyle.Gold, UiStyle.Cloud9, UiStyle.Text, UiStyle.Gold.Lightened(0.3f)];
        for (int i = 0; i < count; i++)
        {
            float size = rng.RandfRange(8, 18);
            var bit = new ColorRect
            {
                Color = colours[i % colours.Length], Size = new Vector2(size, size), Position = at,
                MouseFilter = Control.MouseFilterEnum.Ignore, ZIndex = 50,
            };
            parent.AddChild(bit);
            float angle = rng.RandfRange(-Mathf.Pi, 0);
            float speed = rng.RandfRange(250, 650);
            var to = at + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * speed;
            float life = rng.RandfRange(0.7f, 1.2f);
            var t = bit.CreateTween();
            t.TweenProperty(bit, "position", to, life * 0.45f).SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.Out);
            t.TweenProperty(bit, "position", to + new Vector2(rng.RandfRange(-40, 40), 260), life * 0.55f).SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.In);
            t.Parallel().TweenProperty(bit, "modulate:a", 0f, life * 0.55f);
            t.Parallel().TweenProperty(bit, "rotation", rng.RandfRange(-6, 6), life);
            t.TweenCallback(Callable.From(bit.QueueFree));
        }
    }
}
