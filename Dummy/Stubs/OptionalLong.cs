
namespace System;
public class OptionalLong
{
    private long? v;


    public OptionalLong(long? v)
    {
        this.v = v;
    }

    public long GetAsLong()
    {
        throw new NotImplementedException();
    }

    public bool IsPresent()
    {
        throw new NotImplementedException();
    }

    public long OrElse(long maxValue)
    {
        throw new NotImplementedException();
    }

    public long OrElseGet(Func<long> value)
    {
        return v.HasValue ? v.Value: value();
    }
    public long OrElseThrow()
    {
        throw new NotImplementedException();
    }
}