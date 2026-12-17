using Godot;

namespace SkySquad.Game.Audio;

/// <summary>
/// A tiny chiptune synthesiser: square/triangle/noise voices with an envelope and a pitch sweep, mixed into a
/// float buffer and packed into a 16-bit <see cref="AudioStreamWav"/>. Every sound and the music loop in the game is
/// made here at startup, so there are no audio files and nothing third-party to license. Cosmetic only.
/// </summary>
public sealed class Synth
{
    public const int Rate = 22050;
    public enum Wave { Square, Pulse25, Triangle, Noise, Sine }

    private readonly List<float> _buf = [];
    private uint _noise = 0x1234567u;

    public float Seconds => _buf.Count / (float)Rate;

    /// <summary>One note: starts at <paramref name="at"/> seconds, sweeps from <paramref name="hz"/> to <paramref name="hzEnd"/>.</summary>
    public Synth Tone(Wave wave, float at, float length, float hz, float hzEnd = -1, float volume = 0.5f,
        float attack = 0.004f, float release = 0.06f, float vibrato = 0)
    {
        if (hzEnd < 0) hzEnd = hz;
        int start = (int)(at * Rate), n = (int)(length * Rate);
        Ensure(start + n);
        double phase = 0;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)Rate;
            float f = hz + (hzEnd - hz) * (i / (float)n);
            if (vibrato > 0) f *= 1 + 0.012f * vibrato * Mathf.Sin(t * 34f);
            phase += f / Rate;
            float p = (float)(phase - Math.Floor(phase));
            float s = wave switch
            {
                Wave.Square => p < 0.5f ? 1 : -1,
                Wave.Pulse25 => p < 0.25f ? 1 : -1,
                Wave.Triangle => 4 * Mathf.Abs(p - 0.5f) - 1,
                Wave.Sine => Mathf.Sin(p * Mathf.Tau),
                _ => Noise(f, i),
            };
            float env = Math.Min(1, t / Math.Max(attack, 1e-4f)) * Math.Min(1, (length - t) / Math.Max(release, 1e-4f));
            _buf[start + i] += s * volume * Math.Max(0, env);
        }
        return this;
    }

    // Sample-and-hold noise: "pitch" sets how often it changes, so high = hiss, low = a deep roar.
    private float _held;
    private float Noise(float hz, int i)
    {
        int hold = Math.Max(1, (int)(Rate / Math.Max(hz, 1)));
        if (i % hold == 0)
        {
            _noise ^= _noise << 13;
            _noise ^= _noise >> 17;
            _noise ^= _noise << 5;
            _held = (_noise & 0xffff) / 32768f - 1;
        }
        return _held;
    }

    /// <summary>Notes in a row (an arpeggio or a jingle): semitones above <paramref name="rootHz"/>.</summary>
    public Synth Arp(Wave wave, float at, float step, float rootHz, int[] semitones, float volume = 0.35f, float hold = 1f)
    {
        for (int i = 0; i < semitones.Length; i++)
            Tone(wave, at + i * step, step * hold + (i == semitones.Length - 1 ? step * 2 : 0), Note(rootHz, semitones[i]), volume: volume);
        return this;
    }

    public static float Note(float rootHz, int semitones) => rootHz * Mathf.Pow(2, semitones / 12f);

    /// <summary>MIDI note number to Hz (69 = A4 = 440 Hz).</summary>
    public static float Midi(int note) => 440f * Mathf.Pow(2, (note - 69) / 12f);

    private void Ensure(int n)
    {
        while (_buf.Count < n) _buf.Add(0);
    }

    /// <summary>Pads the buffer to exactly <paramref name="seconds"/> (music loops need an exact length).</summary>
    public Synth Length(float seconds)
    {
        int n = (int)(seconds * Rate);
        Ensure(n);
        if (_buf.Count > n) _buf.RemoveRange(n, _buf.Count - n);
        return this;
    }

    public AudioStreamWav Build(bool loop = false, float gain = 1f)
    {
        // Soft clip, so stacked voices never wrap around.
        var bytes = new byte[_buf.Count * 2];
        for (int i = 0; i < _buf.Count; i++)
        {
            float v = MathF.Tanh(_buf[i] * gain);
            short s = (short)Math.Clamp((int)(v * 32000), short.MinValue, short.MaxValue);
            bytes[2 * i] = (byte)(s & 0xff);
            bytes[2 * i + 1] = (byte)((s >> 8) & 0xff);
        }
        var wav = new AudioStreamWav { Format = AudioStreamWav.FormatEnum.Format16Bits, MixRate = Rate, Stereo = false, Data = bytes };
        if (loop)
        {
            wav.LoopMode = AudioStreamWav.LoopModeEnum.Forward;
            wav.LoopBegin = 0;
            wav.LoopEnd = _buf.Count;
        }
        return wav;
    }
}
