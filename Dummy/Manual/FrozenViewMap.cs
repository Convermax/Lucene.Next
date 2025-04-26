using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace System;

internal class FrozenViewMap<TK, TV> : IDictionary<TK, TV>
{
    private IDictionary<TK, TV>? map;

    public FrozenViewMap(IDictionary<TK, TV>? map)
    {
        this.map = map;
    }

    public TV this[TK key] { get => map[key]; set => throw new NotSupportedException(); }

    public ICollection<TK> Keys => map.Keys;

    public ICollection<TV> Values => map.Values;

    public int Count => map.Count;

    public bool IsReadOnly => true;

    public void Add(TK key, TV value)
    {
        throw new NotSupportedException();
    }

    public void Add(KeyValuePair<TK, TV> item)
    {
        throw new NotImplementedException();
    }

    public void Clear()
    {
        throw new NotSupportedException();
    }

    public bool Contains(KeyValuePair<TK, TV> item)
    {
        return map.Contains(item);
    }

    public bool ContainsKey(TK key)
    {
        return map.ContainsKey(key);
    }

    public void CopyTo(KeyValuePair<TK, TV>[] array, int arrayIndex)
    {
        map.CopyTo(array, arrayIndex);
    }

    public IEnumerator<KeyValuePair<TK, TV>> GetEnumerator()
    {
        return map.GetEnumerator();
    }

    public bool Remove(TK key)
    {
        throw new NotSupportedException();
    }

    public bool Remove(KeyValuePair<TK, TV> item)
    {
        throw new NotSupportedException();
    }

    public bool TryGetValue(TK key, [MaybeNullWhen(false)] out TV value)
    {
        return map.TryGetValue(key, out value);
    }

    IEnumerator IEnumerable.GetEnumerator()
    {
        return GetEnumerator();
    }
}
