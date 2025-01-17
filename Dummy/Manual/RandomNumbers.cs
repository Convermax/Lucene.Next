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
        return random.NextInt(v1, v2);
    }

    public static int RandomIntBetween(Random r, int start, int? end)
    {
        throw new NotImplementedException();
    }

    public static long RandomLongBetween(Random random, long minInclusive, long maxInclusive)
    {
        throw new NotImplementedException();
    }
}
