namespace SkySquad.Core.Random;

/// <summary>
/// Deterministic SplitMix64 generator. We don't use System.Random because its algorithm
/// is an implementation detail of .NET; this one gives identical sequences on every
/// platform and runtime, which seeded replays and balance runs rely on.
/// </summary>
public sealed class SeededRng
{
    private ulong _state;

    public SeededRng(ulong seed) => _state = seed;

    public ulong NextULong()
    {
        ulong z = _state += 0x9E3779B97F4A7C15UL;
        z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
        z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
        return z ^ (z >> 31);
    }

    /// <summary>Uniform double in [0, 1).</summary>
    public double NextDouble() => (NextULong() >> 11) * (1.0 / (1UL << 53));

    /// <summary>Uniform int in [0, maxExclusive).</summary>
    public int NextInt(int maxExclusive)
    {
        if (maxExclusive <= 0) throw new ArgumentOutOfRangeException(nameof(maxExclusive));
        return (int)(NextULong() % (ulong)maxExclusive);
    }

    /// <summary>Uniform int in [minInclusive, maxInclusive].</summary>
    public int NextInt(int minInclusive, int maxInclusive) => minInclusive + NextInt(maxInclusive - minInclusive + 1);

    public bool Chance(double probability) => NextDouble() < probability;

    /// <summary>Approximately normal noise (mean 0, sd 1) from the sum of 4 uniforms. Cheap and bounded.</summary>
    public double NextNoise()
    {
        double sum = NextDouble() + NextDouble() + NextDouble() + NextDouble();
        return (sum - 2.0) * 1.7320508; // sd of the sum is sqrt(4/12) = 0.577
    }

    public T Pick<T>(IReadOnlyList<T> items) => items[NextInt(items.Count)];

    /// <summary>An independent stream derived from this one, so one subsystem's draws don't shift another's.</summary>
    public SeededRng Fork(ulong salt) => new(NextULong() ^ (salt * 0x9E3779B97F4A7C15UL));

    /// <summary>Stable 64-bit hash for turning strings (e.g. stage ids) into seed salts.</summary>
    public static ulong Hash(string text)
    {
        ulong h = 14695981039346656037UL;
        foreach (char c in text) { h ^= c; h *= 1099511628211UL; }
        return h;
    }
}
