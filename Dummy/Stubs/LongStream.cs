

namespace System;
public class LongStream
{
    private IEnumerable<long> enumerable;

    public LongStream(IEnumerable<long> enumerable)
    {
        this.enumerable = enumerable;
    }

    public static LongStream Concat(params LongStream[] longStream)
    {
        throw new NotImplementedException();
    }

    public static LongStream Of(params long[] longs)
    {
        throw new NotImplementedException();
    }

    public Stream<T> MapToObj<T>(Func<long, T> toString)
    {
        return new Stream<T>(enumerable.Select(toString));
    }
    public LongStream Filter(Func<long, bool> value)
    {
        throw new NotImplementedException();
    }
    public long Sum()
    {
        return enumerable.Sum();
    }
    public OptionalLong Min()
    {
        var list = enumerable.ToList();
        return list.Count == 0
            ? new OptionalLong(null)
            : new OptionalLong(list.Min());
    }
    public OptionalLong Max()
    {
        var list = enumerable.ToList();
        return list.Count == 0
            ? new OptionalLong(null)
            : new OptionalLong(list.Max());
    }

    public void ForEach(Func<long, long> insertWithOverflow)
    {
        throw new NotImplementedException();
    }

    public Stream<long> Boxed()
    {
        throw new NotImplementedException();
    }

    public LongStream Sorted()
    {
        throw new NotImplementedException();
    }

    public long[] ToArray()
    {
        throw new NotImplementedException();
    }
}