using System.Collections;
using System.Diagnostics.CodeAnalysis;

namespace Lucene.Support;

/// <summary>
/// A dictionary in the order in which the keys were added, also when some are removed, and removing takes the same time wherever
/// the key is. LinkedHashMap is a plain Dictionary: it keeps the order only as long as nothing is removed
/// </summary>
public sealed class LinkedDictionary<TK, TV> : IDictionary<TK, TV>
    where TK : notnull
{
    private readonly Dictionary<TK, LinkedListNode<KeyValuePair<TK, TV>>> nodes = [];
    private readonly LinkedList<KeyValuePair<TK, TV>> order = new();

    public int Count => nodes.Count;
    public bool IsReadOnly => false;
    public ICollection<TK> Keys => order.Select(entry => entry.Key).ToList();
    public ICollection<TV> Values => order.Select(entry => entry.Value).ToList();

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
}
