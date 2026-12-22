namespace Dino2.Core.Optimization;

/// <summary>
/// PRNG autocontenido y version-estable: xoshiro256** (Vigna, 2018) sembrado con splitmix64.
/// A diferencia de <see cref="System.Random"/>, cuya secuencia cambió entre versiones de .NET
/// (ver docs/autonomy/reports/OPT-01-research.md), este algoritmo es idéntico en cualquier runtime.
/// El estado (ulong[4]) y la semilla se persisten en el checkpoint para reproducibilidad exacta.
/// </summary>
public sealed class DesignPrng
{
    public ulong[] State { get; private set; }

    public DesignPrng(long seed) => State = SeedState(seed);

    public DesignPrng(ulong[] state)
    {
        if (state is null || state.Length != 4)
            throw new ArgumentException("El estado del PRNG debe tener exactamente 4 words.");
        State = (ulong[])state.Clone();
    }

    /// <summary>Deriva el estado inicial de xoshiro256** con splitmix64 (Stapleton).</summary>
    public static ulong[] SeedState(long seed)
    {
        ulong z = (ulong)seed;
        ulong[] state = new ulong[4];
        for (int i = 0; i < 4; i++)
        {
            z += 0x9E3779B97F4A7C15UL;
            ulong x = z;
            x = (x ^ (x >> 30)) * 0xBF58476D1CE4E5B9UL;
            x = (x ^ (x >> 27)) * 0x94D049BB133111EBUL;
            state[i] = x ^ (x >> 31);
        }
        return state;
    }

    public ulong NextUInt64()
    {
        ulong[] s = State;
        ulong result = RotateLeft(s[1] * 5UL, 7) * 9UL;
        ulong t = s[1] << 17;
        s[2] ^= s[0];
        s[3] ^= s[1];
        s[1] ^= s[2];
        s[0] ^= s[3];
        s[2] ^= t;
        s[3] = RotateLeft(s[3], 45);
        return result;
    }

    /// <summary>Uniforme en [0,1) con 53 bits de precisión (idéntico al criterio de System.Random.NextDouble).</summary>
    public double NextDouble() => (NextUInt64() >> 11) * (1.0 / (1UL << 53));

    private static ulong RotateLeft(ulong value, int offset) => (value << offset) | (value >> (64 - offset));
}