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
        return random.Next(0, 2) == 0;
    }
    public static int NextInt(this Random random, int num)
    {
        return random.Next(num);
    }
    public static IntStream Ints(this Random random, long streamSize, int randomNumberOrigin, int randomNumberBound)
    {
        throw new NotImplementedException();
    }
    public static IntStream Ints(this Random random, long streamSize, int randomNumberBound)
    {
        throw new NotImplementedException();
    }
    public static int NextInt(this Random random)
    {
        return random.Next();
    }
    public static int NextInt(this Random random, int min, int max)
    {
        return random.Next(min, max);
    }
    public static long NextLong(this Random random, long num)
    {
        return random.NextInt64(num);
    }
    public static long NextLong(this Random random, long min, long max)
    {
        return random.NextInt64(min, max);
    }
    public static long NextLong(this Random random)
    {
        return random.NextInt64(long.MinValue, long.MaxValue);
    }
    public static float NextFloat(this Random random)
    {
        return random.NextSingle();
    }
    public static float NextFloat(this Random random, float arg)
    {
        return random.NextSingle() * arg;
    }
    public static float NextFloat(this Random random, float min, float max)
    {
        double range = (double)max - (double)min;
        double sample = random.NextDouble();
        double scaled = (sample * range) + min;
        float f = (float)scaled;
        return f;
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
