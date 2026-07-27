using Lucene.Index;
using Lucene.Search;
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

namespace Lucene.Document;
internal abstract class SortedSkipperScorerSupplier : ScorerSupplier
{
    private readonly DocValuesSkipper skipper;
    private readonly SortField sortField;
    private readonly ScoreMode scoreMode;
    private readonly float score;
    private int skipperMinDocId = -1, skipperMaxDocId = -1;
    private bool skipperMinDocIdExact = false, skipperMaxDocIdExact = false;
    /// <summary>
    /// </summary>
    /// <param name = "skipper">skipper for the doc values range field (same field as {@code sortField})</param>
    /// <param name = "sortField">leaf primary sort; {@link SortField#getReverse()} controls how range endpoints
    ///     map to ordinal or value predicates</param>
    /// <param name = "score">constant score assigned to hits</param>
    /// <param name = "scoreMode">scoring mode passed to {@link RangeBulkScorer}</param>
    internal SortedSkipperScorerSupplier(DocValuesSkipper skipper, SortField sortField, float score, ScoreMode scoreMode)
    {
        this.scoreMode = scoreMode;
        this.score = score;
        this.skipper = skipper;
        this.sortField = sortField;
    }

    /// <summary>
    /// Lower bound of the query range in the same coordinate space as the skipper values.
    /// </summary>
    protected abstract long GetLowerValue();
    /// <summary>
    /// Upper bound of the query range in the same coordinate space as the skipper values.
    /// </summary>
    protected abstract long GetUpperValue();
    /// <summary>
    /// Advance doc values from {@code startDocID} and return the first document whose value makes
    /// {@code predicate} true, or {@link DocIdSetIterator#NO_MORE_DOCS} if there is none. Used to
    /// refine skipper-derived boundaries when the interval min/max is not exact for the range.
    /// </summary>
    /// <param name = "startDocID">first doc ID to examine (inclusive)</param>
    /// <param name = "predicate">tests the per-document value (ordinal or numeric) at the current doc</param>
    protected abstract int NextDoc(int startDocID, LongPredicate predicate);
    public override Scorer Get(long leadCost)
    {
        DocIdRange range = Range();
        DocIdSetIterator iterator = range.minDocID == range.maxDocID ? DocIdSetIterator.Empty() : DocIdSetIterator.Range(range.minDocID, range.maxDocID);
        return new ConstantScoreScorer(score, scoreMode, iterator);
    }

    public override BulkScorer BulkScorer()
    {
        DocIdRange range = Range();
        if (range.minDocID == range.maxDocID)
        {
            return EmptyBulkScorer();
        }

        DocIdSetIterator iterator = DocIdSetIterator.Range(range.minDocID, range.maxDocID);
        return new RangeBulkScorer(iterator, score, range.minDocID, range.maxDocID);
    }

    public override long Cost()
    {
        if (skipperMinDocId == -1)
        {
            try
            {
                // Similar to PointValues, IOExceptions needs to be caught and rethrown as
                // UncheckedIOException
                ComputeSkipperDocIds();
            }
            catch (System.IO.IOException e)
            {
                throw new System.IO.IOException(nameof(IOException), e);
            }
        }

        if (skipperMaxDocIdExact)
        {
            return skipperMaxDocId - skipperMinDocId;
        }

        return skipperMaxDocId - skipperMinDocId + skipper.DocCount(0);
    }

    private DocIdRange Range()
    {
        if (skipperMinDocId == -1)
        {
            ComputeSkipperDocIds();
        }

        long minOrd = GetLowerValue();
        long maxOrd = GetUpperValue();
        int minDocID;
        int maxDocID;
        if (sortField.GetReverse())
        {
            minDocID = skipperMinDocIdExact ? skipperMinDocId : NextDoc(skipperMinDocId, ((l) => l <= maxOrd));
            maxDocID = skipperMaxDocIdExact ? skipperMaxDocId : NextDoc(skipperMaxDocId, ((l) => l < minOrd));
        }
        else
        {
            minDocID = skipperMinDocIdExact ? skipperMinDocId : NextDoc(skipperMinDocId, ((l) => l >= minOrd));
            maxDocID = skipperMaxDocIdExact ? skipperMaxDocId : NextDoc(skipperMaxDocId, ((l) => l > maxOrd));
        }

        return new DocIdRange(minDocID, maxDocID);
    }

    private void ComputeSkipperDocIds()
    {
        long minOrd = GetLowerValue();
        long maxOrd = GetUpperValue();
        if (minOrd > maxOrd || minOrd > skipper.MaxValue() || maxOrd < skipper.MinValue())
        {
            skipperMinDocId = skipperMaxDocId = DocIdSetIterator.NO_MORE_DOCS;
            skipperMinDocIdExact = skipperMaxDocIdExact = true;
            return;
        }

        if (skipper.MinValue() >= minOrd && skipper.MaxValue() <= maxOrd)
        {
            skipperMinDocId = 0;
            skipperMaxDocId = skipper.DocCount();
            skipperMinDocIdExact = skipperMaxDocIdExact = true;
            return;
        }

        if (sortField.GetReverse())
        {
            if (skipper.MaxValue() <= maxOrd)
            {
                skipperMinDocId = 0;
                skipperMinDocIdExact = true;
            }
            else
            {
                skipper.Advance(long.MinValue, maxOrd);
                skipperMinDocId = skipper.MinDocID(0);
                skipperMinDocIdExact = skipper.MaxValue(0) == maxOrd;
            }

            if (skipper.MinValue() >= minOrd)
            {
                skipperMaxDocId = skipper.DocCount();
                skipperMaxDocIdExact = true;
            }
            else
            {
                skipper.Advance(long.MinValue, minOrd - 1);
                skipperMaxDocId = skipper.MinDocID(0);
                skipperMaxDocIdExact = skipper.MaxValue(0) < minOrd;
            }
        }
        else
        {
            if (skipper.MinValue() >= minOrd)
            {
                skipperMinDocId = 0;
                skipperMinDocIdExact = true;
            }
            else
            {
                skipper.Advance(minOrd, long.MaxValue);
                skipperMinDocId = skipper.MinDocID(0);
                skipperMinDocIdExact = skipper.MinValue(0) == minOrd;
            }

            if (skipper.MaxValue() <= maxOrd)
            {
                skipperMaxDocId = skipper.DocCount();
                skipperMaxDocIdExact = true;
            }
            else
            {
                skipper.Advance(maxOrd + 1, long.MaxValue);
                skipperMaxDocId = skipper.MinDocID(0);
                skipperMaxDocIdExact = skipper.MinValue(0) > maxOrd;
            }
        }
    }

    record DocIdRange(int minDocID, int maxDocID)
    {
    }

    private static BulkScorer EmptyBulkScorer()
    {
        return new AnonymousBulkScorer();
    }

    private sealed class AnonymousBulkScorer : BulkScorer
    {
        public override int Score(LeafCollector collector, Bits acceptDocs, int min, int max)
        {
            return DocIdSetIterator.NO_MORE_DOCS;
        }

        public override long Cost()
        {
            return 0;
        }
    }
}