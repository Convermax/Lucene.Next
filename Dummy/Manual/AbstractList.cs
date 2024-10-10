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
        throw new NotImplementedException();
    }

    IEnumerator IEnumerable.GetEnumerator()
    {
        throw new NotImplementedException();
    }
}