using J2N;
using Lucene.Search;

namespace Lucene.Util;

public class BitDocIdSet : DocIdSet
{
    private static readonly long BASE_RAM_BYTES_USED = RamUsageEstimator.ShallowSizeOfInstance(typeof(BitDocIdSet));
    private readonly Lucene.Util.BitSet set;
    private readonly long cost;
    /// <summary>
    /// Wrap the given {@link BitSet} as a {@link DocIdSet}. The provided {@link BitSet} must not be
    /// modified afterwards.
    /// </summary>
    public BitDocIdSet(Lucene.Util.BitSet set, long cost)
    {
        if (cost < 0)
        {
            throw new ArgumentException("cost must be >= 0, got " + cost);
        }

        this.set = set;
        this.cost = cost;
    }

    /// <summary>
    /// Same as {@link #BitDocIdSet(BitSet, long)} but uses the set's {@link
    /// BitSet#approximateCardinality() approximate cardinality} as a cost.
    /// </summary>
    public BitDocIdSet(Lucene.Util.BitSet set) : this(set, set.ApproximateCardinality())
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
