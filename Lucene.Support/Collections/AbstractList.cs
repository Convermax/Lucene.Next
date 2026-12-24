using System.Collections;

namespace Lucene.Support;

public abstract class AbstractList<T1> : IList<T1>, IReadOnlyList<T1>
{
    public int Count => Size();

    public bool IsReadOnly => true;

    public T1 this[int index] => Get(index);

    T1 IList<T1>.this[int index]
    {
        get => Get(index);
        set => throw new NotSupportedException();
    }

    public abstract int Size();
    public abstract T1 Get(int index);

    public int IndexOf(T1 item)
    {
        var comparer = EqualityComparer<T1>.Default;
        int n = Size();
        for (int i = 0; i < n; i++)
        {
            if (comparer.Equals(Get(i), item))
                return i;
        }
        return -1;
    }

    public bool Contains(T1 item) => IndexOf(item) >= 0;

    public void CopyTo(T1[] array, int arrayIndex)
    {
        int n = Size();
        for (int i = 0; i < n; i++)
            array[arrayIndex + i] = Get(i);
    }

    public void Add(T1 item) => throw new NotSupportedException();
    public void Clear() => throw new NotSupportedException();
    public void Insert(int index, T1 item) => throw new NotSupportedException();
    public bool Remove(T1 item) => throw new NotSupportedException();
    public void RemoveAt(int index) => throw new NotSupportedException();

    public IEnumerator<T1> GetEnumerator()
    {
        var i = 0;
        while (i < Count)
        {
            yield return Get(i++);
        }
    }

    IEnumerator IEnumerable.GetEnumerator()
    {
        return GetEnumerator();
    }

    public override string ToString() => JavaText.FormatCollection(this);
}
