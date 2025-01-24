
using System.Diagnostics.CodeAnalysis;

namespace System;
public class Optional<T>
    where T: notnull
{
    private readonly T? _value;

    internal Optional(T? value)
    {
        _value = value;
    }
    public static Optional<T> Empty() => new Optional<T>(default(T?));

    public static Optional<T> Of([AllowNull] T value)
    {
        return value is null ? Empty() : new Optional<T>(value);
    }

    public static Optional<T> OfNullable(T value)
    {
        return value is null ? Empty() : new Optional<T>(value);
    }

    public bool IsPresent()
    {
        throw new NotImplementedException();
    }
    public bool IsEmpty()
    {
        throw new NotImplementedException();
    }
    public T Get()
    {
        throw new NotImplementedException();
    }
    public bool HasValue()
    {
        return _value is not null;
    }

    public T OrElse(T other)
    {
        return HasValue() ? _value : other;
    }

    public T OrElseGet(Func<T> method)
    {
        return HasValue() ? _value : method.Invoke();
    }
    public T OrElseThrow()
    {
        throw new NotImplementedException();
    }
    
    public Optional<T> Filter(Func<T, bool> value)
    {
        throw new NotImplementedException();
    }

    public Optional<V> Map<V>(Func<T, V> parse)
    {
        return HasValue() ? Optional<V>.Of(parse(_value)) : Optional<V>.Empty();
    }

    public void IfPresent(T module)
    {
        throw new NotImplementedException();
    }
}