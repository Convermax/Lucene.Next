namespace Lucene.Support;

public class LongAccumulator
{
    private Func<long, long, long> maxEncode;
    private AtomicInt64 minValue;

    public LongAccumulator(Func<long, long, long> maxEncode, long minValue)
    {
        this.maxEncode = maxEncode;
        this.minValue = new AtomicInt64(minValue);
    }

    public void Accumulate(long encode)
    {
        minValue.UpdateAndGet(v => maxEncode(v, encode));
    }

    public long Get()
    {
        return minValue.Get();
    }

    public override string ToString() => Get().ToString(System.Globalization.CultureInfo.InvariantCulture);
}
