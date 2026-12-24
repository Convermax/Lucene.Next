namespace Lucene.Support;

public class BiasedNumbers
{
    public static float RandomFloatBetween(Random random, float v, float maxValue)
    {
        return random.NextFloat(v, ((long)maxValue) + 1);
    }
}
