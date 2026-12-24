using System.Collections;

namespace Lucene.Support;

public class IntStream : IEnumerable<int>
{
    private readonly IEnumerable<int> enumerable;
    private bool consumed;

    public IntStream(IEnumerable<int> enumerable)
    {
        this.enumerable = enumerable;
    }

    private void Consume()
    {
        if (consumed)
            throw new InvalidOperationException("stream has already been operated upon or closed");
        consumed = true;
    }

    public static IntStream Range(int startInclusive, int endExclusive)
    {
        return new IntStream(RangeSequence(startInclusive, endExclusive));
    }

    private static IEnumerable<int> RangeSequence(int startInclusive, int endExclusive)
    {
        for (long i = startInclusive; i < endExclusive; i++)
            yield return (int)i;
    }

    public IntStream Limit(int v)
    {
        Consume();
        if (v < 0)
            throw new ArgumentException($"maxSize < 0: {v}", nameof(v));
        return new IntStream(enumerable.Take(v));
    }

    public Optional<int>? FindAny()
    {
        Consume();
        using var e = enumerable.GetEnumerator();
        return e.MoveNext() ? Optional<int>.Of(e.Current) : Optional<int>.Empty();
    }

    public Stream<T> MapToObj<T>(Func<int, T> value)
    {
        Consume();
        ArgumentNullException.ThrowIfNull(value);
        return new Stream<T>(enumerable.Select(value));
    }

    public int Sum()
    {
        Consume();
        int sum = 0;
        foreach (int v in enumerable)
        {
            unchecked { sum += v; }
        }
        return sum;
    }

    public int[] ToArray()
    {
        Consume();
        return enumerable.ToArray();
    }

    public IEnumerator<int> GetEnumerator()
    {
        Consume();
        return enumerable.GetEnumerator();
    }

    IEnumerator IEnumerable.GetEnumerator()
    {
        return GetEnumerator();
    }

    public static IntStream Concat(params IntStream[] streams)
    {
        ArgumentNullException.ThrowIfNull(streams);
        foreach (var s in streams)
        {
            ArgumentNullException.ThrowIfNull(s);
            s.Consume();
        }
        return new IntStream(streams.SelectMany(s => s.enumerable));
    }

    public IntStream Sorted()
    {
        Consume();
        return new IntStream(enumerable.Order());
    }

    public static IntStream Of(params int[] counts)
    {
        ArgumentNullException.ThrowIfNull(counts);
        return new IntStream(counts);
    }

    public void ForEach(Action<int> value)
    {
        Consume();
        ArgumentNullException.ThrowIfNull(value);
        foreach (var item in enumerable)
        {
            value(item);
        }
    }

    public Stream<int> Boxed()
    {
        Consume();
        return new Stream<int>(enumerable);
    }

    public OptionalInt Min()
    {
        Consume();
        using var e = enumerable.GetEnumerator();
        if (!e.MoveNext())
            return new OptionalInt(null);
        int min = e.Current;
        while (e.MoveNext())
        {
            if (e.Current < min)
                min = e.Current;
        }
        return new OptionalInt(min);
    }

    public Optional<int> Max()
    {
        Consume();
        using var e = enumerable.GetEnumerator();
        if (!e.MoveNext())
            return Optional<int>.Empty();
        int max = e.Current;
        while (e.MoveNext())
        {
            if (e.Current > max)
                max = e.Current;
        }
        return Optional<int>.Of(max);
    }

    public Stream<T> Map<T>(Func<int, T> value)
    {
        Consume();
        ArgumentNullException.ThrowIfNull(value);
        return new Stream<T>(enumerable.Select(value));
    }

    public bool NoneMatch(Func<int, bool> value)
    {
        Consume();
        ArgumentNullException.ThrowIfNull(value);
        return !enumerable.Any(value);
    }
}
