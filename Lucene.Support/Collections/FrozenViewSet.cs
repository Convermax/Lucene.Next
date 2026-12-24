using System.Collections;

namespace Lucene.Support;

internal class FrozenViewSet<T> : ISet<T>
{
    private ISet<T> hashSet;

    public FrozenViewSet(ISet<T> hashSet)
    {
        this.hashSet = hashSet ?? throw new NullReferenceException();
    }

    public int Count => hashSet.Count;

    public bool IsReadOnly => true;

    public bool Add(T item)
    {
        throw new NotSupportedException();
    }

    public void Clear()
    {
        throw new NotSupportedException();
    }

    public bool Contains(T item)
    {
        return hashSet.Contains(item);
    }

    public void CopyTo(T[] array, int arrayIndex)
    {
        hashSet.CopyTo(array, arrayIndex);
    }

    public void ExceptWith(IEnumerable<T> other)
    {
        throw new NotSupportedException();
    }

    public IEnumerator<T> GetEnumerator()
    {
        return hashSet.GetEnumerator();
    }

    public void IntersectWith(IEnumerable<T> other)
    {
        throw new NotSupportedException();
    }

    public bool IsProperSubsetOf(IEnumerable<T> other)
    {
        return hashSet.IsProperSubsetOf(other);
    }

    public bool IsProperSupersetOf(IEnumerable<T> other)
    {
        return hashSet.IsProperSupersetOf(other);
    }

    public bool IsSubsetOf(IEnumerable<T> other)
    {
        return hashSet.IsSubsetOf(other);
    }

    public bool IsSupersetOf(IEnumerable<T> other)
    {
        return hashSet.IsSupersetOf(other);
    }

    public bool Overlaps(IEnumerable<T> other)
    {
        return hashSet.Overlaps(other);
    }

    public bool Remove(T item)
    {
        throw new NotSupportedException();
    }

    public bool SetEquals(IEnumerable<T> other)
    {
        return hashSet.SetEquals(other);
    }

    public void SymmetricExceptWith(IEnumerable<T> other)
    {
        throw new NotSupportedException();
    }

    public void UnionWith(IEnumerable<T> other)
    {
        throw new NotSupportedException();
    }

    void ICollection<T>.Add(T item)
    {
        throw new NotSupportedException();
    }

    IEnumerator IEnumerable.GetEnumerator()
    {
        return GetEnumerator();
    }

    public override bool Equals(object? obj) => obj is not null && Objects.SetEquals(this, obj);

    public override int GetHashCode() => Objects.SetHashCode(this);

    public override string ToString() => JavaText.FormatCollection(this);
}
