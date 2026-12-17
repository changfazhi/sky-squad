using Godot;

namespace SkySquad.Game.Battle;

/// <summary>
/// The SKY BURST cut-in when a good shotcall lands: the screen dims, a band sweeps across, the shotcaller's
/// portrait slides in from the left and giant text from the right. About 1.1 s; it plays over the battle
/// (playback keeps running underneath), so it never changes match timing.
/// </summary>
public partial class SkyBurstCutIn : Control
{
    private const float Duration = 1.15f;

    public SkyBurstCutIn()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        ZIndex = 50;
    }

    /// <param name="heading">The giant word: SKY BURST! for a good call, LEGEND BURST! for a legend's gauge (Phase 6b).</param>
    /// <param name="subtitle">Replaces the "HANDLE: CALL" line (a legend's quote).</param>
    public void Play(Texture2D portrait, string handle, string callText, string heading = "SKY BURST!", string? subtitle = null, Color? band = null)
    {
        foreach (var child in GetChildren()) child.QueueFree();
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        var size = GetViewportRect().Size;
        float w = Math.Max(1920, size.X);

        var dim = new ColorRect { Color = new Color(0.01f, 0.02f, 0.06f, 0f), MouseFilter = MouseFilterEnum.Ignore };
        dim.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        AddChild(dim);

        float bandY = 170, bandH = 360;
        var bandRect = new ColorRect { Color = band ?? new Color("0d2a4d"), Position = new Vector2(-w, bandY), Size = new Vector2(w * 1.2f, bandH), MouseFilter = MouseFilterEnum.Ignore };
        AddChild(bandRect);
        var stripeTop = new ColorRect { Color = UiStyle.Gold, Position = new Vector2(w, bandY - 12), Size = new Vector2(w * 1.2f, 12), MouseFilter = MouseFilterEnum.Ignore };
        var stripeBottom = new ColorRect { Color = UiStyle.Cloud9, Position = new Vector2(-w, bandY + bandH), Size = new Vector2(w * 1.2f, 12), MouseFilter = MouseFilterEnum.Ignore };
        AddChild(stripeTop);
        AddChild(stripeBottom);

        var face = new TextureRect
        {
            Texture = portrait,
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspect,
            TextureFilter = TextureFilterEnum.Nearest,
            Size = new Vector2(352, 352),
            Position = new Vector2(-400, bandY + 4),
            MouseFilter = MouseFilterEnum.Ignore,
        };
        AddChild(face);

        var title = UiStyle.Label(heading, heading.Length > 11 ? UiStyle.Huge + 10 : UiStyle.Huge + 40, UiStyle.Gold, HorizontalAlignment.Left);
        title.AddThemeConstantOverride("outline_size", 28);
        title.AddThemeColorOverride("font_outline_color", new Color("0b0b16"));
        title.Position = new Vector2(w + 40, bandY + 40);
        AddChild(title);
        var sub = UiStyle.Label(subtitle ?? $"{handle.ToUpperInvariant()}: {callText}", UiStyle.Big, UiStyle.Text, HorizontalAlignment.Left);
        sub.AddThemeConstantOverride("outline_size", 12);
        sub.AddThemeColorOverride("font_outline_color", new Color("0b0b16"));
        sub.Position = new Vector2(w + 40, bandY + 250);
        AddChild(sub);

        Visible = true;
        Modulate = Colors.White;
        const float inT = 0.16f;
        var t = CreateTween().SetParallel();
        t.TweenProperty(dim, "color:a", 0.6f, 0.1f);
        t.TweenProperty(bandRect, "position:x", -w * 0.1f, inT).SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
        t.TweenProperty(stripeTop, "position:x", -w * 0.1f, inT).SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
        t.TweenProperty(stripeBottom, "position:x", -w * 0.1f, inT).SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
        t.TweenProperty(face, "position:x", 140f, inT + 0.04f).SetTrans(Tween.TransitionType.Back).SetEase(Tween.EaseType.Out);
        t.TweenProperty(title, "position:x", 560f, inT + 0.06f).SetDelay(0.04f).SetTrans(Tween.TransitionType.Back).SetEase(Tween.EaseType.Out);
        t.TweenProperty(sub, "position:x", 580f, inT + 0.06f).SetDelay(0.1f).SetTrans(Tween.TransitionType.Back).SetEase(Tween.EaseType.Out);
        // A slow push while it holds, then everything fades.
        t.TweenProperty(face, "position:x", 170f, Duration - 0.4f).SetDelay(inT + 0.04f);
        t.TweenProperty(title, "position:x", 530f, Duration - 0.4f).SetDelay(inT + 0.1f);
        t.TweenProperty(this, "modulate:a", 0f, 0.2f).SetDelay(Duration - 0.2f);
        t.Chain().TweenCallback(Callable.From(() => Visible = false));
    }
}
