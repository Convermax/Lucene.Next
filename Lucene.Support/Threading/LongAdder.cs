namespace Lucene.Support;

public class LongAdder
{
    private long value;
    public void Increment()
    {
        Interlocked.Increment(ref value);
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

    public override string ToString() => Sum().ToString(System.Globalization.CultureInfo.InvariantCulture);
}
