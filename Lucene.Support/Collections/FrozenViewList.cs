using System.Collections;

namespace Lucene.Support;

public class FrozenViewList<T> : IList<T>, IReadOnlyList<T>
{
    private IList<T> list;

    public FrozenViewList(IList<T> list)
    {
        this.list = list ?? throw new NullReferenceException();
    }

    public T this[int index] { get => list[index]; set => throw new NotSupportedException(); }

    public int Count => list.Count;

    public bool IsReadOnly => true;

    public void Add(T item)
    {
        throw new NotSupportedException();
    }

    public virtual void Clear()
    {
        throw new NotSupportedException();
    }

    public bool Contains(T item)
    {
        return list.Contains(item);
    }

    public void CopyTo(T[] array, int arrayIndex)
    {
        list.CopyTo(array, arrayIndex);
    }

    public IEnumerator<T> GetEnumerator()
    {
        return list.GetEnumerator();
    }

    public int IndexOf(T item)
    {
        return list.IndexOf(item);
    }

    public void Insert(int index, T item)
    {
        throw new NotSupportedException();
    }

    public virtual bool Remove(T item)
    {
        throw new NotSupportedException();
    }

    public void RemoveAt(int index)
    {
        throw new NotSupportedException();
    }

    IEnumerator IEnumerable.GetEnumerator()
    {
        return GetEnumerator();
    }

    public override bool Equals(object? obj) => obj is not null && Objects.ListEquals(this, obj);

    public override int GetHashCode() => Objects.ListHashCode(this);

    public override string ToString() => JavaText.FormatCollection(this);
}
