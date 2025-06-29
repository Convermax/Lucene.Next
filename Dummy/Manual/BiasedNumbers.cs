using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace J2N;

public class BiasedNumbers
{
    public static float RandomFloatBetween(Random random, float v, float maxValue)
    {
        return random.NextFloat(v, ((long)maxValue) + 1);
    }
}
