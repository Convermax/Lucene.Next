using System.Collections;
using System.Diagnostics.CodeAnalysis;

namespace Lucene.Support;

public class WeakHashMap<T1, T2> : IDictionary<T1, T2>, Objects.IJavaMap
{
    private readonly Dictionary<WeakKey, T2> map = new(WeakKeyComparer.Instance);
    private bool hasNullKey;
    private T2 nullValue = default!;
    private int opsSinceExpunge;

    private sealed class WeakKey
    {
        private readonly WeakReference<object>? weakRef;
        private readonly object? strongLookup;
        public readonly int HashCode;

        public WeakKey(object target, bool forLookup)
        {
            HashCode = target.GetHashCode();
            if (forLookup)
                strongLookup = target;
            else
                weakRef = new WeakReference<object>(target);
        }

        public bool TryGetTarget([MaybeNullWhen(false)] out object target)
        {
            if (strongLookup is not null)
            {
                target = strongLookup;
                return true;
            }
            return weakRef!.TryGetTarget(out target);
        }
    }

    private sealed class WeakKeyComparer : IEqualityComparer<WeakKey>
    {
        public static readonly WeakKeyComparer Instance = new();

        public bool Equals(WeakKey? x, WeakKey? y)
        {
            if (ReferenceEquals(x, y))
                return true;
            if (x is null || y is null || x.HashCode != y.HashCode)
                return false;
            if (!x.TryGetTarget(out object? tx) || !y.TryGetTarget(out object? ty))
                return false;
            return tx.Equals(ty);
        }

        public int GetHashCode(WeakKey obj) => obj.HashCode;
    }

    private void ExpungeStaleEntries()
    {
        opsSinceExpunge = 0;
        List<WeakKey>? dead = null;
        foreach (var entry in map)
        {
            if (!entry.Key.TryGetTarget(out _))
                (dead ??= []).Add(entry.Key);
        }
        if (dead is null)
            return;
        foreach (var key in dead)
            map.Remove(key);
    }

    public T2 this[T1 key]
    {
        get
        {
            if (key is null)
            {
                if (!hasNullKey)
                    throw new KeyNotFoundException();
                return nullValue;
            }
            return map[new WeakKey(key, forLookup: true)];
        }
        set
        {
            if (key is null)
            {
                hasNullKey = true;
                nullValue = value;
                return;
            }
            if (++opsSinceExpunge >= Math.Max(16, map.Count))
                ExpungeStaleEntries();
            map[new WeakKey(key, forLookup: false)] = value;
        }
    }

    public int Count
    {
        get
        {
            ExpungeStaleEntries();
            return map.Count + (hasNullKey ? 1 : 0);
        }
    }

    public bool IsReadOnly => false;

    public ICollection<T1> Keys
    {
        get
        {
            ExpungeStaleEntries();
            var list = new List<T1>(map.Count + (hasNullKey ? 1 : 0));
            if (hasNullKey)
                list.Add(default!);
            foreach (var k in map.Keys)
            {
                if (k.TryGetTarget(out object? target))
                    list.Add((T1)target);
            }
            return list;
        }
    }

    public ICollection<T2> Values
    {
        get
        {
            ExpungeStaleEntries();
            var list = new List<T2>(map.Count + (hasNullKey ? 1 : 0));
            if (hasNullKey)
                list.Add(nullValue);
            foreach (var entry in map)
            {
                if (entry.Key.TryGetTarget(out _))
                    list.Add(entry.Value);
            }
            return list;
        }
    }

    public void Add(T1 key, T2 value)
    {
        if (key is null)
        {
            if (hasNullKey)
                throw new ArgumentException("An item with the same key has already been added.");
            hasNullKey = true;
            nullValue = value;
            return;
        }
        if (++opsSinceExpunge >= Math.Max(16, map.Count))
            ExpungeStaleEntries();
        map.Add(new WeakKey(key, forLookup: false), value);
    }

    public void Add(KeyValuePair<T1, T2> item) => Add(item.Key, item.Value);

    public void Clear()
    {
        hasNullKey = false;
        nullValue = default!;
        opsSinceExpunge = 0;
        map.Clear();
    }

    public bool Contains(KeyValuePair<T1, T2> item) =>
        TryGetValue(item.Key, out var value) && EqualityComparer<T2>.Default.Equals(value, item.Value);

    public bool ContainsKey(T1 key)
    {
        if (key is null)
            return hasNullKey;
        return map.ContainsKey(new WeakKey(key, forLookup: true));
    }

    public void CopyTo(KeyValuePair<T1, T2>[] array, int arrayIndex)
    {
        foreach (var entry in this)
            array[arrayIndex++] = entry;
    }

    public IEnumerator<KeyValuePair<T1, T2>> GetEnumerator()
    {
        ExpungeStaleEntries();
        if (hasNullKey)
            yield return new KeyValuePair<T1, T2>(default!, nullValue);
        foreach (var entry in map)
        {
            if (entry.Key.TryGetTarget(out object? target))
                yield return new KeyValuePair<T1, T2>((T1)target, entry.Value);
        }
    }

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

    public bool Remove(T1 key)
    {
        if (key is null)
        {
            if (!hasNullKey)
                return false;
            hasNullKey = false;
            nullValue = default!;
            return true;
        }
        ExpungeStaleEntries();
        return map.Remove(new WeakKey(key, forLookup: true));
    }

    public bool Remove(KeyValuePair<T1, T2> item) => Contains(item) && Remove(item.Key);

    public bool TryGetValue(T1 key, [MaybeNullWhen(false)] out T2 value)
    {
        if (key is null)
        {
            value = hasNullKey ? nullValue : default;
            return hasNullKey;
        }
        return map.TryGetValue(new WeakKey(key, forLookup: true), out value);
    }

    public override bool Equals(object? obj) => obj is not null && Objects.MapEquals(this, obj);

    public override int GetHashCode() => Objects.MapHashCode(this);

    public override string ToString() => JavaText.FormatCollection(this);

    IEnumerable<(object? Key, object? Value)> Objects.IJavaMap.JavaEntries()
    {
        ExpungeStaleEntries();
        if (hasNullKey)
            yield return (null, nullValue);
        foreach (var entry in map)
        {
            if (entry.Key.TryGetTarget(out object? target))
                yield return (target, entry.Value);
        }
    }
}
