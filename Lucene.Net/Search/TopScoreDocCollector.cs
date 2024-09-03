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
                        this.pclass.pclass.// competitive score now
                        UpdateMinCompetitiveScore(scorer);
                    }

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
                        this.pclass.pclass.// competitive score now
                        UpdateMinCompetitiveScore(scorer);
                    }

                    return;
                }

                if (score <= this.pclass.pclass.pqTop.score)
                {
                    if (this.pclass.pclass.totalHitsRelation == TotalHits.Relation.EQUAL_TO)
                    {
                        this.pclass.pclass.// competitive score now
                        UpdateMinCompetitiveScore(scorer);
                    }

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

    /// <summary>
    /// Creates a new {@link TopScoreDocCollector} given the number of hits to collect and the number
    /// of hits to count accurately.
    /// 
    /// <p><b>NOTE</b>: If the total hit count of the top docs is less than or exactly {@code
    /// totalHitsThreshold} then this value is accurate. On the other hand, if the {@link
    /// TopDocs#totalHits} value is greater than {@code totalHitsThreshold} then its value is a lower
    /// bound of the hit count. A value of {@link Integer#MAX_VALUE} will make the hit count accurate
    /// but will also likely make query processing slower.
    /// 
    /// <p><b>NOTE</b>: The instances returned by this method pre-allocate a full array of length
    /// <code>numHits</code>, and fill the array with sentinel objects.
    /// </summary>
    /// <remarks>
    /// @deprecatedThis method is deprecated in favor of the constructor of {@link
    ///     TopScoreDocCollectorManager} due to its support for concurrency in IndexSearcher
    /// </remarks>
    public static TopScoreDocCollector Create(int numHits, int totalHitsThreshold)
    {
        return new TopScoreDocCollectorManager(numHits, null, totalHitsThreshold, false).NewCollector();
    }

    /// <summary>
    /// Creates a new {@link TopScoreDocCollector} given the number of hits to collect, the bottom of
    /// the previous page, and the number of hits to count accurately.
    /// 
    /// <p><b>NOTE</b>: If the total hit count of the top docs is less than or exactly {@code
    /// totalHitsThreshold} then this value is accurate. On the other hand, if the {@link
    /// TopDocs#totalHits} value is greater than {@code totalHitsThreshold} then its value is a lower
    /// bound of the hit count. A value of {@link Integer#MAX_VALUE} will make the hit count accurate
    /// but will also likely make query processing slower.
    /// 
    /// <p><b>NOTE</b>: The instances returned by this method pre-allocate a full array of length
    /// <code>numHits</code>, and fill the array with sentinel objects.
    /// </summary>
    /// <remarks>
    /// @deprecatedThis method is deprecated in favor of the constructor of {@link
    ///     TopScoreDocCollectorManager} due to its support for concurrency in IndexSearcher
    /// </remarks>
    public static TopScoreDocCollector Create(int numHits, ScoreDoc after, int totalHitsThreshold)
    {
        return new TopScoreDocCollectorManager(numHits, after, totalHitsThreshold, false).NewCollector();
    }

    /// <summary>
    /// Create a CollectorManager which uses a shared hit counter to maintain number of hits and a
    /// shared {@link MaxScoreAccumulator} to propagate the minimum score accross segments
    /// </summary>
    /// <remarks>
    /// @deprecatedThis method is deprecated in favor of the constructor of {@link
    ///     TopScoreDocCollectorManager} due to its support for concurrency in IndexSearcher
    /// </remarks>
    public static CollectorManager<TopScoreDocCollector, TopDocs> CreateSharedManager(int numHits, ScoreDoc after, int totalHitsThreshold)
    {
        return new TopScoreDocCollectorManager(numHits, after, totalHitsThreshold, true);
    }

    internal int docBase;
    internal ScoreDoc pqTop;
    internal readonly HitsThresholdChecker hitsThresholdChecker;
    internal readonly MaxScoreAccumulator minScoreAcc;
    internal float minCompetitiveScore;
    // prevents instantiation
    internal TopScoreDocCollector(int numHits, HitsThresholdChecker hitsThresholdChecker, MaxScoreAccumulator minScoreAcc) : base(new HitQueue(numHits, true))
    {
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
        DocAndScore maxMinScore = minScoreAcc.Get();
        if (maxMinScore != null)
        {
            // smaller than the ids in the current leaf
            float score = docBase >= maxMinScore.docBase ? Math.NextUp(maxMinScore.score) : maxMinScore.score;
            if (score > minCompetitiveScore)
            {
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
            // the next float
            float localMinScore = Math.NextUp(pqTop.score);
            if (localMinScore > minCompetitiveScore)
            {
                scorer.SetMinCompetitiveScore(localMinScore);
                totalHitsRelation = TotalHits.Relation.GREATER_THAN_OR_EQUAL_TO;
                minCompetitiveScore = localMinScore;
                if (minScoreAcc != null)
                {
                    // the current maximum
                    minScoreAcc.Accumulate(docBase, pqTop.score);
                }
            }
        }
    }
}
