namespace Lucene.Support;

public static class RandomUtils
{
    public static bool NextBoolean(this Random random)
    {
        return random.Next(0, 2) == 0;
    }

    public static int NextInt(this Random random, int num)
    {
        if (num <= 0)
            throw new ArgumentException("bound must be positive");
        return random.Next(num);
    }

    public static IntStream Ints(this Random random, long streamSize, int randomNumberOrigin, int randomNumberBound)
    {
        if (streamSize < 0)
            throw new ArgumentException($"streamSize must be non-negative: {streamSize}", nameof(streamSize));
        if (randomNumberOrigin >= randomNumberBound)
            throw new ArgumentException("bound must be greater than origin");
        return new IntStream(GenerateInts(random, streamSize, randomNumberOrigin, randomNumberBound));
    }

    public static IntStream Ints(this Random random, int randomNumberOrigin, int randomNumberBound)
    {
        if (randomNumberOrigin >= randomNumberBound)
            throw new ArgumentException("bound must be greater than origin");
        return new IntStream(GenerateInts(random, long.MaxValue, randomNumberOrigin, randomNumberBound));
    }

    private static IEnumerable<int> GenerateInts(Random random, long count, int origin, int bound)
    {
        long range = (long)bound - origin;
        for (long i = 0; i < count; i++)
        {
            if (range <= int.MaxValue)
                yield return origin + random.Next((int)range);
            else
                yield return unchecked((int)(origin + random.NextInt64(range)));
        }
    }

    public static int NextInt(this Random random)
    {
        // One sample so seeded Random advances in lockstep with Next(min, max) (MockRandomPostingsFormat).
        uint x = (uint)random.Next();
        x ^= x >> 16;
        x *= 0x7feb352du;
        x ^= x >> 15;
        x *= 0x846ca68bu;
        x ^= x >> 16;
        return unchecked((int)x);
    }

    public static int NextInt(this Random random, int min, int max)
    {
        if (min >= max)
            throw new ArgumentException("bound must be greater than origin");
        return random.Next(min, max);
    }

    public static long NextLong(this Random random, long num)
    {
        if (num <= 0)
            throw new ArgumentException("bound must be positive");
        return random.NextInt64(num);
    }

    public static long NextLong(this Random random, long min, long max)
    {
        if (min >= max)
            throw new ArgumentException("bound must be greater than origin");
        return random.NextInt64(min, max);
    }

    public static long NextLong(this Random random)
    {
        Span<byte> buf = stackalloc byte[8];
        random.NextBytes(buf);
        return BitConverter.ToInt64(buf);
    }

    public static float NextFloat(this Random random)
    {
        return random.NextSingle();
    }

    public static float NextFloat(this Random random, float arg)
    {
        if (!(arg > 0.0f && float.IsFinite(arg)))
            throw new ArgumentException("bound must be positive");
        float r = random.NextSingle() * arg;
        return r >= arg ? MathUtils.NextDown(arg) : r;
    }

    public static float NextFloat(this Random random, float min, float max)
    {
        if (!(min < max && float.IsFinite(min) && float.IsFinite(max)))
            throw new ArgumentException("bound must be greater than origin");
        double range = (double)max - (double)min;
        float f = (float)(random.NextDouble() * range + min);
        return f >= max ? MathUtils.NextDown(max) : f;
    }

    public static double NextGaussian(this Random rand)
    {
        double u1 = 1.0 - rand.NextDouble(); //uniform(0,1] random doubles
        double u2 = 1.0 - rand.NextDouble();
        double randStdNormal = Math.Sqrt(-2.0 * Math.Log(u1)) *
                     Math.Sin(2.0 * Math.PI * u2); //random normal(0,1)
        return randStdNormal;
    }
}
