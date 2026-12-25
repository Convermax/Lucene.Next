using Lucene.Codecs.Lucene104;

namespace Lucene.Search;

/// <summary>
/// <see cref="DocIdSetIterator"/> that skips non-competitive docs thanks to the indexed impacts. Call
/// <c>SetMinCompetitiveScore(float)</c> in order to give this iterator the ability to skip
/// low-scoring documents.
/// </summary>
/// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
public sealed class ImpactsDISI : FilterDocIdSetIterator
{
    private readonly MaxScoreCache maxScoreCache;
    // The same as in, if they are the usual postings and not those of a phrase
    private readonly Lucene104PostingsReader.BlockPostingsEnum postings;
    private float minCompetitiveScore = 0;
    private int upTo = DocIdSetIterator.NoMoreDocs;
    private float maxScore = float.MaxValue;
    /// <summary>
    /// Sole constructor.
    /// </summary>
    /// <param name="in">the iterator, typically an ImpactsEnum</param>
    /// <param name="maxScoreCache">the cache of maximum scores, typically computed from the same ImpactsEnum</param>
    public ImpactsDISI(DocIdSetIterator @in, MaxScoreCache maxScoreCache) : base(@in)
    {
        this.maxScoreCache = maxScoreCache;
        postings = @in as Lucene104PostingsReader.BlockPostingsEnum;
    }

    /// <summary>
    /// Get the <see cref="MaxScoreCache"/>.
    /// </summary>
    public MaxScoreCache MaxScoreCache => maxScoreCache;

    /// <summary>
    /// Set the minimum competitive score.
    /// </summary>
    /// <remarks>See <c>Scorer.SetMinCompetitiveScore(float)</c></remarks>
    public void SetMinCompetitiveScore(float minCompetitiveScore)
    {
        if (Asserts.Enabled && !(minCompetitiveScore >= this.minCompetitiveScore))
            throw new InvalidOperationException("minCompetitiveScore>=this.minCompetitiveScore");
        if (minCompetitiveScore > this.minCompetitiveScore)
        {
            this.minCompetitiveScore = minCompetitiveScore;
            // force upTo and maxScore to be recomputed so that we will skip documents
            // if the current block of documents is not competitive - only if the min
            // competitive score actually increased
            upTo = -1;
        }
    }

    private int AdvanceTarget(int target)
    {
        if (target <= upTo)
        {
            // we are still in the current block, which is considered competitive
            // according to impacts, no skipping
            return target;
        }

        upTo = maxScoreCache.AdvanceShallow(target);
        maxScore = maxScoreCache.GetMaxScoreForLevelZero();
        while (true)
        {
            if (Asserts.Enabled && !(upTo >= target))
                throw new InvalidOperationException("upTo>=target");
            if (maxScore >= minCompetitiveScore)
            {
                return target;
            }

            if (upTo == NoMoreDocs)
            {
                return NoMoreDocs;
            }

            int skipUpTo = maxScoreCache.GetSkipUpTo(minCompetitiveScore);
            if (skipUpTo == -1)
            {
                // no further skipping
                target = upTo + 1;
            }
            else if (skipUpTo == NoMoreDocs)
            {
                return NoMoreDocs;
            }
            else
            {
                target = skipUpTo + 1;
            }

            upTo = maxScoreCache.AdvanceShallow(target);
            maxScore = maxScoreCache.GetMaxScoreForLevelZero();
        }
    }

    /// <summary>
    /// If current doc is not competitive, move to a competitive one.
    /// </summary>
    internal void EnsureCompetitive()
    {
        int doc = DocID;
        int advanceTarget = AdvanceTarget(doc);
        if (advanceTarget != doc)
        {
            @in.Advance(advanceTarget);
        }
    }

    public override int Advance(int target)
    {
        return @in.Advance(AdvanceTarget(target));
    }

    public override int NextDoc()
    {
        // HotSpot remembers at each call which class it was, .NET is asked directly.
        if (postings != null && postings.DocID < upTo)
        {
            return postings.NextDoc();
        }

        DocIdSetIterator @in = this.@in;
        if (@in.DocID < upTo)
        {
            return @in.NextDoc();
        }

        return Advance(@in.DocID + 1);
    }
}
