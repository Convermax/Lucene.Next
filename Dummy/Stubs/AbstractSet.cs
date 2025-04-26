using System.Collections;
using System.Collections.ObjectModel;
using Xunit.Internal;

namespace System;
public abstract class AbstractSet<T1>: ISet<T1>, IReadOnlySet<T1>
{
    public int Count => Size();

    public bool IsReadOnly => false;

    public abstract int Size();
    public abstract bool Add(T1 o);
    public void AddAll(IEnumerable<T1> coll)
    {
        foreach(var item in coll)
        {
            this.Add(item);
        }
    }

    public virtual void Clear()
    {
        throw new NotImplementedException();
    }

    public abstract bool Contains(T1 item);

    public void CopyTo(T1[] array, int arrayIndex)
    {
        throw new NotImplementedException();
    }

    public void ExceptWith(IEnumerable<T1> other)
    {
        throw new NotImplementedException();
    }

    public abstract IEnumerator<T1> GetEnumerator();

    public void IntersectWith(IEnumerable<T1> other)
    {
        throw new NotImplementedException();
    }

    public bool IsProperSubsetOf(IEnumerable<T1> other)
    {
        throw new NotImplementedException();
    }

    public bool IsProperSupersetOf(IEnumerable<T1> other)
    {
        throw new NotImplementedException();
    }

    public bool IsSubsetOf(IEnumerable<T1> other)
    {
        throw new NotImplementedException();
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
        throw new NotImplementedException();
    }

    public bool Remove(T1 item)
    {
        throw new NotSupportedException();
    }

    public bool SetEquals(IEnumerable<T1> other)
    {
        throw new NotImplementedException();
    }

    public void SymmetricExceptWith(IEnumerable<T1> other)
    {
        throw new NotImplementedException();
    }

    public void UnionWith(IEnumerable<T1> other)
    {
        throw new NotImplementedException();
    }

    void ICollection<T1>.Add(T1 item)
    {
        Add(item);
    }

    IEnumerator IEnumerable.GetEnumerator()
    {
        return GetEnumerator();
    }
}