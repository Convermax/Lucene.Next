using Lucene.Search.Suggest.Fst;
using Lucene.Util;

namespace Lucene.Search.Suggest;

/// <summary>
/// An <see cref="IBytesRefSorter"/> that keeps all the entries in memory.
/// </summary>
/// <remarks>
/// <para>This API is experimental and might change in incompatible ways in the next release.</para>
/// <para>This API is for internal purposes only and might change in incompatible ways in the next release.</para>
/// </remarks>
public sealed class InMemorySorter : IBytesRefSorter
{
    private readonly BytesRefArray buffer = new BytesRefArray(Counter.NewCounter());
    private bool closed = false;
    private readonly IComparer<BytesRef> comparator;

    /// <summary>
    /// Creates an InMemorySorter, sorting entries by the provided comparator.
    /// </summary>
    public InMemorySorter(IComparer<BytesRef> comparator)
    {
        this.comparator = comparator;
    }

    public void Add(BytesRef utf8)
    {
        if (closed)
            throw new InvalidOperationException();
        buffer.Append(utf8);
    }

    public IBytesRefIterator GetIterator()
    {
        closed = true;
        return buffer.GetEnumerator(comparator);
    }

    public IComparer<BytesRef> Comparator => comparator;
}
