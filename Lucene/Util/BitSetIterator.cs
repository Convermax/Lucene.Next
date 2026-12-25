using Lucene.Search;

namespace Lucene.Util;

/// <summary>
/// <para>
/// A <see cref="DocIdSetIterator"/> which iterates over set bits in a bit set.
/// </para>
/// <para>
/// The bit set should not be modified while iterating since <c>DocIDRunEnd</c> caches the end
/// of the current run across calls. In case of modifications, call <c>SetDocId(int)</c> to reset
/// it.
/// </para>
/// </summary>
/// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
public class BitSetIterator : AbstractDocIdSetIterator
{
    private static T GetBitSet<T>(DocIdSetIterator iterator, Type clazz)
        where T : BitSet
    {
        if (iterator is BitSetIterator bsi)
        {
            BitSet bits = bsi.bits;
            if (Asserts.Enabled && !(bits != null))
                throw new InvalidOperationException("bits!=null");
            if (clazz.IsInstance(bits))
            {
                return clazz.Cast<T>(bits);
            }
        }

        return null;
    }

    /// <summary>
    /// If the provided iterator wraps a <see cref="FixedBitSet"/>, returns it, otherwise returns null.
    /// </summary>
    public static FixedBitSet GetFixedBitSetOrNull(DocIdSetIterator iterator)
    {
        return GetBitSet<FixedBitSet>(iterator, typeof(FixedBitSet));
    }

    /// <summary>
    /// If the provided iterator wraps a <see cref="SparseFixedBitSet"/>, returns it, otherwise returns null.
    /// </summary>
    public static SparseFixedBitSet GetSparseFixedBitSetOrNull(DocIdSetIterator iterator)
    {
        return GetBitSet<SparseFixedBitSet>(iterator, typeof(SparseFixedBitSet));
    }

    // 16 DenseConjunctionBulkScorer windows, so callers using a prefix of a run don't scan it all
    internal static readonly int MaxRunEndScan = 1 << 16;

    private readonly BitSet bits;
    private readonly int length;
    private readonly long cost;
    private int runStart = -1, runEnd = -1;

    /// <summary>
    /// Sole constructor.
    /// </summary>
    public BitSetIterator(BitSet bits, long cost)
    {
        if (cost < 0)
        {
            throw new ArgumentException("cost must be >= 0, got " + cost);
        }

        this.bits = bits;
        this.length = bits.Length;
        this.cost = cost;
    }

    /// <summary>
    /// Return the wrapped <see cref="BitSet"/>.
    /// </summary>
    public virtual BitSet BitSet => bits;

    /// <summary>
    /// Set the current doc id that this iterator is on.
    /// </summary>
    public virtual void SetDocId(int docId)
    {
        this.doc = docId;
        runStart = runEnd = -1;
    }

    public override int NextDoc()
    {
        return Advance(doc + 1);
    }

    public override int Advance(int target)
    {
        if (target >= length)
        {
            return doc = NoMoreDocs;
        }

        return doc = bits.NextSetBit(target);
    }

    public override long Cost => cost;

    public override int DocIDRunEnd
    {
        get
        {
            if (Asserts.Enabled && !(doc != NoMoreDocs))
                throw new InvalidOperationException("doc!=NO_MORE_DOCS");
            // Called once per window by DenseConjunctionBulkScorer: resume from the known run end and
            // bound the scan, otherwise a long run is rescanned on every call, which is quadratic.
            if (doc < runStart || doc >= runEnd)
            {
                runStart = doc;
                runEnd = doc + 1;
            }

            int upTo = doc + Math.Min(length - doc, MaxRunEndScan);
            if (runEnd < upTo)
            {
                int end = bits.NextClearBit(runEnd, upTo);
                runEnd = end == NoMoreDocs ? upTo : end;
            }

            return runEnd;
        }
    }

    public override void IntoBitSet(int upTo, FixedBitSet bitSet, int offset)
    {
        if (upTo > doc && bits is FixedBitSet fixedBits)
        {
            int actualUpto = Math.Min(upTo, length);
            // The destination bit set may be shorter than this bit set. This is only legal if all bits
            // beyond offset + bitSet.length() are clear. If not, the below call to `super.intoBitSet`
            // will throw an exception.
            actualUpto = MathUtil.UnsignedMin(actualUpto, offset + bitSet.Length);
            FixedBitSet.OrRange(fixedBits, doc, bitSet, doc - offset, actualUpto - doc);
            // set the current doc
            Advance(actualUpto);
        }

        base.IntoBitSet(upTo, bitSet, offset);
    }
}
