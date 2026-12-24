using System.Collections;

namespace Lucene.Support;

/// <summary>
/// Locks itself for every operation, as the wrappers of Java's Collections.synchronized* do. Enumerating reads a copy
/// made under the lock, so it needs no lock of the caller's and never sees a change halfway.
/// </summary>
internal class SynchronizedCollection<T> : ICollection<T>
{
    private readonly ICollection<T> items;

    public SynchronizedCollection(ICollection<T> items)
    {
        this.items = items;
    }

    public int Count
    {
        get
        {
            lock (this)
            {
                return items.Count;
            }
        }
    }

    public bool IsReadOnly => false;

    public void Add(T item)
    {
        lock (this)
        {
            items.Add(item);
        }
    }

    public void Clear()
    {
        lock (this)
        {
            items.Clear();
        }
    }

    public bool Contains(T item)
    {
        lock (this)
        {
            return items.Contains(item);
        }
    }

    public void CopyTo(T[] array, int arrayIndex)
    {
        lock (this)
        {
            items.CopyTo(array, arrayIndex);
        }
    }

    public bool Remove(T item)
    {
        lock (this)
        {
            return items.Remove(item);
        }
    }

    public IEnumerator<T> GetEnumerator()
    {
        lock (this)
        {
            return new List<T>(items).GetEnumerator();
        }
    }

    IEnumerator IEnumerable.GetEnumerator()
    {
        return GetEnumerator();
    }

    public override string ToString()
    {
        lock (this)
        {
            return JavaText.FormatCollection(this);
        }
    }
}
