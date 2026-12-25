using Lucene.Index;
using Lucene.Search;
using Lucene.Util;

namespace Lucene.Documents;

/// <summary>
/// <para>
/// Constant-score supplier that uses a <see cref="DocValuesSkipper"/> to approximate the document interval
/// matching a numeric or ordinal range when the leaf's primary <see cref="SortField"/> aligns with that
/// field.
/// </para>
/// <para>
/// The skipper yields coarse min/max doc IDs that contain all matching documents. When the
/// skipper interval at a boundary is not exact for the query range, <c>NextDoc</c> scans forward
/// from that doc to the first document whose value satisfies the appropriate comparison, producing a
/// tight <c>DocIdSetIterator.Range</c> iterator.
/// </para>
/// </summary>
internal abstract class SortedSkipperScorerSupplier : ScorerSupplier
{
    private readonly DocValuesSkipper skipper;
    private readonly SortField sortField;
    private readonly ScoreMode scoreMode;
    private readonly float score;
    private int skipperMinDocId = -1, skipperMaxDocId = -1;
    private bool skipperMinDocIdExact = false, skipperMaxDocIdExact = false;
    /// <param name="skipper">skipper for the doc values range field (same field as <c>sortField</c>)</param>
    /// <param name="sortField">leaf primary sort; <c>SortField.Reverse</c> controls how range endpoints
    ///     map to ordinal or value predicates</param>
    /// <param name="score">constant score assigned to hits</param>
    /// <param name="scoreMode">scoring mode passed to <see cref="RangeBulkScorer"/></param>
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
    protected abstract long LowerValue { get; }
    /// <summary>
    /// Upper bound of the query range in the same coordinate space as the skipper values.
    /// </summary>
    protected abstract long UpperValue { get; }
    /// <summary>
    /// Advance doc values from <c>startDocID</c> and return the first document whose value makes
    /// <c>predicate</c> true, or <c>DocIdSetIterator.NoMoreDocs</c> if there is none. Used to
    /// refine skipper-derived boundaries when the interval min/max is not exact for the range.
    /// </summary>
    /// <param name="startDocID">first doc ID to examine (inclusive)</param>
    /// <param name="predicate">tests the per-document value (ordinal or numeric) at the current doc</param>
    protected abstract int NextDoc(int startDocID, Func<long, bool> predicate);
    public override Scorer Get(long leadCost)
    {
        DocIdRange range = Range();
        DocIdSetIterator iterator = range.MinDocID == range.MaxDocID ? DocIdSetIterator.Empty() : DocIdSetIterator.Range(range.MinDocID, range.MaxDocID);
        return new ConstantScoreScorer(score, scoreMode, iterator);
    }

    public override BulkScorer GetBulkScorer()
    {
        DocIdRange range = Range();
        if (range.MinDocID == range.MaxDocID)
        {
            return EmptyBulkScorer();
        }

        DocIdSetIterator iterator = DocIdSetIterator.Range(range.MinDocID, range.MaxDocID);
        return new RangeBulkScorer(iterator, score, range.MinDocID, range.MaxDocID);
    }

    public override long Cost
    {
        get
        {
            if (skipperMinDocId == -1)
            {
                ComputeSkipperDocIds();
            }

            if (skipperMaxDocIdExact)
            {
                return skipperMaxDocId - skipperMinDocId;
            }

            return skipperMaxDocId - skipperMinDocId + skipper.GetDocCount(0);
        }
    }

    private DocIdRange Range()
    {
        if (skipperMinDocId == -1)
        {
            ComputeSkipperDocIds();
        }

        long minOrd = LowerValue;
        long maxOrd = UpperValue;
        int minDocID;
        int maxDocID;
        if (sortField.Reverse)
        {
            minDocID = skipperMinDocIdExact ? skipperMinDocId : NextDoc(skipperMinDocId, (l) => l <= maxOrd);
            maxDocID = skipperMaxDocIdExact ? skipperMaxDocId : NextDoc(skipperMaxDocId, (l) => l < minOrd);
        }
        else
        {
            minDocID = skipperMinDocIdExact ? skipperMinDocId : NextDoc(skipperMinDocId, (l) => l >= minOrd);
            maxDocID = skipperMaxDocIdExact ? skipperMaxDocId : NextDoc(skipperMaxDocId, (l) => l > maxOrd);
        }

        return new DocIdRange(minDocID, maxDocID);
    }

    private void ComputeSkipperDocIds()
    {
        long minOrd = LowerValue;
        long maxOrd = UpperValue;
        if (minOrd > maxOrd || minOrd > skipper.MaxValue || maxOrd < skipper.MinValue)
        {
            skipperMinDocId = skipperMaxDocId = DocIdSetIterator.NoMoreDocs;
            skipperMinDocIdExact = skipperMaxDocIdExact = true;
            return;
        }

        if (skipper.MinValue >= minOrd && skipper.MaxValue <= maxOrd)
        {
            skipperMinDocId = 0;
            skipperMaxDocId = skipper.DocCount;
            skipperMinDocIdExact = skipperMaxDocIdExact = true;
            return;
        }

        if (sortField.Reverse)
        {
            if (skipper.MaxValue <= maxOrd)
            {
                skipperMinDocId = 0;
                skipperMinDocIdExact = true;
            }
            else
            {
                skipper.Advance(long.MinValue, maxOrd);
                skipperMinDocId = skipper.GetMinDocID(0);
                skipperMinDocIdExact = skipper.GetMaxValue(0) == maxOrd;
            }

            if (skipper.MinValue >= minOrd)
            {
                skipperMaxDocId = skipper.DocCount;
                skipperMaxDocIdExact = true;
            }
            else
            {
                skipper.Advance(long.MinValue, minOrd - 1);
                skipperMaxDocId = skipper.GetMinDocID(0);
                skipperMaxDocIdExact = skipper.GetMaxValue(0) < minOrd;
            }
        }
        else
        {
            if (skipper.MinValue >= minOrd)
            {
                skipperMinDocId = 0;
                skipperMinDocIdExact = true;
            }
            else
            {
                skipper.Advance(minOrd, long.MaxValue);
                skipperMinDocId = skipper.GetMinDocID(0);
                skipperMinDocIdExact = skipper.GetMinValue(0) == minOrd;
            }

            if (skipper.MaxValue <= maxOrd)
            {
                skipperMaxDocId = skipper.DocCount;
                skipperMaxDocIdExact = true;
            }
            else
            {
                skipper.Advance(maxOrd + 1, long.MaxValue);
                skipperMaxDocId = skipper.GetMinDocID(0);
                skipperMaxDocIdExact = skipper.GetMinValue(0) > maxOrd;
            }
        }
    }

    record DocIdRange(int MinDocID, int MaxDocID)
    {
    }

    private static BulkScorer EmptyBulkScorer()
    {
        return new AnonymousBulkScorer();
    }

    private sealed class AnonymousBulkScorer : BulkScorer
    {
        public override int Score(ILeafCollector collector, IBits acceptDocs, int min, int max)
        {
            return DocIdSetIterator.NoMoreDocs;
        }

        public override long Cost => 0;
    }
}
