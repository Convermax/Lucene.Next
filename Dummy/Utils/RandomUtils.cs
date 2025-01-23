using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace System;

public static class RandomUtils
{
    public static bool NextBoolean(this Random random)
    {
        throw new NotImplementedException();
    }
    public static int NextInt(this Random random, int num)
    {
        return random.Next(num);
    }
    public static IntStream Ints(this Random random, long streamSize, int randomNumberOrigin, int randomNumberBound)
    {
        throw new NotImplementedException();
    }
    public static int NextInt(this Random random)
    {
        throw new NotImplementedException();
    }
    public static int NextInt(this Random random, int min, int max)
    {
        return random.NextInt(min, max);
    }
    public static long NextLong(this Random random, long num)
    {
        throw new NotImplementedException();
    }
    public static long NextLong(this Random random, long min, long max)
    {
        throw new NotImplementedException();
    }
    public static long NextLong(this Random random)
    {
        return random.NextInt64(long.MinValue, long.MaxValue);
    }
    public static float NextFloat(this Random random)
    {
        throw new NotImplementedException();
    }
    public static float NextFloat(this Random random, float arg)
    {
        throw new NotImplementedException();
    }
    public static float NextFloat(this Random random, float min, float max)
    {
        throw new NotImplementedException();
    }
    public static double NextGaussian(this Random random)
    {
        throw new NotImplementedException();
    }
}
