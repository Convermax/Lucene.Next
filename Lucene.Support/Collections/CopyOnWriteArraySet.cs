using System.Collections;
using System.Collections.Immutable;

namespace Lucene.Support;

/// <summary>
/// Every change replaces the array, so it can be enumerated while other threads change the set.
/// </summary>
public class CopyOnWriteArraySet<T> : IEnumerable<T>, Objects.IJavaSet
{
    private ImmutableArray<T> items = [];

    public bool Add(T item) => ImmutableInterlocked.Update(ref items, current => current.Contains(item) ? current : current.Add(item));

    public IEnumerator<T> GetEnumerator() => ((IEnumerable<T>)items).GetEnumerator();

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

    public override bool Equals(object? obj) => obj is not null && Objects.SetEquals(this, obj);

    public override int GetHashCode() => Objects.SetHashCode(this);

    public override string ToString() => JavaText.FormatCollection(this);
}
