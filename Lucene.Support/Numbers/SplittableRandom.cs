namespace Lucene.Support;

public class SplittableRandom
{
    private ThreadLocal<Random> random;

    public SplittableRandom()
    {
        var tmpRandom = new Random(DateTime.Now.Microsecond);
        var seed = tmpRandom.Next();
        this.random = new ThreadLocal<Random>(() => new Random(seed));
    }

    public SplittableRandom(long seed)
    {
        this.random = new ThreadLocal<Random>(() => new Random((int)(seed & 0xffffffff)));
    }

    public double NextDouble()
    {
        return random.Value.NextDouble();
    }

    public int NextInt(int from, int v)
    {
        return random.Value.NextInt(from, v);
    }
}
