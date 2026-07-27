using Lucene.Index;
using Lucene.Util;
using J2N;
using J2N.IO;
using J2N.Collections;
using J2N.Numerics;
using J2N.Text;
using J2N.Threading.Atomic;
using J2N.Threading;
using System;
using System.Collections.Generic;
using System.Numerics;
using System.Net;
using System.Collections.ObjectModel;
using System.Collections.Concurrent;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Diagnostics;
using Xunit;
using Xunit.Abstractions;

namespace Lucene.Search;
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
        YES,
        /// <summary>
        /// All documents in the block with a value match
        /// </summary>
        YES_IF_PRESENT,
        /// <summary>
        /// Some of the documents in the block match
        /// </summary>
        MAYBE
    }

    private readonly DocValuesSkipper skipper;
    private readonly long minValue;
    private readonly long maxValue;
    private Match match = Match.MAYBE;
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
        if (target <= skipper.MaxDocID(0))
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
        int nextDoc = Math.Max(target, skipper.MinDocID(0));
        if (nextDoc == DocIdSetIterator.NO_MORE_DOCS)
        {
            this.match = Match.MAYBE;
        }
        else
        {
            this.match = ClassifyBlock();
        }

        return doc = nextDoc;
    }

    private Match ClassifyBlock()
    {
        if (skipper.MinValue(0) >= minValue && skipper.MaxValue(0) <= maxValue)
        {
            if (skipper.MaxDocID(0) - skipper.MinDocID(0) == skipper.DocCount(0) - 1)
            {
                return Match.YES;
            }

            return Match.YES_IF_PRESENT;
        }

        return Match.MAYBE;
    }

    /// <summary>
    /// Returns the match state of the current positioned block
    /// 
    /// <p>Should only be called when the iterator is positioned
    /// </summary>
    public virtual Match GetMatch()
    {
        return match;
    }

    public override long Cost()
    {
        return DocIdSetIterator.NO_MORE_DOCS;
    }

    /// <summary>
    /// Returns the exclusive end of the current skip block (the actual block boundary from the
    /// skipper), regardless of match state. Unlike {@link #docIDRunEnd()} which returns {@code doc+1}
    /// for MAYBE blocks, this always returns the full block boundary so callers can bulk-evaluate the
    /// entire block at once.
    /// </summary>
    public virtual int BlockEnd()
    {
        return skipper.MaxDocID(0) + 1;
    }

    public override int DocIDRunEnd()
    {
        if (match != Match.YES)
        {
            return doc + 1;
        }

        int maxDoc = skipper.MaxDocID(0);
        int nextLevel = 1;
        while (nextLevel < skipper.NumLevels() && skipper.MinValue(nextLevel) >= minValue && skipper.MaxValue(nextLevel) <= maxValue && skipper.MaxDocID(nextLevel) - skipper.MinDocID(nextLevel) == skipper.DocCount(nextLevel) - 1)
        {
            maxDoc = skipper.MaxDocID(nextLevel);
            nextLevel++;
        }

        return maxDoc + 1;
    }

    public override void IntoBitSet(int upTo, FixedBitSet bitSet, int offset)
    {
        while (doc < upTo)
        {
            int end = Math.Min(upTo, DocIDRunEnd());
            bitSet.Set(doc - offset, end - offset);
            Advance(end);
        }
    }
}