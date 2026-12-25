namespace Lucene.Tests.Util;

internal sealed class MaxCallCountRandom : Random
{
    private readonly Random @delegate;
    // it doesn't have to be volatile (or thread-safe). just an approximation.
    private long useCount;
    private readonly long maxCalls;
    public MaxCallCountRandom(Random @delegate, long maxCalls)
    {
        this.@delegate = @delegate;
        this.maxCalls = maxCalls;
    }

    private void IncrementUseCount()
    {
        if (useCount++ > maxCalls)
        {
            throw new Exception("Random.* use count exceeded the limit.");
        }
    }

    public override bool NextBoolean()
    {
        IncrementUseCount();
        return @delegate.NextBoolean();
    }

    public override void NextBytes(byte[] bytes)
    {
        IncrementUseCount();
        @delegate.NextBytes(bytes);
    }

    public override double NextDouble()
    {
        IncrementUseCount();
        return @delegate.NextDouble();
    }

    public override float NextFloat()
    {
        IncrementUseCount();
        return @delegate.NextFloat();
    }

    public override double NextGaussian()
    {
        IncrementUseCount();
        return @delegate.NextGaussian();
    }

    public override int NextInt()
    {
        IncrementUseCount();
        return @delegate.NextInt();
    }

    public override int NextInt(int n)
    {
        IncrementUseCount();
        return @delegate.NextInt(n);
    }

    public override long NextLong()
    {
        IncrementUseCount();
        return @delegate.NextLong();
    }
}
