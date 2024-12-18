using System.Collections;

namespace System;
public class IntStream:IEnumerable<int>
{
    private IEnumerable<int> enumerable;

    public IntStream(IEnumerable<int> enumerable)
    {
        this.enumerable = enumerable;
    }

    public static IntStream Range(int v, int sampleSize)
    {
        throw new NotImplementedException();
    }

    public OptionalInt? FindAny()
    {
        throw new NotImplementedException();
    }
    public Stream<T> MapToObj<T>(Func<int, T> value)
    {
        throw new NotImplementedException();
    }

    public int Sum()
    {
        throw new NotImplementedException();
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
}