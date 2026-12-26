using Lucene.Search;
using Lucene.Util;

namespace Lucene.Documents;

/// <summary>
/// <para>
/// A <see cref="BulkScorer"/> that restricts collection to the half-open doc ID interval <c>[minDocID, maxDocID)</c>.
/// </para>
/// <para>
/// Typical use is a constant-score query backed by <c>DocIdSetIterator.Range</c>, where
/// collecting the whole interval in one or few <c>collectRange</c> calls is cheaper than per-doc
/// <c>LeafCollector.Collect</c>.
/// </para>
/// </summary>
internal sealed class RangeBulkScorer : BulkScorer
{
    private readonly int minDocID;
    private readonly int maxDocID;
    private readonly Scorable scorer;
    private readonly DocIdSetIterator iterator;
    /// <summary>
    /// Creates a bulk scorer that collects only within <c>[minDocID, maxDocID)</c>.
    /// </summary>
    public RangeBulkScorer(DocIdSetIterator iterator, float score, int minDocID, int maxDocID)
    {
        if (minDocID >= maxDocID)
        {
            throw new ArgumentException("minDocID must be less than maxDocID");
        }

        this.minDocID = minDocID;
        this.maxDocID = maxDocID;
        this.iterator = Objects.RequireNonNull(iterator);
        this.scorer = new AnonymousScorable(score);
    }

    private sealed class AnonymousScorable : Scorable
    {
        public override float Score()
        {
            return score;
        }

        private readonly float score;
        public AnonymousScorable(float score)
        {
            this.score = score;
        }
    }

    public override int Score(ILeafCollector collector, IBits acceptDocs, int min, int max)
    {
        collector.SetScorer(scorer);
        DocIdSetIterator competitiveIterator = collector.GetCompetitiveIterator();
        if (competitiveIterator != null)
        {
            if (competitiveIterator.DocID > min)
            {
                min = competitiveIterator.DocID;
                // The competitive iterator may not match any docs in the range.
                min = Math.Min(min, max);
            }
        }

        if (max <= minDocID)
        {
            iterator.Advance(minDocID);
        }
        else if (min >= maxDocID)
        {
            iterator.Advance(maxDocID);
        }
        else
        {
            int filteredMin = Math.Max(min, minDocID);
            int filteredMax = Math.Min(max, maxDocID);
            iterator.Advance(filteredMin);
            IEndingCollector ending = IEndingCollector.Ask(collector);
            if (acceptDocs == null)
            {
                if (filteredMin < filteredMax)
                {
                    collector.CollectRange(filteredMin, filteredMax);
                }
            }
            else
            {
                int rangeStart = -1;
                for (int doc = filteredMin; doc < filteredMax; doc++)
                {
                    if (acceptDocs[doc])
                    {
                        if (rangeStart < 0)
                        {
                            rangeStart = doc;
                        }
                    }
                    else if (rangeStart >= 0)
                    {
                        collector.CollectRange(rangeStart, doc);
                        rangeStart = -1;
                        if (ending != null && ending.HasEnded)
                        {
                            break;
                        }
                    }
                }

                if (rangeStart >= 0)
                {
                    collector.CollectRange(rangeStart, filteredMax);
                }
            }

            if (ending != null)
            {
                ending.CallerAsks = false;
                if (ending.HasEnded)
                {
                    return DocIdSetIterator.NoMoreDocs;
                }
            }

            iterator.Advance(filteredMax);
        }

        return iterator.DocID;
    }

    public override long Cost => maxDocID - minDocID;
}
