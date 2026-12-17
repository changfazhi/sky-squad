using Godot;
using SkySquad.Core.Models;

namespace SkySquad.Game.Battle;

/// <summary>
/// One Cloud9 player under the battle: pixel portrait, handle, role and hero, a tilt bar (from the sim's tilt at
/// the event being shown) and a burst gauge (a cosmetic hype meter that fills with kills and fights and empties
/// when that player's Sky Burst fires). Legends get a gold frame.
/// </summary>
public partial class PlayerPanel : PanelContainer
{
    public Player Player { get; }
    private readonly ProgressBar _tilt, _burst;
    private readonly Label _burstLabel;
    private readonly PanelContainer _portraitFrame;
    private double _burstValue;
    private double _shownTilt, _targetTilt;
    private float _pulse;

    public PlayerPanel(Player player, Hero hero, Texture2D portrait, double startingTilt)
    {
        Player = player;
        var frame = player.IsLegend ? UiStyle.Gold : UiStyle.Cloud9;
        AddThemeStyleboxOverride("panel", UiStyle.PixelBox(UiStyle.Panel, frame, player.IsLegend ? 6 : 4, padding: 10));
        SizeFlagsHorizontal = SizeFlags.ExpandFill;
        MouseFilter = MouseFilterEnum.Ignore;

        var row = UiStyle.Row(12, BoxContainer.AlignmentMode.Begin);
        AddChild(row);
        _portraitFrame = UiStyle.PanelBox(UiStyle.PanelLight, frame, 3);
        _portraitFrame.AddThemeStyleboxOverride("panel", UiStyle.PixelBox(UiStyle.PanelLight, frame, 3, padding: 3));
        var tex = new TextureRect
        {
            Texture = portrait,
            CustomMinimumSize = new Vector2(112, 112),
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            TextureFilter = TextureFilterEnum.Nearest,
            FlipH = false,
        };
        _portraitFrame.AddChild(tex);
        var left = UiStyle.Column(4);
        left.AddChild(_portraitFrame);
        left.AddChild(UiStyle.Label(player.IsLegend ? "LEGEND" : UiStyle.RoleName(player.Role), UiStyle.Small - 4, player.IsLegend ? UiStyle.Gold : UiStyle.Dim));
        row.AddChild(left);

        var col = UiStyle.Column(6);
        col.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        row.AddChild(col);
        var handle = UiStyle.Label(player.Handle, player.Handle.Length > 10 ? UiStyle.Body - 4 : UiStyle.Body, player.IsLegend ? UiStyle.Gold : UiStyle.Text, HorizontalAlignment.Left);
        handle.ClipText = true;
        col.AddChild(handle);
        col.AddChild(UiStyle.Label(hero.Name, UiStyle.Small, UiStyle.Cloud9, HorizontalAlignment.Left));
        col.AddChild(Bar("TILT", UiStyle.Call, out _tilt, out _));
        col.AddChild(Bar("BURST", UiStyle.Gold, out _burst, out _burstLabel));
        _shownTilt = _targetTilt = startingTilt;
        _tilt.Value = startingTilt;
    }

    private static Control Bar(string name, Color fill, out ProgressBar bar, out Label label)
    {
        var box = UiStyle.Row(8, BoxContainer.AlignmentMode.Begin);
        label = UiStyle.Label(name, UiStyle.Small - 6, fill, HorizontalAlignment.Left);
        label.CustomMinimumSize = new Vector2(78, 0);
        box.AddChild(label);
        bar = new ProgressBar { MinValue = 0, MaxValue = 1, ShowPercentage = false, CustomMinimumSize = new Vector2(0, 26), SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsVertical = SizeFlags.ShrinkCenter };
        bar.AddThemeStyleboxOverride("background", UiStyle.PixelBox(UiStyle.Background, UiStyle.PanelLight, 2, padding: 0, shadow: false));
        bar.AddThemeStyleboxOverride("fill", UiStyle.PixelBox(fill, fill.Lightened(0.3f), 2, padding: 0, shadow: false));
        box.AddChild(bar);
        return box;
    }

    public void SetTilt(double tilt) => _targetTilt = Math.Clamp(tilt, 0, 1);

    /// <summary>The gauge's fill (0..1); a legend's full gauge fires a LEGEND BURST on the match screen.</summary>
    public double BurstValue => _burstValue;

    public void AddBurst(double amount) => _burstValue = Math.Clamp(_burstValue + amount, 0, 1);

    /// <summary>The Sky Burst fires: the gauge pops full, then drains.</summary>
    public void FireBurst()
    {
        _burstValue = 0;
        _burst.Value = 1;
        _pulse = 1;
    }

    public override void _Process(double delta)
    {
        _shownTilt = Mathf.MoveToward((float)_shownTilt, (float)_targetTilt, (float)delta * 0.8f);
        _tilt.Value = _shownTilt;
        _burst.Value = Mathf.MoveToward((float)_burst.Value, (float)_burstValue, (float)delta * 1.2f);
        bool full = _burst.Value >= 0.999;
        _burstLabel.Text = full ? "READY" : "BURST";
        _pulse = Mathf.Max(0, _pulse - (float)delta * 1.5f);
        float glow = full ? 0.5f + 0.5f * Mathf.Sin(Time.GetTicksMsec() / 120f) : _pulse;
        _portraitFrame.SelfModulate = Colors.White.Lerp(new Color(1.6f, 1.4f, 0.6f), glow);
    }
}
