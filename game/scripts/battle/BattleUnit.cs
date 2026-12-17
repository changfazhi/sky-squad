using Godot;
using SkySquad.Core.Models;
using Side = SkySquad.Core.Models.Side;

namespace SkySquad.Game.Battle;

/// <summary>
/// One player's chibi on the battle stage. The origin is the unit's feet. Actions are short tweens (dash, strike,
/// knockback, down, respawn); a new action replaces the running one, so overlapping events never queue up and
/// playback timing stays exactly as pacing.json says.
/// </summary>
public partial class BattleUnit : Node2D
{
    private const string FlashShaderCode =
        "shader_type canvas_item;\nuniform float flash = 0.0;\nuniform vec4 flash_color : source_color = vec4(1.0);\n" +
        "void fragment() { COLOR.rgb = mix(COLOR.rgb, flash_color.rgb, flash); }\n";

    private static Shader? _flashShader;

    public Player Player { get; }
    public Side Side { get; }
    public Vector2 Home { get; set; }
    public bool IsDown { get; private set; }

    private readonly Sprite2D _body;
    private readonly ShaderMaterial _material;
    private readonly Texture2D _idle, _attack;
    private Tween? _tween, _flashTween, _fadeTween;
    private readonly float _phase;
    private float _time;
    private float _hop;

    public BattleUnit(Player player, Hero hero, Side side, TeamPalette palette, bool pizza)
    {
        Player = player;
        Side = side;
        _phase = PixelArt.Hash(player.Id) % 628 / 100f;
        _idle = PixelArt.Unit(hero, palette, player.Handle, attack: false, pizza);
        _attack = PixelArt.Unit(hero, palette, player.Handle, attack: true, pizza);

        AddChild(new Sprite2D { Texture = PixelArt.Shadow(), Centered = true, Position = new Vector2(0, -1) });
        _flashShader ??= new Shader { Code = FlashShaderCode };
        _material = new ShaderMaterial { Shader = _flashShader };
        bool flip = side == Side.Red;
        _body = new Sprite2D
        {
            Texture = _idle,
            Centered = false,
            FlipH = flip,
            Offset = new Vector2(flip ? -(PixelArt.UnitW - 18) : -18, -50),
            Material = _material,
        };
        AddChild(_body);
    }

    /// <summary>+1 toward the enemy (right for Cloud9, left for the rival).</summary>
    public float Facing => Side == Side.Blue ? 1 : -1;

    public override void _Process(double delta)
    {
        _time += (float)delta;
        if (IsDown) return;
        // Idle breathing (1 px) plus any victory hop.
        float bob = Mathf.Sin(_time * 4f + _phase) > 0.2f ? -1 : 0;
        _body.Position = new Vector2(0, Mathf.Round(bob - _hop));
    }

    private Tween Restart()
    {
        _tween?.Kill();
        _tween = CreateTween();
        return _tween;
    }

    private void Pose(bool attack) => _body.Texture = attack ? _attack : _idle;

    /// <summary>Run in from off-screen to the formation (match intro).</summary>
    public void RunIn(float delay)
    {
        Position = Home + new Vector2(-Facing * 260, 0);
        var t = Restart();
        t.TweenInterval(delay);
        t.TweenProperty(this, "position", Home, 0.45f).SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.Out);
    }

    /// <summary>
    /// Dash to <paramref name="target"/> in the attack pose and hold there. Then either dash home or, with
    /// <paramref name="hit"/>, take the blow: flash, knockback, and with <paramref name="fatal"/> drop and respawn later.
    /// </summary>
    public void Engage(Vector2 target, float delay = 0, float hold = 0.18f, bool hit = false, bool fatal = false, float respawnAfter = 1.1f)
    {
        if (IsDown) Respawn();
        var t = Restart();
        if (delay > 0) t.TweenInterval(delay);
        t.TweenCallback(Callable.From(() => Pose(true)));
        t.TweenProperty(this, "position", target, 0.12f).SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.Out);
        if (hold > 0) t.TweenInterval(hold);
        if (hit) AppendHit(t, target, fatal, respawnAfter);
        else
        {
            t.TweenCallback(Callable.From(() => Pose(false)));
            t.TweenProperty(this, "position", Home, 0.18f).SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.InOut);
        }
    }

    /// <summary>White hit-flash (the one-line shader) plus an optional colour.</summary>
    public void Flash(Color? colour = null, float seconds = 0.18f)
    {
        _material.SetShaderParameter("flash_color", colour ?? Colors.White);
        _flashTween?.Kill();
        _flashTween = CreateTween();
        _flashTween.TweenMethod(Callable.From<float>(v => _material.SetShaderParameter("flash", v)), 1f, 0f, seconds);
    }

    /// <summary>Takes a hit where it stands: flash and knockback. With <paramref name="fatal"/> the unit drops, then respawns at home.</summary>
    public void TakeHit(float delay, bool fatal, float respawnAfter = 1.1f)
    {
        if (IsDown) return;
        var t = Restart();
        if (delay > 0) t.TweenInterval(delay);
        AppendHit(t, Position, fatal, respawnAfter);
    }

    private void AppendHit(Tween t, Vector2 from, bool fatal, float respawnAfter)
    {
        t.TweenCallback(Callable.From(() =>
        {
            Pose(false);
            Flash();
        }));
        var knock = from + new Vector2(-Facing * (fatal ? 22 : 10), 0);
        t.TweenProperty(this, "position", knock, 0.1f).SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.Out);
        if (!fatal)
        {
            t.TweenProperty(this, "position", Home, 0.2f);
            return;
        }
        t.TweenCallback(Callable.From(() =>
        {
            IsDown = true;
            _fadeTween?.Kill();
            _body.Rotation = -Facing * Mathf.Pi / 2;
            _body.Position = new Vector2(-Facing * 10, 4);
            Modulate = new Color(0.55f, 0.55f, 0.65f, 0.8f);
        }));
        t.TweenInterval(respawnAfter);
        t.TweenCallback(Callable.From(Respawn));
    }

    public void Respawn()
    {
        IsDown = false;
        _body.Rotation = 0;
        Position = Home;
        Modulate = new Color(1, 1, 1, 0);
        // Its own tween: the next action (which restarts the main tween) must not cancel the fade-in.
        _fadeTween?.Kill();
        _fadeTween = CreateTween();
        _fadeTween.TweenProperty(this, "modulate", Colors.White, 0.2f);
    }

    /// <summary>End of match: winners hop, losers stay down.</summary>
    public void Celebrate()
    {
        if (IsDown) Respawn();
        var t = Restart();
        t.TweenProperty(this, "position", Home, 0.15f);
        for (int i = 0; i < 3; i++)
        {
            t.TweenMethod(Callable.From<float>(v => _hop = v), 0f, 8f, 0.12f).SetEase(Tween.EaseType.Out).SetTrans(Tween.TransitionType.Quad);
            t.TweenMethod(Callable.From<float>(v => _hop = v), 8f, 0f, 0.12f).SetEase(Tween.EaseType.In).SetTrans(Tween.TransitionType.Quad);
        }
    }

    public void Defeated()
    {
        if (IsDown) return;
        TakeHit(0, fatal: true, respawnAfter: 99);
    }
}
