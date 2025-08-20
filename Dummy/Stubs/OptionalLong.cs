
namespace J2N;
public class OptionalLong: OptionalOfStruct<long>
{

    public OptionalLong(long? v): base(v)
    {
    }

    public static OptionalLong Empty()
    {
        throw new NotImplementedException();
    }

    public static OptionalLong Of(long v)
    {
        throw new NotImplementedException();
    }
}
public abstract class OptionalOfStruct<T>
    where T: struct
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
        return v.HasValue ? v.Value : throw new InvalidOperationException();
    }
}