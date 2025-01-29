
namespace System;
public class SplittableRandom
{
    private Random random;

    public SplittableRandom()
    {
    }

    public SplittableRandom(long seed)
    {
        this.random = new Random((int)(seed & 0xffffffff));
    }

    public double NextDouble()
    {
        return random.NextDouble();
    }

    public int NextInt(int from, int v)
    {
        throw new NotImplementedException();
    }
}