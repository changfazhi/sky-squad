using Godot;
using SkySquad.Core.Random;

namespace SkySquad.Game.Battle;

/// <summary>
/// The SKILLSHOT play area (Phase 6b): our caster stands at the bottom centre, the enemy target dodges around the
/// top of the arena (left/right/up/down and diagonals, bouncing off the walls), and the player casts one spell.
/// A click or tap fires a projectile from the caster toward that point; it hits if it touches the target circle
/// during its flight. Drawn in code. <see cref="MatchScreen"/> steps it with its own clock (so autoplay speed-up
/// works) and hands the result to the sim as player input, like a shotcall answer: the match stays deterministic.
/// </summary>
public partial class SkillshotArena : Control
{
    public const float W = 1400, H = 640;
    private const float ProjectileSpeed = 1700, ProjectileRadius = 16, SpriteScale = 3;
    private static readonly Vector2[] Directions =
    [
        new(1, 0), new(-1, 0), new(0, 1), new(0, -1),
        new Vector2(1, 1).Normalized(), new Vector2(-1, 1).Normalized(), new Vector2(1, -1).Normalized(), new Vector2(-1, -1).Normalized(),
    ];

    private readonly Texture2D _caster, _target;
    private readonly float _radius, _speed;
    private readonly SeededRng _rng;
    private Vector2 _targetPos, _velocity;
    private double _turnIn;
    private Vector2? _shot;
    private Vector2 _shotDir;
    private bool? _forced;
    private readonly List<Vector2> _trail = [];
    private float _flash, _time;

    /// <summary>Set once the projectile hits or leaves the arena.</summary>
    public bool? Result { get; private set; }
    public bool Fired => _shot is not null || Result is not null;
    public Vector2 CasterPos => new(W / 2, H - 70);

    /// <param name="radius">Target radius in px (<c>MinigameRules.TargetRadius</c>).</param>
    /// <param name="speed">Target speed in px per second (<c>MinigameRules.TargetSpeed</c>).</param>
    /// <param name="seed">Cosmetic: where the target starts and how it turns.</param>
    public SkillshotArena(Texture2D caster, Texture2D target, float radius, float speed, ulong seed)
    {
        _caster = caster;
        _target = target;
        _radius = radius;
        _speed = speed;
        _rng = new SeededRng(seed);
        CustomMinimumSize = new Vector2(W, H);
        MouseFilter = MouseFilterEnum.Stop;
        _targetPos = new Vector2(W * (0.2f + 0.6f * (float)_rng.NextDouble()), TopBand(0.5f));
        Turn();
    }

    private float TopBand(float t) => _radius + 10 + t * (H * 0.62f - 2 * _radius);
    private Rect2 Bounds => new(_radius + 6, _radius + 6, W - 2 * _radius - 12, H * 0.62f - 2 * _radius);

    private void Turn()
    {
        _velocity = Directions[_rng.NextInt(Directions.Length)] * _speed;
        _turnIn = 0.45 + 0.6 * _rng.NextDouble();
    }

    /// <summary>Casts toward <paramref name="point"/> (arena coordinates). Ignored after the first cast.</summary>
    public void Fire(Vector2 point)
    {
        if (Fired) return;
        var dir = point - CasterPos;
        if (dir.Y > -20) dir.Y = -20; // never backwards into the caster's own feet
        _shotDir = dir.Normalized();
        _shot = CasterPos;
    }

    /// <summary>Autoplay: a cast with a known result. A hit homes in on the target; a miss flies past it.</summary>
    public void FireAs(bool hit)
    {
        if (Fired) return;
        _forced = hit;
        var lead = _targetPos + _velocity * 0.25f;
        Fire(hit ? lead : lead + new Vector2(_targetPos.X < W / 2 ? 1 : -1, 0) * (_radius * 2.6f + 60));
    }

    /// <summary>Moves the target and the projectile by <paramref name="delta"/> seconds.</summary>
    public void Step(double delta)
    {
        float dt = (float)delta;
        _time += dt;
        _flash = Mathf.Max(0, _flash - dt * 2.5f);
        if (Result is null)
        {
            _turnIn -= delta;
            if (_turnIn <= 0) Turn();
            _targetPos += _velocity * dt;
            var b = Bounds;
            if (_targetPos.X < b.Position.X || _targetPos.X > b.End.X) _velocity.X = -_velocity.X;
            if (_targetPos.Y < b.Position.Y || _targetPos.Y > b.End.Y) _velocity.Y = -_velocity.Y;
            _targetPos = _targetPos.Clamp(b.Position, b.End);
        }
        if (_shot is { } p)
        {
            // Small sub-steps so a fast projectile can't skip over a small target.
            int steps = Math.Max(1, (int)Math.Ceiling(ProjectileSpeed * dt / 8));
            for (int i = 0; i < steps && _shot is not null; i++)
            {
                if (_forced == true) _shotDir = (_targetPos - p).Normalized(); // the bot's hit: home in
                p += _shotDir * ProjectileSpeed * dt / steps;
                _shot = p;
                bool touching = p.DistanceTo(_targetPos) <= _radius + ProjectileRadius;
                if (touching && _forced != false) Resolve(true);
                else if (p.X < -40 || p.X > W + 40 || p.Y < -40) Resolve(false);
            }
            _trail.Add(p);
            if (_trail.Count > 10) _trail.RemoveAt(0);
        }
        QueueRedraw();
    }

    private void Resolve(bool hit)
    {
        Result = hit;
        _shot = null;
        _flash = 1;
    }

    public override void _Draw()
    {
        // Arena: dark floor with a pixel grid, a frame, and the caster's pad.
        DrawRect(new Rect2(0, 0, W, H), new Color("0a1a2e"));
        for (float x = 0; x < W; x += 70) DrawLine(new Vector2(x, 0), new Vector2(x, H), new Color("12263f"), 2);
        for (float y = 0; y < H; y += 70) DrawLine(new Vector2(0, y), new Vector2(W, y), new Color("12263f"), 2);
        DrawRect(new Rect2(0, 0, W, H), UiStyle.PanelLight, false, 6);
        // The caster's pad: a flat ellipse under the feet, inside the arena.
        DrawSetTransform(CasterPos + new Vector2(0, 38), 0, new Vector2(1, 0.28f));
        DrawCircle(Vector2.Zero, 90, new Color("1d3a63"));
        DrawSetTransform(Vector2.Zero, 0, Vector2.One);

        // Aim line toward the mouse while the shot is still in hand.
        if (!Fired && !GameFlow.Instance.BotDriven)
        {
            var aim = GetLocalMousePosition();
            var dir = (aim - CasterPos).Normalized();
            for (int i = 1; i < 14; i++) DrawCircle(CasterPos + dir * (i * 42), 5, new Color(1, 1, 1, 0.35f));
        }

        // Target: a pulsing red ring with the enemy sprite inside.
        bool hit = Result == true;
        var ring = Result switch { true => UiStyle.Gold, false => UiStyle.Rival, _ => UiStyle.Rival };
        float pulse = 1 + 0.06f * Mathf.Sin(_time * 10);
        DrawCircle(_targetPos, _radius * pulse, new Color(ring, 0.18f + 0.5f * _flash));
        DrawArc(_targetPos, _radius * pulse, 0, Mathf.Tau, 48, ring, 6);
        // The sprite fits inside the ring (the ring is the hitbox).
        var tSize = new Vector2(PixelArt.UnitW, PixelArt.UnitH) * (1.75f * _radius / PixelArt.UnitH);
        DrawTextureRect(_target, new Rect2(_targetPos - tSize / 2, tSize), false, hit ? new Color(1, 1, 1, 0.45f) : Colors.White);
        if (hit)
            for (int i = 0; i < 8; i++)
            {
                float a = i * Mathf.Tau / 8;
                var d = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                DrawLine(_targetPos + d * _radius * 0.6f, _targetPos + d * _radius * (1.4f + _flash), UiStyle.Gold, 6);
            }

        // Caster, facing up-right, and the projectile with a short trail.
        var cSize = new Vector2(PixelArt.UnitW, PixelArt.UnitH) * SpriteScale;
        DrawTextureRect(_caster, new Rect2(CasterPos - new Vector2(cSize.X / 2, cSize.Y - 40), cSize), false);
        for (int i = 0; i < _trail.Count; i++)
            DrawCircle(_trail[i], ProjectileRadius * (0.4f + 0.6f * i / _trail.Count), new Color(UiStyle.Cloud9, 0.15f + 0.5f * i / _trail.Count));
        if (_shot is { } s)
        {
            DrawCircle(s, ProjectileRadius + 6, new Color(UiStyle.Cloud9, 0.4f));
            DrawCircle(s, ProjectileRadius, Colors.White);
        }
        else if (_trail.Count > 0 && Result is not null) _trail.Clear();
    }
}
