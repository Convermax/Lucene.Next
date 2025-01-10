using System.Collections;
using System.Collections.ObjectModel;
using System.Drawing;

namespace System;
public abstract class AbstractCollection<T>: ICollection<T>, IDisposable
{
    public int Count => Size();

    public bool IsReadOnly => false;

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

    public T[] ToArray()
    {
        throw new NotImplementedException();
    }
    public bool IsEmpty()
    {
        throw new NotImplementedException();
    }
    public void AddAll(ICollection<T> coll)
    {
        throw new NotImplementedException();
    }

    public void ForEach(Action<T> finish)
    {
        throw new NotImplementedException();
    }

    void ICollection<T>.Add(T item)
    {
        throw new NotImplementedException();
    }

    public bool Contains(T item)
    {
        throw new NotImplementedException();
    }

    public void CopyTo(T[] array, int arrayIndex)
    {
        throw new NotImplementedException();
    }

    public bool Remove(T item)
    {
        throw new NotImplementedException();
    }

    IEnumerator IEnumerable.GetEnumerator()
    {
        throw new NotImplementedException();
    }
}