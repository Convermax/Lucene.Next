using System.Collections;

namespace System;
public abstract class AbstractList<T1> : IReadOnlyList<T1>
{
    public int Count => Size();

    public T1 this[int index] => Get(index);

    public abstract int Size();
    public abstract T1 Get(int index);

    public IEnumerator<T1> GetEnumerator()
    {
        var i = 0;
        while(i < Count)
        {
            yield return Get(i++);
        }
    }

    IEnumerator IEnumerable.GetEnumerator()
    {
        return GetEnumerator();
    }
}