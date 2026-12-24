using System.Diagnostics.CodeAnalysis;

namespace Lucene.Support;

internal sealed class SynchronizedDictionary<TKey, TValue> : SynchronizedCollection<KeyValuePair<TKey, TValue>>, IDictionary<TKey, TValue>, Objects.IJavaMap
{
    private readonly IDictionary<TKey, TValue> dictionary;

    public SynchronizedDictionary(IDictionary<TKey, TValue> dictionary) : base(dictionary)
    {
        this.dictionary = dictionary;
    }

    public TValue this[TKey key]
    {
        get
        {
            lock (this)
            {
                return dictionary[key];
            }
        }
        set
        {
            lock (this)
            {
                dictionary[key] = value;
            }
        }
    }

    public ICollection<TKey> Keys
    {
        get
        {
            lock (this)
            {
                return new List<TKey>(dictionary.Keys);
            }
        }
    }

    public ICollection<TValue> Values
    {
        get
        {
            lock (this)
            {
                return new List<TValue>(dictionary.Values);
            }
        }
    }

    public void Add(TKey key, TValue value)
    {
        lock (this)
        {
            dictionary.Add(key, value);
        }
    }

    public bool ContainsKey(TKey key)
    {
        lock (this)
        {
            return dictionary.ContainsKey(key);
        }
    }

    public bool Remove(TKey key)
    {
        lock (this)
        {
            return dictionary.Remove(key);
        }
    }

    public bool TryGetValue(TKey key, [MaybeNullWhen(false)] out TValue value)
    {
        lock (this)
        {
            return dictionary.TryGetValue(key, out value);
        }
    }

    public override bool Equals(object? obj)
    {
        lock (this)
        {
            return obj is not null && Objects.MapEquals(this, obj);
        }
    }

    public override int GetHashCode()
    {
        lock (this)
        {
            return Objects.MapHashCode(this);
        }
    }

    IEnumerable<(object? Key, object? Value)> Objects.IJavaMap.JavaEntries()
    {
        lock (this)
        {
            var copy = new (object? Key, object? Value)[dictionary.Count];
            int i = 0;
            foreach (var entry in dictionary)
                copy[i++] = (entry.Key, entry.Value);
            return copy;
        }
    }
}
