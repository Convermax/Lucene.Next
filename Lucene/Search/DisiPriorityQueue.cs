using System.Collections;

namespace Lucene.Search;

/// <summary>
/// A priority queue of DocIdSetIterators that orders by current doc ID. This specialization is
/// needed over <c>PriorityQueue</c> because the pluggable comparison function makes the rebalancing
/// quite slow.
/// </summary>
/// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
public abstract class DisiPriorityQueue : IEnumerable<DisiWrapper>
{
    /// <summary>
    /// Create a <see cref="DisiPriorityQueue"/> of the given maximum size.
    /// </summary>
    public static DisiPriorityQueue OfMaxSize(int maxSize)
    {
        if (maxSize <= 2)
        {
            return new DisiPriorityQueue2();
        }
        else
        {
            return new DisiPriorityQueueN(maxSize);
        }
    }

    /// <summary>
    /// Return the number of entries in this heap.
    /// </summary>
    public abstract int Count { get; }
    /// <summary>
    /// Return top value in this heap, or null if the heap is empty.
    /// </summary>
    public abstract DisiWrapper Top { get; }
    /// <summary>
    /// Return the 2nd least value in this heap, or null if the heap contains less than 2 values.
    /// </summary>
    public abstract DisiWrapper Top2 { get; }
    /// <summary>
    /// The document of <see cref="Top2"/>, or <see cref="DocIdSetIterator.NoMoreDocs"/> if there is none.
    /// </summary>
    internal abstract int Top2Doc { get; }
    /// <summary>
    /// Get the list of scorers which are on the current doc.
    /// </summary>
    public abstract DisiWrapper GetTopList();
    /// <summary>
    /// Add a <see cref="DisiWrapper"/> to this queue and return the top entry.
    /// </summary>
    public abstract DisiWrapper Add(DisiWrapper entry);
    /// <summary>
    /// Bulk add.
    /// </summary>
    public virtual void AddAll(DisiWrapper[] entries, int offset, int len)
    {
        for (int i = 0; i < len; ++i)
        {
            Add(entries[offset + i]);
        }
    }

    /// <summary>
    /// Remove the top entry and return it.
    /// </summary>
    public abstract DisiWrapper Pop();
    /// <summary>
    /// Rebalance this heap and return the top entry.
    /// </summary>
    public abstract DisiWrapper UpdateTop();
    /// <summary>
    /// Replace the top entry with the given entry, rebalance the heap, and return the new top entry.
    /// </summary>
    internal abstract DisiWrapper UpdateTop(DisiWrapper topReplacement);
    /// <summary>
    /// Clear the heap.
    /// </summary>
    public abstract void Clear();
    public abstract IEnumerator<DisiWrapper> GetEnumerator();

    IEnumerator IEnumerable.GetEnumerator()
    {
        return GetEnumerator();
    }
}
