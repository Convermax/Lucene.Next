namespace Lucene.Support;

public class OptionalLong : OptionalOfStruct<long>
{
    public OptionalLong(long? v) : base(v)
    {
    }

    public static OptionalLong Empty()
    {
        return new OptionalLong(null);
    }

    public static OptionalLong Of(long v)
    {
        return new OptionalLong(v);
    }
}

public abstract class OptionalOfStruct<T>
    where T : struct
{
    private T? v;

    public OptionalOfStruct(T? v)
    {
        this.v = v;
    }

    public T GetAsLong()
    {
        if (v is null)
            throw new NoSuchElementException();
        return v.Value;
    }

    public bool IsEmpty()
    {
        return !v.HasValue;
    }

    public bool IsPresent()
    {
        return v.HasValue;
    }

    public T OrElse(T maxValue)
    {
        return v is T lv ? lv : maxValue;
    }

    public T OrElseGet(Func<T> value)
    {
        return v.HasValue ? v.Value : value();
    }

    public T OrElseThrow()
    {
        return v.HasValue ? v.Value : throw new NoSuchElementException();
    }
}
