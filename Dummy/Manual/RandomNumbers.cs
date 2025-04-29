using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace System;

public class RandomNumbers
{
    public static int RandomIntBetween(Random random, int v1, int v2)
    {
        //TODO: make it work correctly
        return random.Next(v1, (int)Math.Min(v2 + 1L, int.MaxValue));
    }

    public static long RandomLongBetween(Random random, long minInclusive, long maxInclusive)
    {
        return random.NextLong(minInclusive, maxInclusive + 1);
    }
}
