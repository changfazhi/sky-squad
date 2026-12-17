using Godot;
using SkySquad.Core.Data;
using SkySquad.Core.Models;
using SkySquad.Core.Sim;
using SkySquad.Game.Audio;
using Side = SkySquad.Core.Models.Side;

namespace SkySquad.Game.Battle;

/// <summary>
/// The pixel battle stage on the match screen. Only this part is low-res: a 640×240 <see cref="SubViewport"/>
/// (nearest filter, pixel snap) shown ×3 by a <see cref="SubViewportContainer"/>, so it fills 1920×720 while every
/// other UI element stays crisp at 1080p. Text effects (damage numbers, SYNC!, ACE!, banners) are drawn on a crisp
/// layer above it, at canvas position ×3, so they read from 3 m away.
/// <para>It only replays the event log (<see cref="Play"/>); it never decides anything. All effects are short and run
/// alongside playback, so they never change match timing.</para>
/// <para>Phase 6 juice: every event has a sound, and impacts get a hit-stop (<see cref="HitStop"/>) that freezes only
/// the stage's sprites and effects for a few frames; the match clock keeps running, so booth pacing is unchanged.</para>
/// </summary>
public partial class BattleStage : Control
{
    public const int CanvasW = 640, CanvasH = 240, PixelScale = 3;
    private const float Centre = CanvasW / 2f;

    // Feet positions for Cloud9 (left); the rival mirrors them.
    private static readonly Dictionary<Role, Vector2> Formation = new()
    {
        [Role.Top] = new(212, 160),
        [Role.Jungle] = new(164, 174),
        [Role.Mid] = new(222, 190),
        [Role.Bot] = new(158, 206),
        [Role.Support] = new(210, 222),
    };
    private static readonly Dictionary<Lane, float> LaneY = new() { [Lane.Top] = 165, [Lane.Mid] = 190, [Lane.Bot] = 214 };
    private static readonly Dictionary<Lane, Vector2> TowerSpot = new() { [Lane.Top] = new(104, 150), [Lane.Mid] = new(84, 184), [Lane.Bot] = new(104, 218) };
    private static readonly Vector2 CoreSpot = new(40, 190);

    private readonly MatchSetup _setup;
    private readonly GameData _data;
    private readonly TeamPalette _blue, _red;
    private readonly Venue _venue;
    private readonly bool _pizza;

    private SubViewport _viewport = null!;
    private Backdrop _backdrop = null!;
    private Node2D _world = null!, _actors = null!, _fx = null!;
    private Control _text = null!;
    private readonly Dictionary<string, BattleUnit> _units = new();
    private readonly Dictionary<(Side Owner, Lane Lane), Sprite2D> _towers = new();
    private readonly Dictionary<Side, Sprite2D> _cores = new();
    private readonly Dictionary<ObjectiveKind, Sprite2D> _objectives = new();
    private float _time, _shake, _panTarget, _pan;
    /// <summary>Banner rows under the caster line (canvas y); a new banner takes the first free row so they never overlap.</summary>
    private static readonly int[] RibbonRows = [50, 72, 94];
    private readonly Control?[] _ribbons = new Control?[RibbonRows.Length];
    private readonly ulong[] _ribbonAge = new ulong[RibbonRows.Length];
    private ulong _ribbonCount;

    public BattleStage(MatchSetup setup, GameData data, Venue venue, bool pizzaSkin)
    {
        _setup = setup;
        _data = data;
        _venue = venue;
        _pizza = pizzaSkin;
        _blue = PixelArt.Cloud9;
        _red = PixelArt.Rival(setup.Red.Name);
        MouseFilter = MouseFilterEnum.Ignore;
        ClipContents = true;
    }

    /// <summary>The Cloud9 bot laner wears the Pizza Delivery skin (unlocked by the Cosplay Stream card).</summary>
    public bool HasPizza => _pizza;

    public static Vector2 HomeOf(Side side, Role role) =>
        side == Side.Blue ? Formation[role] : new Vector2(CanvasW - Formation[role].X, Formation[role].Y);

    public override void _Ready()
    {
        var container = new SubViewportContainer { Stretch = true, StretchShrink = PixelScale, MouseFilter = MouseFilterEnum.Ignore };
        container.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        container.TextureFilter = TextureFilterEnum.Nearest;
        AddChild(container);
        _viewport = new SubViewport
        {
            Size = new Vector2I(CanvasW, CanvasH),
            CanvasItemDefaultTextureFilter = Viewport.DefaultCanvasItemTextureFilter.Nearest,
            Snap2DTransformsToPixel = true,
            Snap2DVerticesToPixel = true,
            HandleInputLocally = false,
            Disable3D = true,
        };
        container.AddChild(_viewport);

        _world = new Node2D();
        _viewport.AddChild(_world);
        _world.AddChild(_backdrop = new Backdrop(_venue));
        _actors = new Node2D { YSortEnabled = true };
        _world.AddChild(_actors);
        _fx = new Node2D { ZIndex = 10 };
        _world.AddChild(_fx);

        foreach (var side in new[] { Side.Blue, Side.Red })
        {
            var pal = side == Side.Blue ? _blue : _red;
            var core = new Sprite2D { Texture = PixelArt.Core(pal), Centered = false, Offset = new Vector2(-11, -33), Position = Mirror(side, CoreSpot), FlipH = side == Side.Red };
            _actors.AddChild(core);
            _cores[side] = core;
            foreach (var lane in TowerSpot.Keys)
            {
                var tower = new Sprite2D { Texture = PixelArt.Tower(pal, 3), Centered = false, Offset = new Vector2(-8, -33), Position = Mirror(side, TowerSpot[lane]) };
                _actors.AddChild(tower);
                _towers[(side, lane)] = tower;
            }
            var team = _setup.TeamOf(side);
            var comp = _setup.CompOf(side);
            foreach (var role in Roles.All)
            {
                var player = team[role];
                bool pizza = side == Side.Blue && role == Role.Bot && _pizza;
                var unit = new BattleUnit(player, comp[role], side, pal, pizza) { Home = HomeOf(side, role) };
                unit.Position = unit.Home;
                _actors.AddChild(unit);
                _units[player.Id] = unit;
            }
        }

        _text = new Control { MouseFilter = MouseFilterEnum.Ignore };
        _text.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        AddChild(_text);
    }

    private static Vector2 Mirror(Side side, Vector2 p) => side == Side.Blue ? p : new Vector2(CanvasW - p.X, p.Y);

    public override void _Process(double delta)
    {
        _time += (float)delta;
        // A slow idle drift plus a nudge toward the action: parallax does the rest.
        _pan = Mathf.Lerp(_pan, _panTarget, Mathf.Min(1f, (float)delta * 3f));
        _panTarget = Mathf.Lerp(_panTarget, 0, Mathf.Min(1f, (float)delta * 0.8f));
        float drift = Mathf.Sin(_time * 0.35f) * 4f;
        _backdrop.Pan = _pan + drift;
        _shake = Mathf.Max(0, _shake - (float)delta * 12f);
        float shakeX = _shake > 0 ? Mathf.Round(Mathf.Sin(_time * 90f) * _shake) : 0;
        _world.Position = new Vector2(shakeX, 0);
        _actors.Position = new Vector2(Mathf.Round(_pan + drift), 0);
        _fx.Position = _actors.Position;
        // Objectives hover.
        foreach (var (kind, sprite) in _objectives)
            sprite.Offset = new Vector2(sprite.Offset.X, (kind == ObjectiveKind.Thunderbird ? -10 : -15) + Mathf.Round(Mathf.Sin(_time * 3f) * 2f));
    }

    /// <summary>Match intro: both squads run into formation.</summary>
    public void Intro()
    {
        int i = 0;
        foreach (var unit in _units.Values) unit.RunIn(0.05f * (i++ % 5));
    }

    // ------------------------------------------------------------------ events

    /// <summary>Animates one event from the log. <paramref name="index"/> is its index in <see cref="MatchSim.Events"/>.</summary>
    public void Play(MatchEvent e, int index, MatchSim sim)
    {
        switch (e)
        {
            case LaneKill k: LaneKill(k, index); break;
            case TeamFight f: TeamFight(f, index, sim); break;
            case ObjectiveSpawned o:
                SpawnObjective(o.Objective);
                PlaySfx(Audio.Sfx.Whoosh);
                break;
            case ObjectiveTaken o: TakeObjective(o); break;
            case TowerDestroyed t: Tower(t); break;
            case CoreDestroyed c: Core(c.Side); break;
            case SmiteDuel d:
                // The steal itself (the Leviathan flies over on the ObjectiveTaken that follows).
                Ribbon(d.Hit ? (d.Side == Side.Blue ? "SMITE STEAL!" : "STOLEN!") : "SMITE MISSED", d.Hit ? UiStyle.Gold : UiStyle.Call, 0);
                if (d.Hit) { Shake(5f); HitStop(0.02f, 0.1f); }
                break;
            case MinigamePlayed g:
                // OUTPLAY / SKILLSHOT (Phase 6b); the kill itself animates on the LaneKill that follows.
                Ribbon((g.Kind, g.Success) switch
                {
                    (MinigameKind.Outplay, true) => "OUTPLAYED!",
                    (MinigameKind.Outplay, false) => "DUEL LOST",
                    (MinigameKind.Skillshot, true) => "PICK-OFF!",
                    _ => "MISSED SKILLSHOT",
                }, g.Success ? UiStyle.Gold : UiStyle.Call, 0);
                if (g.Success) Shake(4f);
                else if (_units.TryGetValue(g.PlayerId, out var caster)) caster.Flash(UiStyle.Call, 0.3f);
                break;
            case ShotcallMade { WasGoodCall: false } m when m.Side == Side.Blue:
                Ribbon("MISCALL...", UiStyle.Call, 70);
                PlaySfx(Audio.Sfx.BadCall);
                foreach (var u in Team(Side.Blue)) u.Flash(UiStyle.Call, 0.3f);
                break;
            case MatchEnded m:
                PlaySfx(m.Winner == Side.Blue ? Audio.Sfx.Victory : Audio.Sfx.Defeat, delay: 0.3f);
                CrowdReact(m.Winner == Side.Blue ? Audio.Sfx.Roar : Audio.Sfx.Groan, 0.1f);
                foreach (var u in Team(m.Winner)) u.Celebrate();
                foreach (var u in Team(m.Winner.Opponent())) u.Defeated();
                break;
        }
    }

    private IEnumerable<BattleUnit> Team(Side side) => _units.Values.Where(u => u.Side == side);

    private void LaneKill(LaneKill k, int index)
    {
        if (!_units.TryGetValue(k.KillerId, out var killer) || !_units.TryGetValue(k.VictimId, out var victim)) return;
        float y = LaneY[k.Lane];
        float dir = killer.Facing;
        var clash = new Vector2(Centre, y);
        killer.Engage(clash - new Vector2(dir * 14, 0), hold: 0.16f);
        victim.Engage(clash + new Vector2(dir * 14, 0), hold: 0.02f, hit: true, fatal: true);
        if (k.IsGank)
        {
            var jungler = _units.Values.FirstOrDefault(u => u.Side == k.Side && u.Player.Role == Role.Jungle && u != killer);
            jungler?.Engage(clash - new Vector2(dir * 26, 10), delay: 0.03f, hold: 0.12f);
        }
        Spark(clash, 0.12f, Colors.White);
        Spark(clash + new Vector2(dir * 8, -10), 0.16f, UiStyle.Gold);
        int dmg = 480 + (int)(PixelArt.Hash($"lk{index}") % 900);
        Number(dmg.ToString(System.Globalization.CultureInfo.InvariantCulture), clash + new Vector2(dir * 18, -40), 0.12f, k.Side == Side.Blue ? UiStyle.Gold : UiStyle.Rival);
        if (k.IsGank)
            Ribbon(k.Side == Side.Blue && index % 2 == 0 ? "JUNGLE DIFF!" : "GANK!", k.Side == Side.Blue ? UiStyle.Cloud9 : UiStyle.Rival, 60, small: true);
        // Chat-style bubbles: the winner gloats now and then, the victim types "?".
        uint roll = PixelArt.Hash($"bubble{index}") % 6;
        if (roll < 2) Bubble(killer, roll == 0 ? "EZ" : "outplayed", 0.35f);
        else if (roll < 4) Bubble(victim, "?", 0.4f);
        PlaySfx(Audio.Sfx.Kill, 0.12f, 0.92f + PixelArt.Hash($"p{index}") % 16 / 100f);
        HitStop(0.13f, 0.07f);
        Nudge(k.Side == Side.Blue ? 6 : -6, 1.5f);
    }

    private void TeamFight(TeamFight f, int index, MatchSim sim)
    {
        var winner = f.Winner;
        var loser = winner.Opponent();
        // Who goes down: the players whose tilt rose in this fight (the sim tilts every victim), topped up if needed.
        var down = Victims(loser, f.WinnerKills, index, sim).Concat(Victims(winner, f.LoserKills, index, sim)).ToHashSet();
        foreach (var u in _units.Values)
        {
            float delay = (PixelArt.Hash(u.Player.Id) % 5) * 0.02f;
            var target = new Vector2(u.Home.X + (Centre - u.Home.X) * 0.72f - u.Facing * 8, u.Home.Y);
            bool dies = down.Contains(u);
            u.Engage(target, delay, hold: (dies ? 0.5f : 0.62f) - delay - 0.12f, hit: dies, fatal: true, respawnAfter: 1.0f);
        }
        // Sparks and numbers across the clash line.
        int hits = 6 + f.WinnerKills * 4 + f.LoserKills * 2 + (int)(PixelArt.Hash($"h{index}") % 5);
        for (int i = 0; i < 7; i++)
        {
            uint h = PixelArt.Hash($"tf{index}:{i}");
            var at = new Vector2(Centre - 26 + h % 52, 160 + h / 52 % 64);
            Spark(at, 0.16f + i * 0.05f, i % 2 == 0 ? Colors.White : UiStyle.Gold);
            if (i < 4) Number((300 + h % 1200).ToString(System.Globalization.CultureInfo.InvariantCulture), at + new Vector2(0, -30), 0.18f + i * 0.06f, i % 2 == 0 ? UiStyle.Gold : UiStyle.Text);
        }
        HitCounter(hits, winner);
        PlaySfx(Audio.Sfx.Fight, 0.16f);
        if (f.WinnerKills < 5) CrowdReact(winner == Side.Blue ? Audio.Sfx.Cheer : null, 0.45f);
        HitStop(0.2f, 0.09f);

        // SYNC!: the winner's synergy heroes strike on the same frame.
        var pair = SynergyPair(winner);
        if (pair is { } p)
        {
            foreach (var u in new[] { p.A, p.B })
                GetTree().CreateTimer(0.22f, processAlways: false).Timeout += () => { if (IsInstanceValid(u)) u.Flash(UiStyle.Gold, 0.3f); };
            var mid = (p.A.Home + p.B.Home) / 2 + new Vector2((Centre - (p.A.Home.X + p.B.Home.X) / 2) * 0.72f, -46);
            Pop($"SYNC!  {p.Name.ToUpperInvariant()}", mid, 0.22f, UiStyle.Gold, 44);
        }

        Shake(3f, 0.5f);
        if (pair is not null) PlaySfx(Audio.Sfx.Synergy, 0.22f);
        if (f.WinnerKills >= 5)
        {
            Banner("ACE!", winner == Side.Blue ? UiStyle.Gold : UiStyle.Rival, 0.5f);
            if (winner == Side.Blue) Ribbon("POGGERS", UiStyle.Gold, 0, delay: 1.0f);
            var cheer = Team(winner).ToList();
            Bubble(cheer[(int)(PixelArt.Hash($"ace{index}") % cheer.Count)], "POG", 0.7f);
            var sad = Team(loser).ToList();
            Bubble(sad[(int)(PixelArt.Hash($"ff{index}") % sad.Count)], "ff15?", 0.9f);
            PlaySfx(Audio.Sfx.Ace, 0.5f);
            CrowdReact(winner == Side.Blue ? Audio.Sfx.Roar : Audio.Sfx.Groan, 0.55f);
            HitStop(0.5f, 0.1f);
        }
        else Ribbon($"{(winner == Side.Blue ? _setup.Blue.Name : _setup.Red.Name).ToUpperInvariant()} WIN THE FIGHT  {f.WinnerKills}-{f.LoserKills}",
            winner == Side.Blue ? UiStyle.Cloud9 : UiStyle.Rival, 66, delay: 0.5f);
    }

    private IEnumerable<BattleUnit> Victims(Side side, int count, int index, MatchSim sim)
    {
        if (count <= 0) return [];
        var team = Team(side).ToList();
        var rose = team.Where(u => sim.TiltAt(index, u.Player.Id) > sim.TiltAt(index - 1, u.Player.Id) + 1e-9).ToList();
        var rest = team.Except(rose).OrderBy(u => PixelArt.Hash($"{u.Player.Id}:{index}")).ToList();
        return rose.Concat(rest).Take(count);
    }

    private (BattleUnit A, BattleUnit B, string Name)? SynergyPair(Side side)
    {
        var comp = _setup.CompOf(side);
        var team = _setup.TeamOf(side);
        foreach (var syn in _data.Matchups.Synergies)
        {
            var a = Roles.All.FirstOrDefault(r => comp[r].Class == syn.A, (Role)(-1));
            var b = Roles.All.FirstOrDefault(r => comp[r].Class == syn.B && r != a, (Role)(-1));
            if ((int)a >= 0 && (int)b >= 0) return (_units[team[a].Id], _units[team[b].Id], syn.Name);
        }
        foreach (var syn in _setup.SynergiesOf(side)) // role pairs from Scrim Block cards
            return (_units[team[syn.A].Id], _units[team[syn.B].Id], "Scrim Block");
        return null;
    }

    private void SpawnObjective(ObjectiveKind kind)
    {
        if (_objectives.ContainsKey(kind)) return;
        var tex = PixelArt.Objective(kind);
        var pos = kind == ObjectiveKind.Thunderbird ? new Vector2(Centre - 24, 120) : new Vector2(Centre + 22, 136);
        var sprite = new Sprite2D { Texture = tex, Centered = true, Position = pos, Modulate = new Color(1, 1, 1, 0) };
        _fx.AddChild(sprite);
        _objectives[kind] = sprite;
        var t = sprite.CreateTween();
        t.TweenProperty(sprite, "modulate", Colors.White, 0.3f);
        Ribbon($"{kind.ToString().ToUpperInvariant()} IS UP", UiStyle.Dim, 50, small: true);
    }

    private void TakeObjective(ObjectiveTaken o)
    {
        var colour = o.Side == Side.Blue ? UiStyle.Cloud9 : UiStyle.Rival;
        string who = (o.Side == Side.Blue ? _setup.Blue.Name : _setup.Red.Name).ToUpperInvariant();
        Ribbon($"{who} TAKE THE {o.Objective.ToString().ToUpperInvariant()}", colour, 50);
        PlaySfx(Audio.Sfx.Objective);
        CrowdReact(o.Side == Side.Blue ? (o.Objective == ObjectiveKind.Leviathan ? Audio.Sfx.Roar : Audio.Sfx.Cheer) : (o.Contested ? Audio.Sfx.Groan : null), 0.15f);
        if (!_objectives.Remove(o.Objective, out var sprite))
        {
            sprite = new Sprite2D { Texture = PixelArt.Objective(o.Objective), Position = new Vector2(Centre, 126) };
            _fx.AddChild(sprite);
        }
        var target = Mirror(o.Side, new Vector2(120, 110));
        var t = sprite.CreateTween();
        t.TweenProperty(sprite, "modulate", new Color(3, 3, 3, 1), 0.08f);
        t.TweenProperty(sprite, "modulate", Colors.White, 0.08f);
        t.TweenProperty(sprite, "position", target, 0.35f).SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.In);
        t.Parallel().TweenProperty(sprite, "modulate", new Color(1, 1, 1, 0), 0.35f);
        t.TweenCallback(Callable.From(sprite.QueueFree));
        foreach (var u in Team(o.Side)) u.Flash(colour.Lightened(0.4f), 0.25f);
        Nudge(o.Side == Side.Blue ? -8 : 8, 1);
    }

    private void Tower(TowerDestroyed t)
    {
        var owner = t.Side.Opponent();
        if (!_towers.TryGetValue((owner, t.Lane), out var tower)) return;
        var pal = owner == Side.Blue ? _blue : _red;
        tower.Texture = PixelArt.Tower(pal, t.TowersLeftInLane);
        Spark(tower.Position + new Vector2(0, -18), 0, UiStyle.Gold);
        Debris(tower.Position + new Vector2(0, -14), pal.Main);
        Shake(2f, 0.3f);
        PlaySfx(Audio.Sfx.Tower);
        var flash = tower.CreateTween();
        flash.TweenProperty(tower, "modulate", new Color(3, 3, 3, 1), 0.06f);
        flash.TweenProperty(tower, "modulate", Colors.White, 0.15f);
        string who = (t.Side == Side.Blue ? _setup.Blue.Name : _setup.Red.Name).ToUpperInvariant();
        Ribbon($"{who} TAKE A {t.Lane.ToString().ToUpperInvariant()} TOWER", t.Side == Side.Blue ? UiStyle.Cloud9 : UiStyle.Rival, 66, small: true);
    }

    private void Core(Side destroyer)
    {
        var owner = destroyer.Opponent();
        var core = _cores[owner];
        Spark(core.Position + new Vector2(0, -16), 0, Colors.White);
        Spark(core.Position + new Vector2(-6, -24), 0.08f, UiStyle.Gold);
        Debris(core.Position + new Vector2(0, -16), (owner == Side.Blue ? _blue : _red).Light, 24);
        Shake(5f, 0.6f);
        PlaySfx(Audio.Sfx.Core);
        HitStop(0.05f, 0.12f);
        var t = core.CreateTween();
        t.TweenProperty(core, "modulate", new Color(4, 4, 4, 1), 0.1f);
        t.TweenProperty(core, "modulate", new Color(1, 1, 1, 0), 0.4f);
    }

    // ------------------------------------------------------------------ effects

    /// <summary>Nudges the camera; parallax layers follow at their own speed.</summary>
    private void Nudge(float amount, float _) => _panTarget = Mathf.Clamp(_panTarget + amount, -14, 14);

    /// <summary>Shakes the stage by up to <paramref name="pixels"/> canvas pixels (decays on its own).</summary>
    public void Shake(float pixels, float _ = 0) => _shake = Mathf.Max(_shake, pixels);

    /// <summary>
    /// Hit-stop: <paramref name="at"/> seconds from now, freezes the units, effects and text pops for
    /// <paramref name="duration"/> seconds (their tweens are bound to them, so they pause too). Playback keeps going.
    /// </summary>
    public void HitStop(float at, float duration)
    {
        Later(at, () =>
        {
            _world.ProcessMode = ProcessModeEnum.Disabled;
            _text.ProcessMode = ProcessModeEnum.Disabled;
            GetTree().CreateTimer(duration).Timeout += () =>
            {
                if (!IsInstanceValid(this)) return;
                _world.ProcessMode = ProcessModeEnum.Inherit;
                _text.ProcessMode = ProcessModeEnum.Inherit;
            };
        });
    }

    private void PlaySfx(Sfx id, float delay = 0, float pitch = 1f)
    {
        var sound = GameFlow.Instance.Sound;
        if (delay <= 0) sound.Play(id, pitch);
        else Later(delay, () => sound.Play(id, pitch));
    }

    /// <summary>A crowd reaction (Phase 6b): only where there is a crowd (National Finals on, see Sound.SetCrowd).</summary>
    private void CrowdReact(Sfx? id, float delay)
    {
        if (id is not { } sfx) return;
        Later(delay, () => GameFlow.Instance.Sound.Crowd(sfx));
    }

    private void Later(float delay, Action action)
    {
        if (delay <= 0)
        {
            action();
            return;
        }
        GetTree().CreateTimer(delay).Timeout += () =>
        {
            if (IsInstanceValid(this) && IsInsideTree()) action();
        };
    }

    private void Spark(Vector2 at, float delay, Color colour)
    {
        var s = new Sprite2D { Texture = PixelArt.Spark(colour), Position = at, Scale = Vector2.Zero };
        _fx.AddChild(s);
        var t = s.CreateTween();
        if (delay > 0) t.TweenInterval(delay);
        t.TweenProperty(s, "scale", new Vector2(1.6f, 1.6f), 0.06f);
        t.TweenProperty(s, "scale", new Vector2(0.4f, 0.4f), 0.12f);
        t.Parallel().TweenProperty(s, "modulate", new Color(1, 1, 1, 0), 0.12f);
        t.TweenCallback(Callable.From(s.QueueFree));
    }

    private void Debris(Vector2 at, Color colour, int count = 12)
    {
        for (int i = 0; i < count; i++)
        {
            uint h = PixelArt.Hash($"d{at}{i}{_time}");
            var p = new Sprite2D { Texture = PixelArt.Pixel(), Position = at, Scale = new Vector2(2, 2), Modulate = i % 3 == 0 ? Colors.White : colour };
            _fx.AddChild(p);
            var to = at + new Vector2((int)(h % 40) - 20, (int)(h / 40 % 30) - 18);
            var t = p.CreateTween();
            t.TweenProperty(p, "position", to, 0.3f).SetEase(Tween.EaseType.Out).SetTrans(Tween.TransitionType.Quad);
            t.TweenProperty(p, "position", to + new Vector2(0, 14), 0.2f).SetEase(Tween.EaseType.In);
            t.Parallel().TweenProperty(p, "modulate:a", 0f, 0.2f);
            t.TweenCallback(Callable.From(p.QueueFree));
        }
    }

    /// <summary>A crisp text pop at a canvas position (drawn at ×3 on the 1080p layer).</summary>
    private Label Pop(string text, Vector2 canvasPos, float delay, Color colour, int size, float life = 0.7f)
    {
        var label = UiStyle.Label(text, size, colour);
        label.AddThemeConstantOverride("outline_size", Math.Max(8, size / 5));
        label.AddThemeColorOverride("font_outline_color", new Color("0b0b16"));
        label.MouseFilter = MouseFilterEnum.Ignore;
        label.Modulate = new Color(1, 1, 1, 0);
        _text.AddChild(label);
        var screen = (canvasPos + _actors.Position) * PixelScale;
        label.ResetSize();
        label.Position = screen - label.Size / 2;
        label.PivotOffset = label.Size / 2;
        var t = label.CreateTween();
        if (delay > 0) t.TweenInterval(delay);
        t.TweenProperty(label, "modulate:a", 1f, 0.01f);
        t.TweenProperty(label, "scale", new Vector2(1.25f, 1.25f), 0.06f).From(new Vector2(0.6f, 0.6f));
        t.TweenProperty(label, "scale", Vector2.One, 0.08f);
        t.TweenProperty(label, "position:y", label.Position.Y - 36, life).SetEase(Tween.EaseType.Out).SetTrans(Tween.TransitionType.Quad);
        t.Parallel().TweenProperty(label, "modulate:a", 0f, life * 0.5f).SetDelay(life * 0.5f);
        t.TweenCallback(Callable.From(label.QueueFree));
        return label;
    }

    private void Number(string text, Vector2 canvasPos, float delay, Color colour) => Pop(text, canvasPos, delay, colour, UiStyle.Big + 8);

    private void HitCounter(int hits, Side side)
    {
        var at = new Vector2(side == Side.Blue ? 150 : CanvasW - 150, 104);
        var label = Pop("1 HITS", at, 0.12f, side == Side.Blue ? UiStyle.Gold : UiStyle.Rival, UiStyle.Title, life: 1.0f);
        var t = label.CreateTween();
        t.TweenInterval(0.12f);
        t.TweenMethod(Callable.From<int>(v => label.Text = $"{v} HITS"), 1, hits, 0.4f);
    }

    /// <summary>A banner across the stage: big text on a dark band, in the first free banner row.</summary>
    private void Ribbon(string text, Color colour, int _, float delay = 0, bool small = false)
    {
        int row = Array.FindIndex(_ribbons, r => r is null || !IsInstanceValid(r) || r.IsQueuedForDeletion());
        if (row < 0)
        {
            // All rows busy: the oldest banner makes room.
            row = Array.IndexOf(_ribbonAge, _ribbonAge.Min());
            _ribbons[row]!.QueueFree();
        }
        int y = RibbonRows[row];
        var band = new PanelContainer { MouseFilter = MouseFilterEnum.Ignore, Modulate = new Color(1, 1, 1, 0) };
        band.AddThemeStyleboxOverride("panel", UiStyle.Box(new Color(0.03f, 0.05f, 0.12f, 0.82f), colour, 4, 0, 10));
        var label = UiStyle.Label(text, small ? UiStyle.Body : UiStyle.Big, colour.Lightened(0.25f));
        label.MouseFilter = MouseFilterEnum.Ignore;
        band.AddChild(label);
        _text.AddChild(band);
        _ribbons[row] = band;
        _ribbonAge[row] = ++_ribbonCount;
        band.ResetSize();
        band.Position = new Vector2((CanvasW * PixelScale - band.Size.X) / 2, y * PixelScale - band.Size.Y / 2);
        var t = band.CreateTween();
        if (delay > 0) t.TweenInterval(delay);
        t.TweenProperty(band, "modulate:a", 1f, 0.08f);
        t.TweenInterval(0.65f);
        t.TweenProperty(band, "modulate:a", 0f, 0.2f);
        t.TweenCallback(Callable.From(band.QueueFree));
    }

    /// <summary>A chat-style speech bubble over a unit's head (crisp text layer), for a second. Cosmetic only.</summary>
    private void Bubble(BattleUnit unit, string text, float delay)
    {
        var bubble = new PanelContainer { MouseFilter = MouseFilterEnum.Ignore, Modulate = new Color(1, 1, 1, 0) };
        bubble.AddThemeStyleboxOverride("panel", UiStyle.Box(new Color("f2f6ff"), new Color("0b0b16"), 3, 0, 6));
        var label = UiStyle.Label(text, UiStyle.Small, new Color("0b0b16"));
        label.MouseFilter = MouseFilterEnum.Ignore;
        bubble.AddChild(label);
        _text.AddChild(bubble);
        bubble.ResetSize();
        var at = (unit.Home + new Vector2(0, -44) + _actors.Position) * PixelScale;
        bubble.Position = at - new Vector2(bubble.Size.X / 2, bubble.Size.Y);
        bubble.PivotOffset = new Vector2(bubble.Size.X / 2, bubble.Size.Y);
        var t = bubble.CreateTween();
        if (delay > 0) t.TweenInterval(delay);
        t.TweenProperty(bubble, "modulate:a", 1f, 0.01f);
        t.TweenProperty(bubble, "scale", Vector2.One, 0.12f).From(new Vector2(0.3f, 0.3f)).SetTrans(Tween.TransitionType.Back).SetEase(Tween.EaseType.Out);
        t.TweenInterval(0.9f);
        t.TweenProperty(bubble, "modulate:a", 0f, 0.2f);
        t.TweenCallback(Callable.From(bubble.QueueFree));
    }

    /// <summary>A giant word (ACE!) that punches in.</summary>
    private void Banner(string text, Color colour, float delay)
    {
        var label = Pop(text, new Vector2(Centre, 128), delay, colour, UiStyle.Huge + 60, life: 1.1f);
        label.AddThemeConstantOverride("outline_size", 24);
        Shake(4f, 0.4f);
    }
}
