using System.Collections;
using System.Collections.Immutable;

namespace Lucene.Support;

/// <summary>
/// Every change replaces the array, so it can be enumerated while other threads change the list.
/// </summary>
public class CopyOnWriteArrayList<T1> : IList<T1>
{
    private ImmutableArray<T1> items = [];

    public T1 this[int index]
    {
        get => items[index];
        set => ImmutableInterlocked.Update(ref items, current => current.SetItem(index, value));
    }

    public int Count => items.Length;

    public bool IsReadOnly => false;

    public void Add(T1 item) => ImmutableInterlocked.Update(ref items, current => current.Add(item));

    public void Clear() => ImmutableInterlocked.InterlockedExchange(ref items, []);

    public bool Contains(T1 item) => items.Contains(item);

    public void CopyTo(T1[] array, int arrayIndex) => items.CopyTo(array, arrayIndex);

    public IEnumerator<T1> GetEnumerator() => ((IEnumerable<T1>)items).GetEnumerator();

    public int IndexOf(T1 item) => items.IndexOf(item);

    public void Insert(int index, T1 item) => ImmutableInterlocked.Update(ref items, current => current.Insert(index, item));

    public bool Remove(T1 item) => ImmutableInterlocked.Update(ref items, current => current.Remove(item));

    public void RemoveAt(int index) => ImmutableInterlocked.Update(ref items, current => current.RemoveAt(index));

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

    public override bool Equals(object? obj) => obj is not null && Objects.ListEquals(this, obj);

    public override int GetHashCode() => Objects.ListHashCode(this);

    public override string ToString() => JavaText.FormatCollection(this);
}
