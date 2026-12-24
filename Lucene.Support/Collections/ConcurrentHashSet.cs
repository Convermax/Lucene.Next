using System.Collections;
using System.Collections.Concurrent;

namespace Lucene.Support;

/// <summary>
/// Java's ConcurrentHashMap.newKeySet(). Whoever goes through it while others change it sees some of the changes and gets no error
/// </summary>
public sealed class ConcurrentHashSet<T> : ICollection<T>, IReadOnlyCollection<T>
    where T : notnull
{
    private readonly ConcurrentDictionary<T, byte> items = new();

    public int Count => items.Count;
    public bool IsReadOnly => false;

    public bool IsEmpty() => items.IsEmpty;
    public bool Add(T item) => items.TryAdd(item, 0);
    public bool TryRemove(T item) => items.TryRemove(item, out _);
    public bool Contains(T item) => items.ContainsKey(item);
    public void Clear() => items.Clear();
    public void CopyTo(T[] array, int index) => items.Keys.CopyTo(array, index);
    public IEnumerator<T> GetEnumerator() => items.Select(entry => entry.Key).GetEnumerator();
    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
    void ICollection<T>.Add(T item) => Add(item);
    bool ICollection<T>.Remove(T item) => TryRemove(item);

    public override string ToString() => JavaText.FormatCollection(this);
}
