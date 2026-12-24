using Lucene.Index;
using Lucene.Util;

namespace Lucene.Search;

/// <summary>
/// <para>
/// A <c>Collector</c> implementation that collects the top-scoring hits, returning them as a <see cref="TopDocs"/>. This is used by <see cref="IndexSearcher"/> to implement <see cref="TopDocs"/>-based search. Hits
/// are sorted by score descending and then (when the scores are tied) docID ascending. When you
/// create an instance of this collector you should know in advance whether documents are going to be
/// collected in doc Id order or not.
/// </para>
/// <para>
/// <b>NOTE</b>: The values <c>float.NaN</c> and <c>float.NEGATIVE_INFINITY</c> are not valid
/// scores. This collector will not properly collect hits with such scores.
/// </para>
/// </summary>
public class TopScoreDocCollector : TopDocsCollector<ScoreDoc>, IDocCollectorBase
{
    private readonly ScoreDoc after;
    private readonly TernaryLongHeap heap;
    internal readonly int totalHitsThreshold;
    internal readonly MaxScoreAccumulator minScoreAcc;
    // prevents instantiation
    internal TopScoreDocCollector(int numHits, ScoreDoc after, int totalHitsThreshold, MaxScoreAccumulator minScoreAcc) : base(null)
    {
        this.heap = new TernaryLongHeap(numHits, DocScoreEncoder.LEAST_COMPETITIVE_CODE);
        this.after = after;
        this.totalHitsThreshold = totalHitsThreshold;
        this.minScoreAcc = minScoreAcc;
    }

    protected override TopDocs NewTopDocs(ScoreDoc[] results, int start)
    {
        return results == null ? new TopDocs(new TotalHits(totalHits, totalHitsRelation), new ScoreDoc[0]) : new TopDocs(new TotalHits(totalHits, totalHitsRelation), results);
    }

    public override ScoreMode ScoreMode()
    {
        return totalHitsThreshold == int.MaxValue ? Lucene.Search.ScoreMode.COMPLETE : Search.ScoreMode.TOP_SCORES;
    }

    public override LeafCollector GetLeafCollector(LeafReaderContext context)
    {
        int docBase = context.docBase;
        ScoreDoc after = this.after;
        float afterScore;
        int afterDoc;
        if (after == null)
        {
            afterScore = float.PositiveInfinity;
            afterDoc = DocIdSetIterator.NO_MORE_DOCS;
        }
        else
        {
            afterScore = after.score;
            afterDoc = after.doc - context.docBase;
        }

        return new AnonymousLeafCollector(this, afterScore, afterDoc, docBase);
    }

    private sealed class AnonymousLeafCollector : LeafCollector
    {
        private Scorable scorer;
        private long topCode;
        private float topScore;
        private float minCompetitiveScore;
        public void SetScorer(Scorable scorer)
        {
            this.scorer = scorer;
            if (this.pclass.minScoreAcc == null)
            {
                UpdateMinCompetitiveScore(scorer);
            }
            else
            {
                UpdateGlobalMinCompetitiveScore(scorer);
            }
        }

        public void Collect(int doc)
        {
            float score = scorer.Score();
            int hitCountSoFar = ++this.pclass.totalHits;
            if (this.pclass.minScoreAcc != null && (hitCountSoFar & this.pclass.minScoreAcc.modInterval) == 0)
            {
                UpdateGlobalMinCompetitiveScore(scorer);
            }

            if (this.pclass.after != null && (score > afterScore || (score == afterScore && doc <= afterDoc)))
            {
                // hit was collected on a previous page
                if (this.pclass.totalHitsRelation == TotalHits.Relation.EQUAL_TO)
                {
                    // we just reached totalHitsThreshold, we can start setting the min
                    // competitive score now
                    UpdateMinCompetitiveScore(scorer);
                }

                return;
            }

            if (score <= topScore)
            {
                // Note: for queries that match lots of hits, this is the common case: most hits are not
                // competitive.
                if (hitCountSoFar == this.pclass.totalHitsThreshold + 1)
                {
                    // we just exceeded totalHitsThreshold, we can start setting the min
                    // competitive score now
                    UpdateMinCompetitiveScore(scorer);
                } // Since docs are returned in-order (i.e., increasing doc Id), a document
                  // with equal score to pqTop.score cannot compete since HitQueue favors
                  // documents with lower doc Ids. Therefore reject those docs too.
            }
            else
            {
                CollectCompetitiveHit(doc, score);
            }
        }

        private void CollectCompetitiveHit(int doc, float score)
        {
            long code = DocScoreEncoder.Encode(doc + docBase, score);
            topCode = this.pclass.heap.UpdateTop(code);
            topScore = DocScoreEncoder.ToScore(topCode);
            UpdateMinCompetitiveScore(scorer);
        }

        private void UpdateGlobalMinCompetitiveScore(Scorable scorer)
        {
            if (Asserts.Enabled && !(this.pclass.minScoreAcc != null))
                throw new InvalidOperationException("minScoreAcc!=null");
            long maxMinScore = this.pclass.minScoreAcc.GetRaw();
            if (maxMinScore != long.MinValue)
            {
                // since we tie-break on doc id and collect in doc id order we can require
                // the next float if the global minimum score is set on a document id that is
                // smaller than the ids in the current leaf
                float score = DocScoreEncoder.ToScore(maxMinScore);
                score = docBase >= DocScoreEncoder.DocId(maxMinScore) ? MathUtils.NextUp(score) : score;
                if (score > minCompetitiveScore)
                {
                    scorer.SetMinCompetitiveScore(score);
                    minCompetitiveScore = score;
                    this.pclass.totalHitsRelation = TotalHits.Relation.GREATER_THAN_OR_EQUAL_TO;
                }
            }
        }

        private void UpdateMinCompetitiveScore(Scorable scorer)
        {
            if (this.pclass.totalHits > this.pclass.totalHitsThreshold)
            {
                // since we tie-break on doc id and collect in doc id order, we can require the next float
                // pqTop is never null since TopScoreDocCollector fills the priority queue with sentinel
                // values if the top element is a sentinel value, its score will be -Infty and the below
                // logic is still valid
                float localMinScore = MathUtils.NextUp(topScore);
                if (localMinScore > minCompetitiveScore)
                {
                    scorer.SetMinCompetitiveScore(localMinScore);
                    this.pclass.totalHitsRelation = TotalHits.Relation.GREATER_THAN_OR_EQUAL_TO;
                    minCompetitiveScore = localMinScore;
                    if (this.pclass.minScoreAcc != null)
                    {
                        this.pclass.// we don't use the next float but we register the document id so that other leaves or
                        // leaf partitions can require it if they are after the current maximum
                        minScoreAcc.Accumulate(topCode);
                    }
                }
            }
        }

        private readonly TopScoreDocCollector pclass;
        private readonly float afterScore;
        private readonly int afterDoc;
        private readonly int docBase;
        public AnonymousLeafCollector(TopScoreDocCollector pclass, float afterScore, int afterDoc, int docBase)
        {
            this.pclass = pclass;
            topCode = this.pclass.heap.Top();
            topScore = DocScoreEncoder.ToScore(topCode);
            this.afterScore = afterScore;
            this.afterDoc = afterDoc;
            this.docBase = docBase;
        }
    }

    protected override int TopDocsSize()
    {
        int cnt = 0;
        for (int i = 1; i <= heap.Size(); i++)
        {
            if (heap[i] != DocScoreEncoder.LEAST_COMPETITIVE_CODE)
            {
                cnt++;
            }
        }

        return cnt;
    }

    protected override void PopulateResults(ScoreDoc[] results, int howMany)
    {
        for (int i = howMany - 1; i >= 0; i--)
        {
            long encode = heap.Pop();
            results[i] = new ScoreDoc(DocScoreEncoder.DocId(encode), DocScoreEncoder.ToScore(encode));
        }
    }

    protected override void PruneLeastCompetitiveHitsTo(int keep)
    {
        for (int i = heap.Size() - keep; i > 0; i--)
        {
            heap.Pop();
        }
    }
}
