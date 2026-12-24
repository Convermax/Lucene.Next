using Lucene.Search;

namespace Lucene.Util;

/// <summary>
/// A <see cref="DocIdSetIterator"/> like <see cref="BitSetIterator"/> but has a doc base in order to avoid
/// storing previous 0s.
/// </summary>
public class DocBaseBitSetIterator : AbstractDocIdSetIterator
{
    private readonly FixedBitSet bits;
    private readonly int length;
    private readonly long cost;
    private readonly int docBase;
    public DocBaseBitSetIterator(FixedBitSet bits, long cost, int docBase)
    {
        if (cost < 0)
        {
            throw new ArgumentException("cost must be >= 0, got " + cost);
        }

        if ((docBase & 63) != 0)
        {
            throw new ArgumentException("docBase need to be a multiple of 64, got " + docBase);
        }

        this.bits = bits;
        this.length = bits.Length() + docBase;
        this.cost = cost;
        this.docBase = docBase;
    }

    /// <summary>
    /// Get the <see cref="FixedBitSet"/>. A docId will exist in this <see cref="DocIdSetIterator"/> if the bitset
    /// contains the (docId - <see cref="GetDocBase"/>)
    /// </summary>
    /// <returns>the offset docId bitset</returns>
    public virtual FixedBitSet GetBitSet()
    {
        return bits;
    }

    /// <summary>
    /// Get the docBase. It is guaranteed that docBase is a multiple of 64.
    /// </summary>
    /// <returns>the docBase</returns>
    public virtual int GetDocBase()
    {
        return docBase;
    }

    public override int NextDoc()
    {
        return Advance(doc + 1);
    }

    public override int Advance(int target)
    {
        if (target >= length)
        {
            return doc = NO_MORE_DOCS;
        }

        int next = bits.NextSetBit(Math.Max(0, target - docBase));
        if (next == NO_MORE_DOCS)
        {
            return doc = NO_MORE_DOCS;
        }
        else
        {
            return doc = next + docBase;
        }
    }

    public override long Cost()
    {
        return cost;
    }

    public override void IntoBitSet(int upTo, FixedBitSet bitSet, int offset)
    {
        int actualUpto = Math.Min(upTo, length);
        // The destination bit set may be shorter than this bit set. This is only legal if all bits
        // beyond offset + bitSet.length() are clear. If not, the below call to `super.intoBitSet` will
        // throw an exception.
        actualUpto = MathUtil.UnsignedMin(actualUpto, offset + bitSet.Length());
        if (actualUpto > doc)
        {
            FixedBitSet.OrRange(bits, doc - docBase, bitSet, doc - offset, actualUpto - doc);
            // set the current doc
            Advance(actualUpto);
        }

        base.IntoBitSet(upTo, bitSet, offset);
    }
}
