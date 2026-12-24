using System.Collections;

namespace Lucene.Support;

internal sealed class FrozenViewCollection<T>(ICollection<T> collection) : ICollection<T>, IReadOnlyCollection<T>
{
    public int Count => collection.Count;

    public bool IsReadOnly => true;

    public bool Contains(T item) => collection.Contains(item);

    public void CopyTo(T[] array, int arrayIndex) => collection.CopyTo(array, arrayIndex);

    public IEnumerator<T> GetEnumerator() => collection.GetEnumerator();

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

    public void Add(T item) => throw new NotSupportedException();

    public void Clear() => throw new NotSupportedException();

    public bool Remove(T item) => throw new NotSupportedException();
}
