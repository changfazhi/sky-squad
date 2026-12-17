using Godot;
using SkySquad.Core.Models;

namespace SkySquad.Game;

/// <summary>
/// Every colour, font size and widget style in one place (or drop a Theme resource at <see cref="ThemeOverridePath"/>).
/// Sizes are for a 1920×1080 screen watched from about 3 m away: nothing important is smaller than <see cref="Small"/>.
/// Phase 5 pixel look: the Pixelify Sans pixel font (OFL, see CREDITS.md), square frames with a hard 1-step drop
/// shadow (<see cref="PixelBox"/>), and rarity colours. The battle stage itself is pixel art (scripts/battle).
/// </summary>
public static class UiStyle
{
    /// <summary>If this Theme resource exists it replaces the generated theme (Phase 5 hook).</summary>
    public const string ThemeOverridePath = "res://theme/ui_theme.tres";
    /// <summary>Pixel font (SIL Open Font License; licence text next to it).</summary>
    public const string FontPath = "res://assets/fonts/PixelifySans.ttf";

    // ---- font sizes (px at 1080p)
    public const int Huge = 120;
    public const int Title = 72;
    public const int Big = 48;
    public const int Body = 34;
    public const int Small = 26;

    // ---- colours
    public static readonly Color Background = new("0b1d33");
    public static readonly Color Panel = new("13294a");
    public static readonly Color PanelLight = new("1d3a63");
    public static readonly Color Text = new("f2f6ff");
    public static readonly Color Dim = new("8fa6c8");
    public static readonly Color Cloud9 = new("3fb6ff");
    public static readonly Color Rival = new("ff6b6b");
    public static readonly Color Gold = new("ffd04d");
    public static readonly Color Good = new("5ee08a");
    public static readonly Color Bad = new("ff5c5c");
    public static readonly Color Call = new("b48cff");
    public static readonly Color Overlay = new(0.02f, 0.05f, 0.1f, 0.9f);

    public static Color Rarity(CardRarity rarity) => rarity switch
    {
        CardRarity.Common => new Color("9aa4b2"),
        CardRarity.Rare => new Color("3d8bff"),
        CardRarity.Epic => new Color("a45cff"),
        _ => Gold,
    };

    public static Color TierColour(RankTier tier) => tier switch
    {
        RankTier.Diamond => new Color("7fc8ff"),
        RankTier.Master => new Color("c77dff"),
        RankTier.Grandmaster => new Color("ff7a7a"),
        _ => Gold,
    };

    /// <summary>The game-wide theme: big default font, flat boxy buttons and panels.</summary>
    public static Theme BuildTheme()
    {
        if (ResourceLoader.Exists(ThemeOverridePath)) return GD.Load<Theme>(ThemeOverridePath);

        var theme = new Theme { DefaultFontSize = Body };
        if (ResourceLoader.Exists(FontPath))
        {
            // Medium weight reads better from a distance than the thin regular cut.
            var font = new FontVariation { BaseFont = GD.Load<FontFile>(FontPath) };
            font.VariationOpentype = new Godot.Collections.Dictionary { [TextServerManager.GetPrimaryInterface().NameToTag("wght")] = 560 };
            theme.DefaultFont = font;
        }
        theme.SetColor("font_color", "Label", Text);
        theme.SetColor("font_color", "Button", Text);
        theme.SetColor("font_hover_color", "Button", Text);
        theme.SetColor("font_pressed_color", "Button", Text);
        theme.SetColor("font_focus_color", "Button", Text);
        theme.SetColor("font_disabled_color", "Button", Dim);
        theme.SetStylebox("normal", "Button", PixelBox(PanelLight, Cloud9, 4));
        theme.SetStylebox("hover", "Button", PixelBox(PanelLight.Lightened(0.15f), Cloud9.Lightened(0.3f), 4));
        theme.SetStylebox("pressed", "Button", PixelBox(Cloud9.Darkened(0.3f), Text, 4, shadow: false));
        theme.SetStylebox("disabled", "Button", PixelBox(Panel, Dim.Darkened(0.4f), 4));
        theme.SetStylebox("focus", "Button", new StyleBoxEmpty());
        theme.SetStylebox("panel", "PanelContainer", PixelBox(Panel, PanelLight, 4));
        theme.SetStylebox("background", "ProgressBar", PixelBox(Panel, PanelLight, 3, padding: 0, shadow: false));
        theme.SetStylebox("fill", "ProgressBar", PixelBox(Gold, Gold, 0, padding: 0, shadow: false));
        theme.SetConstant("outline_size", "Label", 0);
        theme.SetColor("default_color", "RichTextLabel", Text);
        return theme;
    }

    public static StyleBoxFlat Box(Color fill, Color border, int borderWidth, int radius = 0, int padding = 12)
    {
        var box = new StyleBoxFlat { BgColor = fill, BorderColor = border, AntiAliasing = radius > 0 };
        box.SetBorderWidthAll(borderWidth);
        box.SetCornerRadiusAll(radius);
        box.SetContentMarginAll(padding);
        return box;
    }

    /// <summary>The pixel-RPG frame: square corners, a thick border and a hard drop shadow (no blur).</summary>
    public static StyleBoxFlat PixelBox(Color fill, Color border, int borderWidth, int padding = 12, bool shadow = true)
    {
        var box = Box(fill, border, borderWidth, 0, padding);
        if (shadow)
        {
            box.ShadowColor = new Color(0, 0, 0, 0.55f);
            box.ShadowSize = 1;
            box.ShadowOffset = new Vector2(6, 6);
        }
        return box;
    }

    // ---- widget factories (screens build their UI in code with these)

    public static Label Label(string text, int size = Body, Color? colour = null, HorizontalAlignment align = HorizontalAlignment.Center)
    {
        var label = new Label { Text = text, HorizontalAlignment = align, VerticalAlignment = VerticalAlignment.Center };
        label.AddThemeFontSizeOverride("font_size", size);
        if (colour is { } c) label.AddThemeColorOverride("font_color", c);
        return label;
    }

    public static Label Wrapped(string text, int size = Body, Color? colour = null, HorizontalAlignment align = HorizontalAlignment.Center)
    {
        var label = Label(text, size, colour, align);
        label.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        return label;
    }

    /// <summary>A big touch-friendly button. Its handler runs through <see cref="GameFlow.Guard"/>.</summary>
    public static Button Button(string text, Action onPressed, int size = Body, Vector2? minSize = null)
    {
        var button = new Button { Text = text, CustomMinimumSize = minSize ?? new Vector2(320, 110), FocusMode = Control.FocusModeEnum.None };
        button.AddThemeFontSizeOverride("font_size", size);
        button.Pressed += () =>
        {
            GameFlow.Instance.Sound.Play(Audio.Sfx.Click);
            GameFlow.Instance.Guard(onPressed);
        };
        return button;
    }

    /// <summary>Recolours a button's frame (rarity, selection, team colour).</summary>
    public static void Frame(Button button, Color border, Color? fill = null, int width = 4)
    {
        var f = fill ?? PanelLight;
        button.AddThemeStyleboxOverride("normal", PixelBox(f, border, width));
        button.AddThemeStyleboxOverride("hover", PixelBox(f.Lightened(0.12f), border, width));
        button.AddThemeStyleboxOverride("pressed", PixelBox(f.Darkened(0.2f), border, width, shadow: false));
        button.AddThemeStyleboxOverride("disabled", PixelBox(f.Darkened(0.35f), border.Darkened(0.4f), width));
    }

    public static PanelContainer PanelBox(Color? fill = null, Color? border = null, int borderWidth = 2)
    {
        var panel = new PanelContainer();
        if (fill is not null || border is not null)
            panel.AddThemeStyleboxOverride("panel", PixelBox(fill ?? Panel, border ?? PanelLight, borderWidth));
        return panel;
    }

    public static VBoxContainer Column(int separation = 16, BoxContainer.AlignmentMode align = BoxContainer.AlignmentMode.Begin)
    {
        var box = new VBoxContainer { Alignment = align };
        box.AddThemeConstantOverride("separation", separation);
        return box;
    }

    public static HBoxContainer Row(int separation = 16, BoxContainer.AlignmentMode align = BoxContainer.AlignmentMode.Center)
    {
        var box = new HBoxContainer { Alignment = align };
        box.AddThemeConstantOverride("separation", separation);
        return box;
    }

    /// <summary>A full-screen margin container: the standard root layout of every screen.</summary>
    public static MarginContainer Margins(Control parent, int margin = 48)
    {
        var m = new MarginContainer();
        m.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        foreach (var side in new[] { "left", "right", "top", "bottom" }) m.AddThemeConstantOverride($"margin_{side}", margin);
        parent.AddChild(m);
        return m;
    }

    public static Control Spacer(float height = 0, bool expand = false) =>
        new Control { CustomMinimumSize = new Vector2(0, height), SizeFlagsVertical = expand ? Control.SizeFlags.ExpandFill : Control.SizeFlags.Fill };

    /// <summary>The run's game counter (GAME 1, GAME 2, …): finished series plus games already played in this one.</summary>
    public static int GameNumber(SkySquad.Core.Run.RunState run) => run.History.Count + (run.Series?.GameIndex ?? 0) + 1;

    public static string RoleName(Role role) => role.ToString().ToUpperInvariant();

    /// <summary>"Bo3: one match decides the series", for stage banners.</summary>
    public static string Format(StageDefinition stage) =>
        stage.BestOf == 1 ? "Bo1" : stage.SeriesAsOneMatch ? $"Bo{stage.BestOf}: one match decides the series" : $"Bo{stage.BestOf}";

    public static string Stakes(StageDefinition stage, int lives) =>
        stage.LossRule == LossRule.EndRun ? "KNOCKOUT: lose and the run ends" : $"Lose = -1 life   (lives: {lives})";

    /// <summary>0.734 → "73%" (no culture-specific space).</summary>
    public static string Percent(double share) => $"{(int)Math.Round(share * 100)}%";

    public static string Seconds(double s) => Math.Max(0, Math.Ceiling(s)).ToString("0", System.Globalization.CultureInfo.InvariantCulture);
}
