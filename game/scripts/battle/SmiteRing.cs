using Godot;

namespace SkySquad.Game.Battle;

/// <summary>
/// The SMITE DUEL ring (Phase 6b): a circle with a highlighted segment and a spinning needle. The player stops the
/// needle (SPACE, click or tap); landing inside the segment is a hit. Drawn in code; the result is handed to the sim
/// as a player input, like a shotcall answer, so the match stays deterministic.
/// </summary>
public partial class SmiteRing : Control
{
    private const float Radius = 190;
    private float _needle;      // degrees, 0 = up, clockwise
    private float _segStart, _segSize, _speed;
    private bool _stopped;
    private float _flash;

    public bool Stopped => _stopped;
    public bool Hit { get; private set; }

    /// <param name="segmentStart">Where the segment begins (degrees), varied per duel.</param>
    /// <param name="segmentSize">Segment width in degrees (wider with a high-Mechanics jungler).</param>
    /// <param name="speed">Needle speed in degrees per second (faster on later stages).</param>
    public SmiteRing(float segmentStart, float segmentSize, float speed)
    {
        _segStart = segmentStart;
        _segSize = segmentSize;
        _speed = speed;
        CustomMinimumSize = new Vector2(Radius * 2 + 40, Radius * 2 + 40);
        MouseFilter = MouseFilterEnum.Ignore;
    }

    public override void _Process(double delta)
    {
        if (!_stopped) _needle = (_needle + _speed * (float)delta) % 360f;
        _flash = Mathf.Max(0, _flash - (float)delta * 2f);
        QueueRedraw();
    }

    /// <summary>Stops the needle where it is (a real press).</summary>
    public bool Stop()
    {
        if (_stopped) return Hit;
        _stopped = true;
        Hit = Inside(_needle);
        _flash = 1;
        return Hit;
    }

    /// <summary>Stops the needle with a known result (autoplay and timeouts): inside the segment or just outside it.</summary>
    public void StopAs(bool hit)
    {
        if (_stopped) return;
        _needle = hit ? (_segStart + _segSize / 2) % 360f : (_segStart + _segSize + 25) % 360f;
        _stopped = true;
        Hit = hit;
        _flash = 1;
    }

    private bool Inside(float angle)
    {
        float d = (angle - _segStart + 360f) % 360f;
        return d <= _segSize;
    }

    public override void _Draw()
    {
        var c = Size / 2;
        // Ring, segment, ticks.
        DrawArc(c, Radius, 0, Mathf.Tau, 96, new Color("13294a"), 34);
        DrawArc(c, Radius, 0, Mathf.Tau, 96, new Color("1d3a63"), 4);
        float a0 = Mathf.DegToRad(_segStart - 90), a1 = Mathf.DegToRad(_segStart + _segSize - 90);
        var seg = _stopped ? (Hit ? UiStyle.Good : UiStyle.Bad) : UiStyle.Gold;
        DrawArc(c, Radius, a0, a1, 32, seg.Lerp(Colors.White, _flash * 0.6f), 34);
        for (int i = 0; i < 12; i++)
        {
            float a = Mathf.DegToRad(i * 30 - 90);
            var dir = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
            DrawLine(c + dir * (Radius + 20), c + dir * (Radius + 30), UiStyle.Dim, 3);
        }
        // The Leviathan's eye in the middle.
        DrawCircle(c, 70, new Color("2a4a6a"));
        DrawCircle(c, 46, new Color("6ad0c0"));
        DrawCircle(c, 18, new Color("0b1d33"));
        // Needle.
        float n = Mathf.DegToRad(_needle - 90);
        var tip = c + new Vector2(Mathf.Cos(n), Mathf.Sin(n)) * (Radius + 26);
        DrawLine(c, tip, Colors.White, 8);
        DrawCircle(tip, 10, _stopped ? seg : Colors.White);
        DrawCircle(c, 14, Colors.White);
    }
}
