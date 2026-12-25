namespace Lucene.Support;

/// <summary>
/// The JDK's <c>Random</c>: a seed gives the same numbers as in Java, and threads may share one. In our code <c>Random</c> means this class (Directory.Build.props).
/// .NET's own does neither once it has a seed: after two threads have drawn at the same moment, it may say 0 for ever.
/// </summary>
public class JavaRandom : System.Random
{
    private const long Multiplier = 0x5DEECE66DL;
    private const long Addend = 0xBL;
    private const long Mask = (1L << 48) - 1;
    private readonly Lock gaussianLock = new();
    private long seed;
    private double nextNextGaussian;
    private bool haveNextNextGaussian;

    public JavaRandom() : this(Shared.NextInt64())
    {
    }

    public JavaRandom(long seed) : base(0)
    {
        this.seed = (seed ^ Multiplier) & Mask;
    }

    /// <summary>
    /// Java's <c>next(int bits)</c>, from which all the others get their numbers.
    /// </summary>
    protected virtual int NextBits(int bits)
    {
        long old, next;
        do
        {
            old = Volatile.Read(ref seed);
            next = (old * Multiplier + Addend) & Mask;
        }
        while (Interlocked.CompareExchange(ref seed, next, old) != old);
        return (int)(next >>> (48 - bits));
    }

    public virtual bool NextBoolean() => NextBits(1) != 0;

    public virtual int NextInt() => NextBits(32);

    public virtual int NextInt(int bound)
    {
        if (bound <= 0)
            throw new ArgumentException("bound must be positive");
        int r = NextBits(31);
        int m = bound - 1;
        if ((bound & m) == 0) // a power of 2
            return (int)((bound * (long)r) >> 31);
        // numbers above the last multiple of the bound would come too often
        for (int u = r; u - (r = u % bound) + m < 0; u = NextBits(31))
        {
        }

        return r;
    }

    public virtual int NextInt(int origin, int bound)
    {
        if (origin >= bound)
            throw new ArgumentException("bound must be greater than origin");
        int r = NextInt();
        int n = bound - origin;
        int m = n - 1;
        if ((n & m) == 0)
            return (r & m) + origin;
        if (n > 0)
        {
            for (int u = r >>> 1; u + m - (r = u % n) < 0; u = NextInt() >>> 1)
            {
            }

            return r + origin;
        }

        while (r < origin || r >= bound) // the range is larger than an int
            r = NextInt();
        return r;
    }

    public IntStream Ints(int randomNumberOrigin, int randomNumberBound) => Ints(long.MaxValue, randomNumberOrigin, randomNumberBound);

    public IntStream Ints(long streamSize, int randomNumberOrigin, int randomNumberBound)
    {
        if (streamSize < 0)
            throw new ArgumentException($"streamSize must be non-negative: {streamSize}", nameof(streamSize));
        if (randomNumberOrigin >= randomNumberBound)
            throw new ArgumentException("bound must be greater than origin");
        return new IntStream(Generate());

        IEnumerable<int> Generate()
        {
            for (long i = 0; i < streamSize; i++)
                yield return NextInt(randomNumberOrigin, randomNumberBound);
        }
    }

    public virtual long NextLong() => ((long)NextBits(32) << 32) + NextBits(32);

    public virtual long NextLong(long bound)
    {
        if (bound <= 0)
            throw new ArgumentException("bound must be positive");
        return NextLong(0, bound);
    }

    public virtual long NextLong(long origin, long bound)
    {
        if (origin >= bound)
            throw new ArgumentException("bound must be greater than origin");
        long r = NextLong();
        long n = bound - origin;
        long m = n - 1;
        if ((n & m) == 0)
            return (r & m) + origin;
        if (n > 0)
        {
            for (long u = r >>> 1; u + m - (r = u % n) < 0; u = NextLong() >>> 1)
            {
            }

            return r + origin;
        }

        while (r < origin || r >= bound)
            r = NextLong();
        return r;
    }

    public virtual float NextFloat() => NextBits(24) / (float)(1 << 24);

    public virtual float NextFloat(float bound)
    {
        if (!(bound > 0 && float.IsFinite(bound)))
            throw new ArgumentException("bound must be positive");
        float r = NextFloat() * bound;
        return r >= bound ? MathUtils.NextDown(bound) : r;
    }

    public virtual float NextFloat(float origin, float bound)
    {
        if (!(origin < bound && float.IsFinite(origin) && float.IsFinite(bound)))
            throw new ArgumentException("bound must be greater than origin");
        float r = NextFloat();
        float half = 0.5f * origin;
        r = float.IsFinite(bound - origin) ? r * (bound - origin) + origin : (r * (0.5f * bound - half) + half) * 2;
        return r >= bound ? MathUtils.NextDown(bound) : r;
    }

    public override double NextDouble() => (((long)NextBits(26) << 27) + NextBits(27)) / (double)(1L << 53);

    public virtual double NextGaussian()
    {
        lock (gaussianLock)
        {
            if (haveNextNextGaussian)
            {
                haveNextNextGaussian = false;
                return nextNextGaussian;
            }

            double v1, v2, s;
            do
            {
                v1 = 2 * NextDouble() - 1;
                v2 = 2 * NextDouble() - 1;
                s = v1 * v1 + v2 * v2;
            }
            while (s >= 1 || s == 0);
            double multiplier = Math.Sqrt(-2 * Math.Log(s) / s);
            nextNextGaussian = v2 * multiplier;
            haveNextNextGaussian = true;
            return v1 * multiplier;
        }
    }

    public override void NextBytes(byte[] buffer) => NextBytes(buffer.AsSpan());

    public override void NextBytes(Span<byte> buffer)
    {
        for (int i = 0; i < buffer.Length;)
        {
            for (int r = NextInt(), n = Math.Min(buffer.Length - i, 4); n > 0; n--, r >>= 8)
                buffer[i++] = (byte)r;
        }
    }

    // What .NET's class has besides, with .NET's bounds: "from here to here" may be nothing at all

    public override int Next() => NextInt(int.MaxValue);

    public override int Next(int maxValue) => maxValue == 0 ? 0 : NextInt(maxValue);

    public override int Next(int minValue, int maxValue) => minValue == maxValue ? minValue : NextInt(minValue, maxValue);

    public override long NextInt64() => NextLong(long.MaxValue);

    public override long NextInt64(long maxValue) => maxValue == 0 ? 0 : NextLong(maxValue);

    public override long NextInt64(long minValue, long maxValue) => minValue == maxValue ? minValue : NextLong(minValue, maxValue);

    public override float NextSingle() => NextFloat();

    protected override double Sample() => NextDouble();
}
