using System.Diagnostics.CodeAnalysis;

namespace Lucene.Support;

public class Optional<T>
    where T : notnull
{
    private readonly T? _value;
    // A value type's default is not null, so presence is tracked explicitly: an empty Optional<int>
    // must make OrElse return its fallback, not 0.
    private readonly bool _hasValue;

    internal Optional(T? value) : this(value, value is not null)
    {
    }

    private Optional(T? value, bool hasValue)
    {
        _value = value;
        _hasValue = hasValue;
    }

    public static Optional<T> Empty() => new Optional<T>(default(T?), false);

    public static Optional<T> Of([AllowNull] T value)
    {
        if (value is null)
            throw new ArgumentNullException(nameof(value));
        return new Optional<T>(value);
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
        return HasValue() ? _value : throw new NoSuchElementException();
    }

    public bool HasValue()
    {
        return _hasValue;
    }

    public T OrElse(T other)
    {
        return HasValue() ? _value : other;
    }

    public T OrElseThrow()
    {
        return HasValue() ? _value : throw new NoSuchElementException();
    }

    public T OrElseThrow(Func<Exception> cb)
    {
        return HasValue() ? _value : throw cb();
    }

    public Optional<T> Filter(Func<T, bool> filter)
    {
        ArgumentNullException.ThrowIfNull(filter);
        return HasValue() && filter(_value!) ? this : Empty();
    }

    public Optional<V> Map<V>(Func<T, V> parse)
    {
        ArgumentNullException.ThrowIfNull(parse);
        if (!HasValue())
            return Optional<V>.Empty();
        var mapped = parse(_value!);
        return mapped is null ? Optional<V>.Empty() : new Optional<V>(mapped);
    }

    public override bool Equals(object? obj)
    {
        if (ReferenceEquals(this, obj))
            return true;
        if (obj is not Optional<T> other)
            return false;
        return _hasValue == other._hasValue && (!_hasValue || Objects.Equals(_value, other._value));
    }

    public override int GetHashCode()
    {
        return _hasValue ? _value?.GetHashCode() ?? 0 : 0;
    }

    public override string ToString()
    {
        return _hasValue ? $"Optional[{JavaText.Format(_value)}]" : "Optional.empty";
    }
}
