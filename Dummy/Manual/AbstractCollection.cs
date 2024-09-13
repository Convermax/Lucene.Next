using System.Drawing;

namespace System;
public abstract class AbstractCollection<T> : IDisposable
{
    public abstract IEnumerator<T> GetEnumerator();

    public abstract int Size();

    public abstract void Clear();

    public abstract bool Add(T e);

    public abstract bool Remove(object o);

    public abstract bool Contains(object o);

    public Stream<T> Stream()
    {
        throw new NotImplementedException();
    }

    public void Dispose()
    {
        throw new NotImplementedException();
    }
}