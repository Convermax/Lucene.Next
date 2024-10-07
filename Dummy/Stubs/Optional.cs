
namespace System;
public class Optional<T1>
{
    public static Optional<T1> Empty()
    {
        throw new NotImplementedException();
    }

    public static Optional<T1> Of<T>(T cosineScorer)
        where T: T1
    {
        throw new NotImplementedException();
    }

    public static Optional<T> OfNullable<T>(T value)
    {
        throw new NotImplementedException();
    }

    public bool IsPresent()
    {
        throw new NotImplementedException();
    }
    public bool IsEmpty()
    {
        throw new NotImplementedException();
    }
    public T1 Get()
    {
        throw new NotImplementedException();
    }

    public T1 OrElse(T1 value)
    {
        throw new NotImplementedException();
    }

    public T1 OrElseGet(Func<T1> value)
    {
        throw new NotImplementedException();
    }

    public Optional<T1> Filter(Func<T1, bool> value)
    {
        throw new NotImplementedException();
    }

    public Optional<V> Map<V>(Func<T1, V> parse)
    {
        throw new NotImplementedException();
    }

    public void IfPresent(T1 module)
    {
        throw new NotImplementedException();
    }
}