using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace System;

internal class KeySetView<TK, TV>: ISet<TK>
{
    private IDictionary<TK, TV> dic;

    public KeySetView(IDictionary<TK, TV> dic)
    {
        this.dic = dic;
    }

    public int Count => dic.Count;

    public bool IsReadOnly => false;

    public bool Add(TK item)
    {
        throw new NotSupportedException();
    }

    public void Clear()
    {
        dic.Clear();
    }

    public bool Contains(TK item)
    {
        return dic.ContainsKey(item);
    }

    public void CopyTo(TK[] array, int arrayIndex)
    {
        dic.Keys.CopyTo(array, arrayIndex);
    }

    public void ExceptWith(IEnumerable<TK> other)
    {
        throw new NotImplementedException();
    }

    public IEnumerator<TK> GetEnumerator()
    {
        return dic.Keys.GetEnumerator();
    }

    public void IntersectWith(IEnumerable<TK> other)
    {
        throw new NotImplementedException();
    }

    public bool IsProperSubsetOf(IEnumerable<TK> other)
    {
        throw new NotImplementedException();
    }

    public bool IsProperSupersetOf(IEnumerable<TK> other)
    {
        throw new NotImplementedException();
    }

    public bool IsSubsetOf(IEnumerable<TK> other)
    {
        throw new NotImplementedException();
    }

    public bool IsSupersetOf(IEnumerable<TK> other)
    {
        throw new NotImplementedException();
    }

    public bool Overlaps(IEnumerable<TK> other)
    {
        throw new NotImplementedException();
    }

    public bool Remove(TK item)
    {
        return dic.Remove(item);
    }

    public bool SetEquals(IEnumerable<TK> other)
    {
        throw new NotImplementedException();
    }

    public void SymmetricExceptWith(IEnumerable<TK> other)
    {
        throw new NotImplementedException();
    }

    public void UnionWith(IEnumerable<TK> other)
    {
        throw new NotImplementedException();
    }

    void ICollection<TK>.Add(TK item)
    {
        throw new NotImplementedException();
    }

    IEnumerator IEnumerable.GetEnumerator()
    {
        return GetEnumerator();
    }
}
