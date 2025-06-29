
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

    public static Optional<TArg> OfNullable<TArg>(TArg value)
        where TArg : class
    {
        return value is null ? Optional<TArg>.Empty() : new Optional<TArg>(value);
    }
    public static Optional<TArg> OfNullable<TArg>(TArg? value, TArg dummy = default)
        where TArg : struct
    {
        return value is null ? Optional<TArg>.Empty() : new Optional<TArg>(value.Value);
    }

    public bool IsPresent()
    {
        return HasValue();
    }
    public bool IsEmpty()
    {
        return !HasValue();
    }
    public T Get()
    {
        return _value;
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
        return HasValue() ? _value : throw new InvalidOperationException();
    }
    public T OrElseThrow(Func<Exception> cb)
    {
        return HasValue() ? _value : throw cb();
    }

    public Optional<T> Filter(Func<T, bool> filter)
    {
        return HasValue() && filter(_value) ? new Optional<T>(_value) : Optional<T>.Empty();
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