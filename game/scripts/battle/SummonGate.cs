using Godot;
using SkySquad.Core.Models;

namespace SkySquad.Game.Battle;

/// <summary>
/// Card reveal, summon-gate style: a closed gate glows in the card's rarity colour (grey, blue, purple, gold), then
/// flips away and the card flips in. Under one second, inside the card timer; the card works as soon as it shows.
/// A plain Control (not a container) holds both, so the flip's scale isn't reset by layout.
/// </summary>
public partial class SummonGate : Control
{
    private readonly Control _card;
    private readonly PanelContainer _gate;
    private readonly ColorRect _portal;
    private readonly Label _rarityLabel;
    private readonly Color _colour;
    private readonly float _delay;
    private readonly bool _legendary;

    public SummonGate(Control card, CardRarity rarity, float delay)
    {
        _card = card;
        _delay = delay;
        _colour = UiStyle.Rarity(rarity);
        _legendary = rarity == CardRarity.Legendary;
        var size = card.CustomMinimumSize;
        CustomMinimumSize = size;
        MouseFilter = MouseFilterEnum.Ignore;

        card.Size = size;
        card.PivotOffset = size / 2;
        card.Scale = new Vector2(0, 1);
        AddChild(card);

        _gate = new PanelContainer { Size = size, PivotOffset = size / 2, MouseFilter = MouseFilterEnum.Ignore };
        _gate.AddThemeStyleboxOverride("panel", UiStyle.PixelBox(new Color("0a1224"), _colour, 6, padding: 18));
        var col = UiStyle.Column(10, BoxContainer.AlignmentMode.Center);
        col.MouseFilter = MouseFilterEnum.Ignore;
        _gate.AddChild(col);
        var portalWrap = new CenterContainer { MouseFilter = MouseFilterEnum.Ignore };
        _portal = new ColorRect { Color = _colour.Darkened(0.5f), CustomMinimumSize = new Vector2(size.X * 0.55f, size.Y * 0.55f), MouseFilter = MouseFilterEnum.Ignore };
        var mark = UiStyle.Label("?", UiStyle.Huge, UiStyle.Text);
        mark.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        mark.MouseFilter = MouseFilterEnum.Ignore;
        _portal.AddChild(mark);
        portalWrap.AddChild(_portal);
        col.AddChild(portalWrap);
        _rarityLabel = UiStyle.Label(rarity.ToString().ToUpperInvariant() + (_legendary ? "!!" : ""), UiStyle.Big, _colour);
        _rarityLabel.Modulate = new Color(1, 1, 1, 0);
        col.AddChild(_rarityLabel);
        AddChild(_gate);
    }

    public override void _Ready()
    {
        var t = CreateTween();
        t.TweenInterval(_delay);
        t.TweenCallback(Callable.From(() => GameFlow.Instance.Sound.Play(Audio.Sfx.Gate, _legendary ? 0.8f : 1f + _delay)));
        // The gate charges up in the rarity colour.
        t.TweenProperty(_portal, "color", _colour.Lightened(0.35f), 0.3f).SetTrans(Tween.TransitionType.Sine);
        t.Parallel().TweenProperty(_rarityLabel, "modulate:a", 1f, 0.15f);
        t.Parallel().TweenProperty(_gate, "scale", new Vector2(1.06f, 1.06f), 0.3f);
        if (_legendary) t.TweenProperty(_portal, "color", Colors.White, 0.08f);
        t.TweenInterval(0.08f);
        // Flip: gate out, card in.
        t.TweenProperty(_gate, "scale", new Vector2(0, 1.06f), 0.1f).SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.In);
        t.TweenCallback(Callable.From(() =>
        {
            _gate.Visible = false;
            GameFlow.Instance.Sound.Play(_legendary ? Audio.Sfx.RevealLegend : Audio.Sfx.Reveal, 1f + _delay * 0.5f);
        }));
        t.TweenProperty(_card, "scale", Vector2.One, 0.12f).SetTrans(Tween.TransitionType.Back).SetEase(Tween.EaseType.Out);
    }
}
