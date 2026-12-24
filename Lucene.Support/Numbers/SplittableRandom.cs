namespace Lucene.Support;

public class SplittableRandom
{
    private const long GoldenGamma = unchecked((long)0x9e3779b97f4a7c15UL);
    private static long defaultGen = DateTime.UtcNow.Ticks ^ Environment.TickCount64;

    private long seed;
    private readonly long gamma;

    public SplittableRandom()
    {
        long s = Interlocked.Add(ref defaultGen, unchecked(2 * GoldenGamma));
        this.seed = Mix64(s);
        this.gamma = GoldenGamma;
    }

    public SplittableRandom(long seed)
    {
        this.seed = seed;
        this.gamma = GoldenGamma;
    }

    private long NextSeed() => seed += gamma;

    private static long Mix64(long z)
    {
        z = (z ^ (z >>> 30)) * unchecked((long)0xbf58476d1ce4e5b9UL);
        z = (z ^ (z >>> 27)) * unchecked((long)0x94d049bb133111ebUL);
        return z ^ (z >>> 31);
    }

    private static int Mix32(long z)
    {
        z = (z ^ (z >>> 33)) * unchecked((long)0x62a9d9ed799705f5UL);
        return (int)(((z ^ (z >>> 28)) * unchecked((long)0xcb24d0a5c88c35b3UL)) >>> 32);
    }

    public double NextDouble()
    {
        return (Mix64(NextSeed()) >>> 11) * (1.0 / (1L << 53));
    }

    public int NextInt(int origin, int bound)
    {
        if (origin >= bound)
            throw new ArgumentException("bound must be greater than origin");
        int r = Mix32(NextSeed());
        int n = unchecked(bound - origin);
        int m = n - 1;
        if ((n & m) == 0)
            return unchecked((r & m) + origin);
        if (n > 0)
        {
            for (int u = r >>> 1; unchecked(u + m - (r = u % n)) < 0; u = Mix32(NextSeed()) >>> 1)
            {
            }
            return r + origin;
        }
        while (r < origin || r >= bound)
            r = Mix32(NextSeed());
        return r;
    }
}
