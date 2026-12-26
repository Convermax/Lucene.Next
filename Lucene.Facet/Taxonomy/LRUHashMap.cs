using System.Collections;

namespace Lucene.Facet.Taxonomy;

/// <summary>
/// Bounded access-order map that removes the least recently used entry whenever inserting exceeds
/// <see cref="MaxSize"/>. Not thread-safe: callers must synchronize both reads and writes because
/// every read moves the entry to the most-recently-used position.
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public class LRUHashMap<K, V> : IEnumerable<KeyValuePair<K, V>>, ICloneable where K : notnull
{
    private readonly Dictionary<K, LinkedListNode<KeyValuePair<K, V>>> map;
    private readonly LinkedList<KeyValuePair<K, V>> order;
    private int maxSize;

    /// <summary>
    /// Create a new hash map with a bounded size and with least recently used entries removed.
    /// </summary>
    public LRUHashMap(int maxSize)
    {
        this.maxSize = maxSize;
        map = new Dictionary<K, LinkedListNode<KeyValuePair<K, V>>>();
        order = new LinkedList<KeyValuePair<K, V>>();
    }

    private LRUHashMap(LRUHashMap<K, V> other)
    {
        maxSize = other.maxSize;
        map = new Dictionary<K, LinkedListNode<KeyValuePair<K, V>>>(other.map.Count);
        order = new LinkedList<KeyValuePair<K, V>>();
        foreach (KeyValuePair<K, V> entry in other.order)
        {
            LinkedListNode<KeyValuePair<K, V>> node = order.AddLast(entry);
            map[entry.Key] = node;
        }
    }

    /// <summary>
    /// Return or update the maximum number of entries kept in the map.
    /// </summary>
    public virtual int MaxSize
    {
        get => maxSize;
        set
        {
            maxSize = value;
            TrimToMaxSize();
        }
    }

    public int Count => map.Count;

    public int Size() => map.Count;

    public bool ContainsKey(K key) => map.ContainsKey(key);

    public V Get(K key)
    {
        if (!map.TryGetValue(key, out LinkedListNode<KeyValuePair<K, V>> node))
        {
            return default;
        }

        MoveToLast(node);
        return node.Value.Value;
    }

    public bool TryGetValue(K key, out V value)
    {
        if (!map.TryGetValue(key, out LinkedListNode<KeyValuePair<K, V>> node))
        {
            value = default;
            return false;
        }

        MoveToLast(node);
        value = node.Value.Value;
        return true;
    }

    public V Put(K key, V value)
    {
        if (map.TryGetValue(key, out LinkedListNode<KeyValuePair<K, V>> existing))
        {
            V previous = existing.Value.Value;
            existing.Value = new KeyValuePair<K, V>(key, value);
            MoveToLast(existing);
            return previous;
        }

        LinkedListNode<KeyValuePair<K, V>> node = order.AddLast(new KeyValuePair<K, V>(key, value));
        map[key] = node;
        TrimToMaxSize();
        return default;
    }

    public bool Remove(K key)
    {
        if (!map.Remove(key, out LinkedListNode<KeyValuePair<K, V>> node))
        {
            return false;
        }

        order.Remove(node);
        return true;
    }

    public void Clear()
    {
        map.Clear();
        order.Clear();
    }

    public void PutAll(IEnumerable<KeyValuePair<K, V>> entries)
    {
        foreach (KeyValuePair<K, V> entry in entries)
        {
            Put(entry.Key, entry.Value);
        }
    }

    internal bool RemoveEldest()
    {
        LinkedListNode<KeyValuePair<K, V>> first = order.First;
        if (first == null)
        {
            return false;
        }

        order.RemoveFirst();
        map.Remove(first.Value.Key);
        return true;
    }

    public virtual LRUHashMap<K, V> Clone() => new(this);

    object ICloneable.Clone() => Clone();

    public IEnumerator<KeyValuePair<K, V>> GetEnumerator() => order.GetEnumerator();

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

    private void MoveToLast(LinkedListNode<KeyValuePair<K, V>> node)
    {
        if (node.Next != null)
        {
            order.Remove(node);
            order.AddLast(node);
        }
    }

    private void TrimToMaxSize()
    {
        while (map.Count > maxSize && order.First != null)
        {
            LinkedListNode<KeyValuePair<K, V>> first = order.First;
            order.RemoveFirst();
            map.Remove(first.Value.Key);
        }
    }
}
