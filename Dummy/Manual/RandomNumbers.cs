using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace J2N;

public class RandomNumbers
{
    public static int RandomIntBetween(Random random, int v1, int v2)
    {
        //TODO: make it work correctly
        return random.Next(v1, (int)Math.Min(v2 + 1L, int.MaxValue));
    }

    public static long RandomLongBetween(Random random, long minInclusive, long maxInclusive)
    {
        if (minInclusive > maxInclusive)
            throw new ArgumentException($"minInclusive > maxInclusive: {minInclusive} > {maxInclusive}");
        if (minInclusive == maxInclusive)
            return minInclusive;
        ulong range = unchecked((ulong)maxInclusive - (ulong)minInclusive);
        ulong next = NextUInt64(random);
        if (range == ulong.MaxValue)
            return unchecked((long)next);
        ulong bound = range + 1;
        ulong limit = ulong.MaxValue - (ulong.MaxValue % bound);
        while (next >= limit)
            next = NextUInt64(random);
        return unchecked(minInclusive + (long)(next % bound));
    }

    private static ulong NextUInt64(Random random)
    {
        return ((ulong)(uint)random.NextInt64(0, 1L << 32) << 32) | (ulong)(uint)random.NextInt64(0, 1L << 32);
    }
}
