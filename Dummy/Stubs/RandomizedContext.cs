
namespace System;
public class RandomizedContext
{
    static RandomizedContext? current = null;
    private int seed;
    private Random random;

    public RandomizedContext(int seed)
    {
        this.seed = seed;
        this.random = new Random(seed);
    }

    public static RandomizedContext Current()
    {
        if(current is null)
        {
            current = new RandomizedContext(new Random(unchecked((int)(DateTime.UtcNow.Ticks & 0xffffffff))).Next(int.MinValue, int.MaxValue));
        }
        return current;
    }

    public T CloseAtEnd<T>(T resource, LifecycleScope sUITE) where T : IDisposable
    {
        throw new NotImplementedException();
    }

    public Random GetRandom()
    {
        return random;
    }

    public string GetRunnerSeedAsString()
    {
        return Convert.ToString(seed);
    }

    public Type GetTargetClass()
    {
        throw new NotImplementedException();
    }
}