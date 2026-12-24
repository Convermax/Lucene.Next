using System.Collections;
using System.Diagnostics.CodeAnalysis;

namespace Lucene.Support;

/// <summary>
/// A dictionary in the order in which the keys were added, also when some are removed, and removing takes the same time wherever
/// the key is. LinkedHashMap is a plain Dictionary: it keeps the order only as long as nothing is removed
/// </summary>
public sealed class LinkedDictionary<TK, TV> : IDictionary<TK, TV>, Objects.IJavaMap
    where TK : notnull
{
    private readonly Dictionary<TK, LinkedListNode<KeyValuePair<TK, TV>>> nodes = [];
    private readonly LinkedList<KeyValuePair<TK, TV>> order = new();

    public int Count => nodes.Count;
    public bool IsReadOnly => false;
    public ICollection<TK> Keys => new KeyCollection(this);
    public ICollection<TV> Values => new ValueCollection(this);

    public TV this[TK key]
    {
        get => nodes[key].Value.Value;
        set
        {
            if (nodes.TryGetValue(key, out var node))
                node.Value = new(key, value);
            else
                Add(key, value);
        }
    }

    public void Add(TK key, TV value)
    {
        var node = new LinkedListNode<KeyValuePair<TK, TV>>(new(key, value));
        nodes.Add(key, node);
        order.AddLast(node);
    }

    public bool Remove(TK key)
    {
        if (!nodes.Remove(key, out var node))
            return false;
        order.Remove(node);
        return true;
    }

    public bool TryGetValue(TK key, [MaybeNullWhen(false)] out TV value)
    {
        bool found = nodes.TryGetValue(key, out var node);
        value = found ? node!.Value.Value : default;
        return found;
    }

    public void Clear()
    {
        nodes.Clear();
        order.Clear();
    }

    public bool ContainsKey(TK key) => nodes.ContainsKey(key);
    public IEnumerator<KeyValuePair<TK, TV>> GetEnumerator() => order.GetEnumerator();
    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
    void ICollection<KeyValuePair<TK, TV>>.Add(KeyValuePair<TK, TV> entry) => Add(entry.Key, entry.Value);
    bool ICollection<KeyValuePair<TK, TV>>.Contains(KeyValuePair<TK, TV> entry) => TryGetValue(entry.Key, out var value) && EqualityComparer<TV>.Default.Equals(value, entry.Value);
    void ICollection<KeyValuePair<TK, TV>>.CopyTo(KeyValuePair<TK, TV>[] array, int index) => order.CopyTo(array, index);
    bool ICollection<KeyValuePair<TK, TV>>.Remove(KeyValuePair<TK, TV> entry) => ((ICollection<KeyValuePair<TK, TV>>)this).Contains(entry) && Remove(entry.Key);

    public override bool Equals(object? obj) => obj is not null && Objects.MapEquals(this, obj);

    public override int GetHashCode() => Objects.MapHashCode(this);

    public override string ToString() => JavaText.FormatCollection(this);

    IEnumerable<(object? Key, object? Value)> Objects.IJavaMap.JavaEntries()
    {
        foreach (var entry in order)
            yield return (entry.Key, entry.Value);
    }

    private sealed class KeyCollection(LinkedDictionary<TK, TV> dict) : ICollection<TK>
    {
        public int Count => dict.Count;
        public bool IsReadOnly => false;
        public void Add(TK item) => throw new NotSupportedException();
        public void Clear() => dict.Clear();
        public bool Contains(TK item) => dict.ContainsKey(item);
        public void CopyTo(TK[] array, int arrayIndex)
        {
            foreach (var entry in dict.order)
                array[arrayIndex++] = entry.Key;
        }

        public IEnumerator<TK> GetEnumerator()
        {
            foreach (var entry in dict.order)
                yield return entry.Key;
        }
        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
        public bool Remove(TK item) => dict.Remove(item);
    }

    private sealed class ValueCollection(LinkedDictionary<TK, TV> dict) : ICollection<TV>
    {
        public int Count => dict.Count;
        public bool IsReadOnly => false;
        public void Add(TV item) => throw new NotSupportedException();
        public void Clear() => dict.Clear();
        public bool Contains(TV item)
        {
            var eq = EqualityComparer<TV>.Default;
            foreach (var entry in dict.order)
            {
                if (eq.Equals(entry.Value, item))
                    return true;
            }
            return false;
        }

        public void CopyTo(TV[] array, int arrayIndex)
        {
            foreach (var entry in dict.order)
                array[arrayIndex++] = entry.Value;
        }

        public IEnumerator<TV> GetEnumerator()
        {
            foreach (var entry in dict.order)
                yield return entry.Value;
        }
        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
        public bool Remove(TV item)
        {
            var eq = EqualityComparer<TV>.Default;
            for (var node = dict.order.First; node is not null; node = node.Next)
            {
                if (eq.Equals(node.Value.Value, item))
                {
                    dict.Remove(node.Value.Key);
                    return true;
                }
            }
            return false;
        }
    }
}
