using System.Collections;

namespace Lucene.Support;

public abstract class AbstractSet<T1> : ISet<T1>, IReadOnlySet<T1>
{
    public int Count => Size();

    public bool IsReadOnly => false;

    public abstract int Size();
    public abstract bool Add(T1 o);
    public void AddAll(IEnumerable<T1> coll)
    {
        foreach (var item in coll)
        {
            this.Add(item);
        }
    }

    public virtual void Clear()
    {
        throw new NotSupportedException();
    }

    public abstract bool Contains(T1 item);

    public void CopyTo(T1[] array, int arrayIndex)
    {
        foreach (var item in this)
        {
            array[arrayIndex++] = item;
        }
    }

    public void ExceptWith(IEnumerable<T1> other)
    {
        throw new NotSupportedException();
    }

    public abstract IEnumerator<T1> GetEnumerator();

    public void IntersectWith(IEnumerable<T1> other)
    {
        throw new NotSupportedException();
    }

    public bool IsProperSubsetOf(IEnumerable<T1> other)
    {
        var others = new HashSet<T1>(other);
        return Count < others.Count && IsSubsetOf(others);
    }

    public bool IsProperSupersetOf(IEnumerable<T1> other)
    {
        var others = new HashSet<T1>(other);
        return Count > others.Count && IsSupersetOf(others);
    }

    public bool IsSubsetOf(IEnumerable<T1> other)
    {
        var others = other as ICollection<T1> ?? new HashSet<T1>(other);
        foreach (var item in this)
        {
            if (!others.Contains(item))
                return false;
        }
        return true;
    }

    public bool IsSupersetOf(IEnumerable<T1> other)
    {
        foreach (var key in other)
        {
            if (!this.Contains(key))
                return false;
        }
        return true;
    }

    public bool Overlaps(IEnumerable<T1> other)
    {
        return other.Any(Contains);
    }

    public bool Remove(T1 item)
    {
        throw new NotSupportedException();
    }

    public bool SetEquals(IEnumerable<T1> other)
    {
        var others = new HashSet<T1>(other);
        return Count == others.Count && IsSupersetOf(others);
    }

    public void SymmetricExceptWith(IEnumerable<T1> other)
    {
        throw new NotSupportedException();
    }

    public void UnionWith(IEnumerable<T1> other)
    {
        AddAll(other);
    }

    void ICollection<T1>.Add(T1 item)
    {
        Add(item);
    }

    IEnumerator IEnumerable.GetEnumerator()
    {
        return GetEnumerator();
    }

    public override string ToString() => JavaText.FormatCollection(this);
}
