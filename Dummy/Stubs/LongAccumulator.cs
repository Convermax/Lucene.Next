
namespace System;
public class LongAccumulator
{
    private Func<long, long, long> maxEncode;
    private long minValue;

    public LongAccumulator(Func<long, long, long> maxEncode, long minValue)
    {
        this.maxEncode = maxEncode;
        this.minValue = minValue;
    }

    public void Accumulate(long encode)
    {
        throw new NotImplementedException();
    }

    public long Get()
    {
        throw new NotImplementedException();
    }
}