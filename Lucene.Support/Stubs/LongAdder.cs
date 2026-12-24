namespace Lucene.Support;

public class LongAdder
{
    private long value;
    public void Increment()
    {
        Interlocked.Increment(ref value);
    }

    public long LongValue()
    {
        return Sum();
    }

    public int IntValue()
    {
        return (int)Sum();
    }

    public void Add(long val)
    {
        Interlocked.Add(ref value, val);
    }

    public long Sum()
    {
        return Interlocked.Read(ref value);
    }
}
