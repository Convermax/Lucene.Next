using Lucene.Index;
using Lucene.Util;

namespace Lucene.Search;

/// <summary>
/// A DocIdSetIterator that returns all documents within DocValuesSkipper blocks that have minimum
/// and maximum values that fall within a specified range.
/// </summary>
public class SkipBlockRangeIterator : AbstractDocIdSetIterator
{
    /// <summary>
    /// The match state of the current positioned block
    /// </summary>
    public enum Match
    {
        /// <summary>
        /// All documents in the block match
        /// </summary>
        Yes,
        /// <summary>
        /// All documents in the block with a value match
        /// </summary>
        YesIfPresent,
        /// <summary>
        /// Some of the documents in the block match
        /// </summary>
        Maybe
    }

    private readonly DocValuesSkipper skipper;
    private readonly long minValue;
    private readonly long maxValue;
    private Match match = Match.Maybe;
    /// <summary>
    /// Creates a new SkipBlockRangeIterator
    /// </summary>
    /// <param name = "skipper">the DocValuesSkipper to use to check block bounds</param>
    /// <param name = "minValue">only return documents that lie within a block with a maximum value greater than
    ///     this</param>
    /// <param name = "maxValue">only return documents that lie within a block with a minimum value less than
    ///     this</param>
    public SkipBlockRangeIterator(DocValuesSkipper skipper, long minValue, long maxValue)
    {
        this.skipper = skipper;
        this.minValue = minValue;
        this.maxValue = maxValue;
    }

    public override int NextDoc()
    {
        return Advance(doc + 1);
    }

    public override int Advance(int target)
    {
        if (target <= skipper.GetMaxDocID(0))
        {
            // within current block
            if (doc > -1)
            {
                // already positioned, so we've checked bounds and know that we're in a matching block
                return doc = target;
            }
        }
        else
        {
            // Advance to target
            skipper.Advance(target);
        }

        // Find the next matching block (could be the current block)
        skipper.Advance(minValue, maxValue);
        int nextDoc = Math.Max(target, skipper.GetMinDocID(0));
        if (nextDoc == DocIdSetIterator.NoMoreDocs)
        {
            this.match = Match.Maybe;
        }
        else
        {
            this.match = ClassifyBlock();
        }

        return doc = nextDoc;
    }

    private Match ClassifyBlock()
    {
        if (skipper.GetMinValue(0) >= minValue && skipper.GetMaxValue(0) <= maxValue)
        {
            if (skipper.GetMaxDocID(0) - skipper.GetMinDocID(0) == skipper.GetDocCount(0) - 1)
            {
                return Match.Yes;
            }

            return Match.YesIfPresent;
        }

        return Match.Maybe;
    }

    /// <summary>
    /// <para>
    /// Returns the match state of the current positioned block
    /// </para>
    /// <para>
    /// Should only be called when the iterator is positioned
    /// </para>
    /// </summary>
    public virtual Match GetMatch()
    {
        return match;
    }

    public override long Cost => skipper.DocCount;

    /// <summary>
    /// Returns the exclusive end of the current skip block (the actual block boundary from the
    /// skipper), regardless of match state. <see cref="DocIDRunEnd"/> returns the same boundary for MAYBE
    /// and YesIfPresent blocks, but may extend beyond it for YES blocks.
    /// </summary>
    public virtual int BlockEnd => skipper.GetMaxDocID(0) + 1;

    public override int DocIDRunEnd
    {
        get
        {
            int maxDoc = skipper.GetMaxDocID(0);
            if (match == Match.Yes)
            {
                int nextLevel = 1;
                while (nextLevel < skipper.NumLevels && skipper.GetMinValue(nextLevel) >= minValue && skipper.GetMaxValue(nextLevel) <= maxValue && skipper.GetMaxDocID(nextLevel) - skipper.GetMinDocID(nextLevel) == skipper.GetDocCount(nextLevel) - 1)
                {
                    maxDoc = skipper.GetMaxDocID(nextLevel);
                    nextLevel++;
                }
            }

            return maxDoc + 1;
        }
    }

    public override void IntoBitSet(int upTo, FixedBitSet bitSet, int offset)
    {
        while (doc < upTo)
        {
            int end = Math.Min(upTo, DocIDRunEnd);
            bitSet.Set(doc - offset, end - offset);
            Advance(end);
        }
    }
}
