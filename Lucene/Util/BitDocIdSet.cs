using Lucene.Search;

namespace Lucene.Util;

/// <summary>
/// Implementation of the <see cref="DocIdSet"/> interface on top of a <see cref="BitSet"/>.
/// </summary>
/// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
public class BitDocIdSet : DocIdSet
{
    private static readonly long BASE_RAM_BYTES_USED = RamUsageEstimator.ShallowSizeOfInstance(typeof(BitDocIdSet));
    private readonly BitSet set;
    private readonly long cost;
    /// <summary>
    /// Wrap the given <see cref="BitSet"/> as a <see cref="DocIdSet"/>. The provided <see cref="BitSet"/> must not be
    /// modified afterwards.
    /// </summary>
    public BitDocIdSet(BitSet set, long cost)
    {
        if (cost < 0)
        {
            throw new ArgumentException("cost must be >= 0, got " + cost);
        }

        this.set = set;
        this.cost = cost;
    }

    /// <summary>
    /// Same as <see cref="BitDocIdSet"/> but uses the set's <see cref="BitSet.ApproximateCardinality()">approximate cardinality</see> as a cost.
    /// </summary>
    public BitDocIdSet(BitSet set) : this(set, set.ApproximateCardinality())
    {
    }

    public override DocIdSetIterator GetEnumerator()
    {
        return new BitSetIterator(set, cost);
    }

    public override long RamBytesUsed()
    {
        return BASE_RAM_BYTES_USED + set.RamBytesUsed();
    }

    public override string ToString()
    {
        return GetType().GetSimpleName() + "(set=" + set + ",cost=" + cost + ")";
    }
}
