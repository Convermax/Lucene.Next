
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
        if (v is null)
            throw new NoSuchElementException();
        return v.Value;
    }

    public bool IsPresent()
    {
        return v.HasValue;
    }

    public long OrElse(long maxValue)
    {
        return v is long lv ? lv : maxValue;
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