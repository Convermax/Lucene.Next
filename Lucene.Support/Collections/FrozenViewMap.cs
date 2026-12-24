using System.Collections;
using System.Diagnostics.CodeAnalysis;

namespace Lucene.Support;

internal class FrozenViewMap<TK, TV> : IDictionary<TK, TV>, Objects.IJavaMap
{
    private IDictionary<TK, TV> map;

    public FrozenViewMap(IDictionary<TK, TV>? map)
    {
        this.map = map ?? throw new NullReferenceException();
    }

    public TV this[TK key] { get => map[key]; set => throw new NotSupportedException(); }

    public ICollection<TK> Keys => new FrozenViewCollection<TK>(map.Keys);

    public ICollection<TV> Values => new FrozenViewCollection<TV>(map.Values);

    public int Count => map.Count;

    public bool IsReadOnly => true;

    public void Add(TK key, TV value)
    {
        throw new NotSupportedException();
    }

    public void Add(KeyValuePair<TK, TV> item)
    {
        throw new NotSupportedException();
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

    public override bool Equals(object? obj) => obj is not null && Objects.MapEquals(this, obj);

    public override int GetHashCode() => Objects.MapHashCode(this);

    public override string ToString() => JavaText.FormatCollection(this);

    IEnumerable<(object? Key, object? Value)> Objects.IJavaMap.JavaEntries()
    {
        foreach (var entry in map)
            yield return (entry.Key, entry.Value);
    }
}
