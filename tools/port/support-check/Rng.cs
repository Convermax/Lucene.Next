namespace SupportCheck;

internal sealed class Rng
{
    private ulong state;

    public Rng(long seed)
    {
        state = unchecked((ulong)seed);
    }

    public long NextLong()
    {
        ulong z = (state += 0x9E3779B97F4A7C15UL);
        z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
        z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
        return unchecked((long)(z ^ (z >> 31)));
    }

    public int NextInt() => unchecked((int)NextLong());

    public int NextInt(int bound)
    {
        if (bound <= 0)
            throw new ArgumentException("bound must be positive");
        int bits, val;
        do
        {
            bits = NextInt() >>> 1;
            val = bits % bound;
        }
        while (unchecked(bits - val + (bound - 1)) < 0);
        return val;
    }

    public bool NextBoolean() => (NextLong() & 1L) != 0;

    public double NextDouble() => (unchecked((ulong)NextLong()) >> 11) * (1.0 / (1L << 53));

    public float NextFloat() => (unchecked((uint)NextInt()) >> 8) * (1.0f / (1 << 24));
}
