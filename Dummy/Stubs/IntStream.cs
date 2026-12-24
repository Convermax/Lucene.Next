using J2N;
using System.Collections;

namespace System;

public class IntStream : IEnumerable<int>
{
    private IEnumerable<int> enumerable;

    public IntStream(IEnumerable<int> enumerable)
    {
        this.enumerable = enumerable;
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
        return new IntStream(enumerable.Take(v));
    }

    public Optional<int>? FindAny()
    {
        return new Optional<int>(enumerable.FirstOrDefault());
    }

    public Stream<T> MapToObj<T>(Func<int, T> value)
    {
        return new Stream<T>(enumerable.Select(value));
    }

    public int Sum()
    {
        return enumerable.Sum();
    }

    public int[] ToArray()
    {
        return enumerable.ToArray();
    }

    public IEnumerator<int> GetEnumerator()
    {
        return enumerable.GetEnumerator();
    }

    IEnumerator IEnumerable.GetEnumerator()
    {
        return GetEnumerator();
    }

    public static IntStream Concat(params IntStream[] streams)
    {
        return new IntStream(streams.SelectMany(s => s.enumerable));
    }

    public IntStream Sorted()
    {
        return new IntStream(enumerable.Order());
    }

    public static IntStream Of(params int[] counts)
    {
        return new IntStream(counts);
    }

    public void ForEach(Action<int> value)
    {
        foreach (var item in enumerable)
        {
            value(item);
        }
    }

    public Stream<int> Boxed()
    {
        return new Stream<int>(enumerable);
    }

    public OptionalInt Min()
    {
        var list = enumerable.ToList();
        return list.Count == 0
            ? new OptionalInt(null)
            : new OptionalInt(list.Min());
    }

    public Optional<int> Max()
    {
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
        return new Stream<T>(enumerable.Select(value));
    }

    public bool NoneMatch(Func<int, bool> value)
    {
        return !enumerable.Any(value);
    }
}
