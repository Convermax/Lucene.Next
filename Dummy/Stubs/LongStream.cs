
namespace System;
public class LongStream
{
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
        throw new NotImplementedException();
    }
    public LongStream Filter(Func<long, bool> value)
    {
        throw new NotImplementedException();
    }
    public long Sum()
    {
        throw new NotImplementedException();
    }
    public OptionalLong Min()
    {
        throw new NotImplementedException();
    }
    public OptionalLong Max()
    {
        throw new NotImplementedException();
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