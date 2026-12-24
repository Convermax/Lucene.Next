using System.Collections;
using System.Diagnostics.CodeAnalysis;

namespace Lucene.Support;

public abstract class AbstractMap<T1, T2> : IReadOnlyDictionary<T1, T2>
{
    public abstract IEnumerable<T1> Keys { get; }

    public abstract IEnumerable<T2> Values { get; }

    public int Count => Size();

    public T2 this[T1 key] => throw new NotSupportedException("Use GetValueOrDefault(key, null)");

    public abstract K? Put<K>(T1 o, K value, K? def = null)
        where K : struct, T2;
    public abstract K? Put<K>(T1 o, K value)
        where K : class, T2;

    public void PutAll<K>(IEnumerable<KeyValuePair<T1, K>> c, K? def = null)
        where K : struct, T2
    {
        foreach (var kv in c)
        {
            this.Put(kv.Key, kv.Value);
        }
    }

    public void PutAll<TK, K>(IEnumerable<KeyValuePair<TK, K>> c, K? def = null)
        where TK : T1
        where K : struct, T2
    {
        foreach (var kv in c)
        {
            this.Put(kv.Key, kv.Value);
        }
    }

    public void PutAll<K>(IEnumerable<KeyValuePair<T1, K>> c)
        where K : class, T2
    {
        foreach (var kv in c)
        {
            this.Put(kv.Key, kv.Value);
        }
    }

    public void PutAll<TK, K>(IEnumerable<KeyValuePair<TK, K>> c)
        where TK : T1
        where K : class, T2
    {
        foreach (var kv in c)
        {
            this.Put(kv.Key, kv.Value);
        }
    }

    public abstract int Size();
    public bool IsEmpty()
    {
        return Size() == 0;
    }

    public abstract bool ContainsKey(T1 key);

    public abstract bool TryGetValue(T1 key, [MaybeNullWhen(false)] out T2 value);

    public abstract IEnumerator<KeyValuePair<T1, T2>> GetEnumerator();

    IEnumerator IEnumerable.GetEnumerator()
    {
        return GetEnumerator();
    }
}
