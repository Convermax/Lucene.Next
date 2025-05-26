using Org.Apache.Lucene.Index;
using static Org.Apache.Lucene.Search.MaxScoreAccumulator;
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

namespace Org.Apache.Lucene.Search;
public abstract class TopScoreDocCollector : TopDocsCollector<ScoreDoc>
{
    /// <summary>
    /// Scorable leaf collector
    /// </summary>
    public abstract class ScorerLeafCollector : LeafCollector
    {
        protected Scorable scorer;
        public virtual void SetScorer(Scorable scorer)
        {
            this.scorer = scorer;
        }

        public abstract void Collect(int doc);
    }

    internal class SimpleTopScoreDocCollector : TopScoreDocCollector
    {
        internal SimpleTopScoreDocCollector(int numHits, HitsThresholdChecker hitsThresholdChecker, MaxScoreAccumulator minScoreAcc) : base(numHits, hitsThresholdChecker, minScoreAcc)
        {
        }

        public override LeafCollector GetLeafCollector(LeafReaderContext context)
        {
            // reset the minimum competitive score
            docBase = context.docBase;
            minCompetitiveScore = 0F;
            return new AnonymousScorerLeafCollector(this);
        }

        private sealed class AnonymousScorerLeafCollector : ScorerLeafCollector
        {
            public override void SetScorer(Scorable scorer)
            {
                base.SetScorer(scorer);
                if (this.pclass.pclass.minScoreAcc == null)
                {
                    this.pclass.pclass.UpdateMinCompetitiveScore(scorer);
                }
                else
                {
                    this.pclass.pclass.UpdateGlobalMinCompetitiveScore(scorer);
                }
            }

            public override void Collect(int doc)
            {
                float score = scorer.Score();
                // This collector relies on the fact that scorers produce positive values:
                // NOTE: false for NaN
                if (!(score >= 0))
                    Debug.Fail("score>=0");
                this.pclass.pclass.totalHits++;
                this.pclass.pclass.hitsThresholdChecker.IncrementHitCount();
                if (this.pclass.pclass.minScoreAcc != null && (this.pclass.pclass.totalHits & this.pclass.pclass.minScoreAcc.modInterval) == 0)
                {
                    this.pclass.pclass.UpdateGlobalMinCompetitiveScore(scorer);
                }

                if (score <= this.pclass.pclass.pqTop.score)
                {
                    if (this.pclass.pclass.totalHitsRelation == TotalHits.Relation.EQUAL_TO)
                    {
                        this.pclass.pclass.// we just reached totalHitsThreshold, we can start setting the min
                        // competitive score now
                        UpdateMinCompetitiveScore(scorer);
                    }

                    // Since docs are returned in-order (i.e., increasing doc Id), a document
                    // with equal score to pqTop.score cannot compete since HitQueue favors
                    // documents with lower doc Ids. Therefore reject those docs too.
                    return;
                }

                this.pclass.pclass.pqTop.doc = doc + this.pclass.pclass.docBase;
                this.pclass.pclass.pqTop.score = score;
                this.pclass.pclass.pqTop = this.pclass.pclass.pq.UpdateTop();
                this.pclass.pclass.UpdateMinCompetitiveScore(scorer);
            }

            private readonly SimpleTopScoreDocCollector pclass;
            public AnonymousScorerLeafCollector(SimpleTopScoreDocCollector pclass)
            {
                this.pclass = pclass;
            }
        }
    }

    internal class PagingTopScoreDocCollector : TopScoreDocCollector
    {
        private readonly ScoreDoc after;
        private int collectedHits;
        internal PagingTopScoreDocCollector(int numHits, ScoreDoc after, HitsThresholdChecker hitsThresholdChecker, MaxScoreAccumulator minScoreAcc) : base(numHits, hitsThresholdChecker, minScoreAcc)
        {
            this.after = after;
            this.collectedHits = 0;
        }

        protected override int TopDocsSize()
        {
            return collectedHits < pq.Count() ? collectedHits : pq.Count();
        }

        protected override TopDocs NewTopDocs(ScoreDoc[] results, int start)
        {
            return results == null ? new TopDocs(new TotalHits(totalHits, totalHitsRelation), new ScoreDoc[0]) : new TopDocs(new TotalHits(totalHits, totalHitsRelation), results);
        }

        public override LeafCollector GetLeafCollector(LeafReaderContext context)
        {
            docBase = context.docBase;
            int afterDoc = after.doc - context.docBase;
            minCompetitiveScore = 0F;
            return new AnonymousScorerLeafCollector1(this, afterDoc);
        }

        private sealed class AnonymousScorerLeafCollector1 : ScorerLeafCollector
        {
            public override void SetScorer(Scorable scorer)
            {
                base.SetScorer(scorer);
                if (this.pclass.pclass.minScoreAcc == null)
                {
                    this.pclass.pclass.UpdateMinCompetitiveScore(scorer);
                }
                else
                {
                    this.pclass.pclass.UpdateGlobalMinCompetitiveScore(scorer);
                }
            }

            public override void Collect(int doc)
            {
                float score = scorer.Score();
                // This collector relies on the fact that scorers produce positive values:
                // NOTE: false for NaN
                if (!(score >= 0))
                    Debug.Fail("score>=0");
                this.pclass.pclass.totalHits++;
                this.pclass.pclass.hitsThresholdChecker.IncrementHitCount();
                if (this.pclass.pclass.minScoreAcc != null && (this.pclass.pclass.totalHits & this.pclass.pclass.minScoreAcc.modInterval) == 0)
                {
                    this.pclass.pclass.UpdateGlobalMinCompetitiveScore(scorer);
                }

                if (score > this.pclass.after.score || (score == this.pclass.after.score && doc <= afterDoc))
                {
                    // hit was collected on a previous page
                    if (this.pclass.pclass.totalHitsRelation == TotalHits.Relation.EQUAL_TO)
                    {
                        this.pclass.pclass.// we just reached totalHitsThreshold, we can start setting the min
                        // competitive score now
                        UpdateMinCompetitiveScore(scorer);
                    }

                    return;
                }

                if (score <= this.pclass.pclass.pqTop.score)
                {
                    if (this.pclass.pclass.totalHitsRelation == TotalHits.Relation.EQUAL_TO)
                    {
                        this.pclass.pclass.// we just reached totalHitsThreshold, we can start setting the min
                        // competitive score now
                        UpdateMinCompetitiveScore(scorer);
                    }

                    // Since docs are returned in-order (i.e., increasing doc Id), a document
                    // with equal score to pqTop.score cannot compete since HitQueue favors
                    // documents with lower doc Ids. Therefore reject those docs too.
                    return;
                }

                this.pclass.collectedHits++;
                this.pclass.pclass.pqTop.doc = doc + this.pclass.pclass.docBase;
                this.pclass.pclass.pqTop.score = score;
                this.pclass.pclass.pqTop = this.pclass.pclass.pq.UpdateTop();
                this.pclass.pclass.UpdateMinCompetitiveScore(scorer);
            }

            private readonly PagingTopScoreDocCollector pclass;
            private readonly int afterDoc;
            public AnonymousScorerLeafCollector1(PagingTopScoreDocCollector pclass, int afterDoc)
            {
                this.pclass = pclass;
                this.afterDoc = afterDoc;
            }
        }

        private readonly TopScoreDocCollector pclass;
    }

    internal int docBase;
    internal ScoreDoc pqTop;
    internal readonly HitsThresholdChecker hitsThresholdChecker;
    internal readonly MaxScoreAccumulator minScoreAcc;
    internal float minCompetitiveScore;
    // prevents instantiation
    internal TopScoreDocCollector(int numHits, HitsThresholdChecker hitsThresholdChecker, MaxScoreAccumulator minScoreAcc) : base(new HitQueue(numHits, true))
    {
        if (!(hitsThresholdChecker != null))
            Debug.Fail("hitsThresholdChecker!=null");
        // HitQueue implements getSentinelObject to return a ScoreDoc, so we know
        // that at this point top() is already initialized.
        pqTop = pq.Top();
        this.hitsThresholdChecker = hitsThresholdChecker;
        this.minScoreAcc = minScoreAcc;
    }

    protected override TopDocs NewTopDocs(ScoreDoc[] results, int start)
    {
        if (results == null)
        {
            return EMPTY_TOPDOCS;
        }

        return new TopDocs(new TotalHits(totalHits, totalHitsRelation), results);
    }

    public override ScoreMode ScoreMode()
    {
        return hitsThresholdChecker.ScoreMode();
    }

    protected virtual void UpdateGlobalMinCompetitiveScore(Scorable scorer)
    {
        if (!(minScoreAcc != null))
            Debug.Fail("minScoreAcc!=null");
        DocAndScore maxMinScore = minScoreAcc.Get();
        if (maxMinScore != null)
        {
            // since we tie-break on doc id and collect in doc id order we can require
            // the next float if the global minimum score is set on a document id that is
            // smaller than the ids in the current leaf
            float score = docBase >= maxMinScore.DocId() ? Math.NextUp(maxMinScore.Score()) : maxMinScore.Score();
            if (score > minCompetitiveScore)
            {
                if (!(hitsThresholdChecker.IsThresholdReached()))
                    Debug.Fail("hitsThresholdChecker.IsThresholdReached()");
                scorer.SetMinCompetitiveScore(score);
                minCompetitiveScore = score;
                totalHitsRelation = TotalHits.Relation.GREATER_THAN_OR_EQUAL_TO;
            }
        }
    }

    protected virtual void UpdateMinCompetitiveScore(Scorable scorer)
    {
        if (hitsThresholdChecker.IsThresholdReached() && pqTop != null && pqTop.score != Float.NEGATIVE_INFINITY)
        {
            // -Infinity is the score of sentinels
            // since we tie-break on doc id and collect in doc id order, we can require
            // the next float
            float localMinScore = Math.NextUp(pqTop.score);
            if (localMinScore > minCompetitiveScore)
            {
                scorer.SetMinCompetitiveScore(localMinScore);
                totalHitsRelation = TotalHits.Relation.GREATER_THAN_OR_EQUAL_TO;
                minCompetitiveScore = localMinScore;
                if (minScoreAcc != null)
                {
                    // we don't use the next float but we register the document id so that other leaves or
                    // leaf partitions can require it if they are after the current maximum
                    minScoreAcc.Accumulate(pqTop.doc, pqTop.score);
                }
            }
        }
    }
}
