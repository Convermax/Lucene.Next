using System.Collections;
using System.Collections.ObjectModel;
using System.Drawing;

namespace J2N;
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
        return new Stream<T>(this);
    }

    public void Dispose()
    {
    }

    public T[] ToArray()
    {
        var array = new T[Size()];
        CopyTo(array, 0);
        return array;
    }
    public bool IsEmpty()
    {
        return Size() == 0;
    }
    public bool AddAll(ICollection<T> coll)
    {
        var modified = false;
        foreach (var item in coll)
        {
            if (Add(item))
                modified = true;
        }
        return modified;
    }

    public void ForEach(Action<T> finish)
    {
        foreach (var item in this)
        {
            finish(item);
        }
    }

    void ICollection<T>.Add(T item)
    {
        Add(item);
    }

    public bool Contains(T item)
    {
        return Contains((object)item);
    }

    public void CopyTo(T[] array, int arrayIndex)
    {
        foreach (var item in this)
        {
            array[arrayIndex++] = item;
        }
    }

    public bool Remove(T item)
    {
        return Remove((object)item);
    }

    IEnumerator IEnumerable.GetEnumerator()
    {
        return GetEnumerator();
    }
}