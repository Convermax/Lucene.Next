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

    public override bool Equals(object? obj)
    {
        return obj is not null
            && GetType() == obj.GetType()
            && EqualityComparer<T?>.Default.Equals(v, ((OptionalOfStruct<T>)obj).v);
    }

    public override int GetHashCode()
    {
        return v.HasValue ? v.Value.GetHashCode() : 0;
    }

    public override string ToString()
    {
        return v.HasValue ? $"{GetType().Name}[{v.Value}]" : $"{GetType().Name}.empty";
    }
}
