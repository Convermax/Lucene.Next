using Org.Apache.Lucene.Index;
using Org.Apache.Lucene.Search.FieldValueHitQueue;
using static Org.Apache.Lucene.Search.MaxScoreAccumulator;
using static Org.Apache.Lucene.Search.TotalHits;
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
public abstract class TopFieldCollector : TopDocsCollector<Entry>
{
    private abstract class TopFieldLeafCollector : LeafCollector
    {
        internal readonly LeafFieldComparator comparator;
        internal readonly int reverseMul;
        internal Scorable scorer;
        internal bool collectedAllCompetitiveHits = false;
        internal TopFieldLeafCollector(FieldValueHitQueue<Entry> queue, Sort sort, LeafReaderContext context)
        {
            // as all segments are sorted in the same way, enough to check only the 1st segment for
            // indexSort
            if (this.pclass.searchSortPartOfIndexSort == null)
            {
                Sort indexSort = context.Reader().GetMetaData().Sort();
                this.pclass.searchSortPartOfIndexSort = CanEarlyTerminate(sort, indexSort);
                if (this.pclass.searchSortPartOfIndexSort)
                {
                    this.pclass.firstComparator.DisableSkipping();
                }
            }

            LeafFieldComparator[] comparators = queue.GetComparators(context);
            int[] reverseMuls = queue.GetReverseMul();
            if (comparators.Length == 1)
            {
                this.reverseMul = reverseMuls[0];
                this.comparator = comparators[0];
            }
            else
            {
                this.reverseMul = 1;
                this.comparator = new MultiLeafFieldComparator(comparators, reverseMuls);
            }
        }

        internal virtual void CountHit(int doc)
        {
            ++this.pclass.totalHits;
            this.pclass.hitsThresholdChecker.IncrementHitCount();
            if (this.pclass.minScoreAcc != null && (this.pclass.totalHits & this.pclass.minScoreAcc.modInterval) == 0)
            {
                this.pclass.UpdateGlobalMinCompetitiveScore(scorer);
            }

            if (this.pclass.scoreMode.IsExhaustive() == false && this.pclass.totalHitsRelation == TotalHits.Relation.EQUAL_TO && this.pclass.hitsThresholdChecker.IsThresholdReached())
            {
                // for the first time hitsThreshold is reached, notify comparator about this
                comparator.SetHitsThresholdReached();
                this.pclass.totalHitsRelation = TotalHits.Relation.GREATER_THAN_OR_EQUAL_TO;
            }
        }

        internal virtual bool ThresholdCheck(int doc)
        {
            if (collectedAllCompetitiveHits || reverseMul * comparator.CompareBottom(doc) <= 0)
            {
                // since docs are visited in doc Id order, if compare is 0, it means
                // this document is larger than anything else in the queue, and
                // therefore not competitive.
                if (this.pclass.searchSortPartOfIndexSort)
                {
                    if (this.pclass.hitsThresholdChecker.IsThresholdReached())
                    {
                        this.pclass.totalHitsRelation = Relation.GREATER_THAN_OR_EQUAL_TO;
                        throw new CollectionTerminatedException();
                    }
                    else
                    {
                        collectedAllCompetitiveHits = true;
                    }
                }
                else if (this.pclass.totalHitsRelation == TotalHits.Relation.EQUAL_TO)
                {
                    this.pclass.// we can start setting the min competitive score if the
                    // threshold is reached for the first time here.
                    UpdateMinCompetitiveScore(scorer);
                }

                return true;
            }

            return false;
        }

        internal virtual void CollectCompetitiveHit(int doc)
        {
            // This hit is competitive - replace bottom element in queue & adjustTop
            comparator.Copy(this.pclass.bottom.slot, doc);
            this.pclass.UpdateBottom(doc);
            comparator.SetBottom(this.pclass.bottom.slot);
            this.pclass.UpdateMinCompetitiveScore(scorer);
        }

        internal virtual void CollectAnyHit(int doc, int hitsCollected)
        {
            // Startup transient: queue hasn't gathered numHits yet
            int slot = hitsCollected - 1;
            // Copy hit into queue
            comparator.Copy(slot, doc);
            this.pclass.Add(slot, doc);
            if (this.pclass.queueFull)
            {
                comparator.SetBottom(this.pclass.bottom.slot);
                this.pclass.UpdateMinCompetitiveScore(scorer);
            }
        }

        public virtual void SetScorer(Scorable scorer)
        {
            this.scorer = scorer;
            comparator.SetScorer(scorer);
            if (this.pclass.minScoreAcc == null)
            {
                this.pclass.UpdateMinCompetitiveScore(scorer);
            }
            else
            {
                this.pclass.UpdateGlobalMinCompetitiveScore(scorer);
            }
        }

        public virtual DocIdSetIterator CompetitiveIterator()
        {
            return comparator.CompetitiveIterator();
        }

        public abstract void Collect(int doc);
        private readonly TopFieldCollector pclass;
    }

    internal static bool CanEarlyTerminate(Sort searchSort, Sort indexSort)
    {
        return CanEarlyTerminateOnDocId(searchSort) || CanEarlyTerminateOnPrefix(searchSort, indexSort);
    }

    private static bool CanEarlyTerminateOnDocId(Sort searchSort)
    {
        SortField[] fields1 = searchSort.GetSort();
        return SortField.FIELD_DOC.Equals(fields1[0]);
    }

    private static bool CanEarlyTerminateOnPrefix(Sort searchSort, Sort indexSort)
    {
        if (indexSort != null)
        {
            SortField[] fields1 = searchSort.GetSort();
            SortField[] fields2 = indexSort.GetSort();
            // early termination is possible if fields1 is a prefix of fields2
            if (fields1.Length > fields2.Length)
            {
                return false;
            }

            return DummyArrays.AsList(fields1).Equals(Arrays.AsList(fields2).SubList(0, fields1.Length));
        }
        else
        {
            return false;
        }
    }

    /*
     * Implements a TopFieldCollector over one SortField criteria, with tracking
     * document scores and maxScore.
     */
    internal class SimpleFieldCollector : TopFieldCollector
    {
        internal readonly Sort sort;
        internal readonly FieldValueHitQueue<Entry> queue;
        public SimpleFieldCollector(Sort sort, FieldValueHitQueue<Entry> queue, int numHits, HitsThresholdChecker hitsThresholdChecker, MaxScoreAccumulator minScoreAcc) : base(queue, numHits, hitsThresholdChecker, sort.NeedsScores(), minScoreAcc)
        {
            this.sort = sort;
            this.queue = queue;
        }

        public override LeafCollector GetLeafCollector(LeafReaderContext context)
        {
            // reset the minimum competitive score
            minCompetitiveScore = 0F;
            docBase = context.docBase;
            LeafCollector collector = new AnonymousTopFieldLeafCollector(queue, sort, context, this);
            if (needsScores)
            {
                // score-based comparators may need to call score() multiple times, e.g. once for the
                // comparison, and once to copy the score into the priority queue
                collector = ScoreCachingWrappingScorer.Wrap(collector);
            }

            return collector;
        }

        private sealed class AnonymousTopFieldLeafCollector : TopFieldLeafCollector
        {
            public override void Collect(int doc)
            {
                CountHit(doc);
                if (this.pclass.pclass.queueFull)
                {
                    if (ThresholdCheck(doc))
                    {
                        return;
                    }

                    CollectCompetitiveHit(doc);
                }
                else
                {
                    CollectAnyHit(doc, this.pclass.pclass.totalHits);
                }
            }

            private readonly Org.Apache.Lucene.Search.FieldValueHitQueue<System.Entry> queue;
            private readonly Org.Apache.Lucene.Search.Sort sort;
            private readonly Org.Apache.Lucene.Index.LeafReaderContext context;
            private readonly SimpleFieldCollector pclass;
            public AnonymousTopFieldLeafCollector(Org.Apache.Lucene.Search.FieldValueHitQueue<System.Entry> queue, Org.Apache.Lucene.Search.Sort sort, Org.Apache.Lucene.Index.LeafReaderContext context, SimpleFieldCollector pclass) : base(queue, sort, context)
            {
                this.queue = queue;
                this.sort = sort;
                this.context = context;
                this.pclass = pclass;
            }
        }
    }

    /*
     * Implements a TopFieldCollector when after != null.
     */
    internal sealed class PagingFieldCollector : TopFieldCollector
    {
        internal readonly Sort sort;
        internal int collectedHits;
        internal readonly FieldValueHitQueue<Entry> queue;
        internal readonly FieldDoc after;
        public PagingFieldCollector(Sort sort, FieldValueHitQueue<Entry> queue, FieldDoc after, int numHits, HitsThresholdChecker hitsThresholdChecker, MaxScoreAccumulator minScoreAcc) : base(queue, numHits, hitsThresholdChecker, sort.NeedsScores(), minScoreAcc)
        {
            this.sort = sort;
            this.queue = queue;
            this.after = after;
            FieldComparator<object>[] comparators = queue.comparators;
            // Tell all comparators their top value:
            for (int i = 0; i < comparators.Length; i++)
            {
                FieldComparator<object> comparator = (FieldComparator<object>)(comparators[i]);
                comparator.SetTopValue(after.fields[i]);
            }
        }

        public override LeafCollector GetLeafCollector(LeafReaderContext context)
        {
            // reset the minimum competitive score
            minCompetitiveScore = 0F;
            docBase = context.docBase;
            int afterDoc = after.doc - docBase;
            LeafCollector collector = new AnonymousTopFieldLeafCollector1(queue, sort, context, this, afterDoc);
            if (needsScores)
            {
                // score-based comparators may need to call score() multiple times, e.g. once for the
                // comparison, and once to copy the score into the priority queue
                collector = ScoreCachingWrappingScorer.Wrap(collector);
            }

            return collector;
        }

        private sealed class AnonymousTopFieldLeafCollector1 : TopFieldLeafCollector
        {
            public override void Collect(int doc)
            {
                CountHit(doc);
                if (this.pclass.pclass.queueFull)
                {
                    if (ThresholdCheck(doc))
                    {
                        return;
                    }
                }

                int topCmp = reverseMul * comparator.CompareTop(doc);
                if (topCmp > 0 || (topCmp == 0 && doc <= afterDoc))
                {
                    // Already collected on a previous page
                    if (this.pclass.pclass.totalHitsRelation == TotalHits.Relation.EQUAL_TO)
                    {
                        this.pclass.pclass.// check if totalHitsThreshold is reached and we can update competitive score
                        // necessary to account for possible update to global min competitive score
                        UpdateMinCompetitiveScore(scorer);
                    }

                    return;
                }

                if (this.pclass.pclass.queueFull)
                {
                    CollectCompetitiveHit(doc);
                }
                else
                {
                    this.pclass.collectedHits++;
                    CollectAnyHit(doc, this.pclass.collectedHits);
                }
            }

            private readonly Org.Apache.Lucene.Search.FieldValueHitQueue<System.Entry> queue;
            private readonly Org.Apache.Lucene.Search.Sort sort;
            private readonly Org.Apache.Lucene.Index.LeafReaderContext context;
            private readonly PagingFieldCollector pclass;
            private readonly int afterDoc;
            public AnonymousTopFieldLeafCollector1(Org.Apache.Lucene.Search.FieldValueHitQueue<System.Entry> queue, Org.Apache.Lucene.Search.Sort sort, Org.Apache.Lucene.Index.LeafReaderContext context, PagingFieldCollector pclass, int afterDoc) : base(queue, sort, context)
            {
                this.queue = queue;
                this.sort = sort;
                this.context = context;
                this.pclass = pclass;
                this.afterDoc = afterDoc;
            }
        }

        private readonly TopFieldCollector pclass;
    }

    private static readonly ScoreDoc[] EMPTY_SCOREDOCS = new ScoreDoc[0];
    internal readonly int numHits;
    internal readonly HitsThresholdChecker hitsThresholdChecker;
    internal readonly FieldComparator<object> firstComparator;
    internal readonly bool canSetMinScore;
    // shows if Search Sort if a part of the Index Sort
    internal bool searchSortPartOfIndexSort = null;
    // an accumulator that maintains the maximum of the segment's minimum competitive scores
    internal readonly MaxScoreAccumulator minScoreAcc;
    // the current local minimum competitive score already propagated to the underlying scorer
    internal float minCompetitiveScore;
    internal readonly int numComparators;
    internal FieldValueHitQueue.Entry bottom = null;
    internal bool queueFull;
    internal int docBase;
    internal readonly bool needsScores;
    internal readonly ScoreMode scoreMode;
    // Declaring the constructor private prevents extending this class by anyone
    // else. Note that the class cannot be final since it's extended by the
    // internal versions. If someone will define a constructor with any other
    // visibility, then anyone will be able to extend the class, which is not what
    // we want.
    private TopFieldCollector(FieldValueHitQueue<Entry> pq, int numHits, HitsThresholdChecker hitsThresholdChecker, bool needsScores, MaxScoreAccumulator minScoreAcc) : base(pq)
    {
        this.needsScores = needsScores;
        this.numHits = numHits;
        this.hitsThresholdChecker = hitsThresholdChecker;
        this.numComparators = pq.GetComparators().Length;
        this.firstComparator = pq.GetComparators()[0];
        int reverseMul = pq.reverseMul[0];
        if (firstComparator.GetType().Equals(typeof(FieldComparator.RelevanceComparator)) && reverseMul == 1 && hitsThresholdChecker.GetHitsThreshold() != int.MaxValue)
        {
            scoreMode = ScoreMode.TOP_SCORES;
            canSetMinScore = true;
        }
        else
        {
            canSetMinScore = false;
            if (hitsThresholdChecker.GetHitsThreshold() != int.MaxValue)
            {
                scoreMode = needsScores ? ScoreMode.TOP_DOCS_WITH_SCORES : ScoreMode.TOP_DOCS;
            }
            else
            {
                scoreMode = needsScores ? ScoreMode.COMPLETE : ScoreMode.COMPLETE_NO_SCORES;
            }
        }

        this.minScoreAcc = minScoreAcc;
    }

    public override ScoreMode ScoreMode()
    {
        return scoreMode;
    }

    protected virtual void UpdateGlobalMinCompetitiveScore(Scorable scorer)
    {
        if (!(minScoreAcc != null))
            Debug.Fail("minScoreAcc!=null");
        if (canSetMinScore && hitsThresholdChecker.IsThresholdReached())
        {
            // we can start checking the global maximum score even
            // if the local queue is not full because the threshold
            // is reached.
            DocAndScore maxMinScore = minScoreAcc.Get();
            if (maxMinScore != null && maxMinScore.Score() > minCompetitiveScore)
            {
                scorer.SetMinCompetitiveScore(maxMinScore.Score());
                minCompetitiveScore = maxMinScore.Score();
                totalHitsRelation = TotalHits.Relation.GREATER_THAN_OR_EQUAL_TO;
            }
        }
    }

    protected virtual void UpdateMinCompetitiveScore(Scorable scorer)
    {
        if (canSetMinScore && queueFull && hitsThresholdChecker.IsThresholdReached())
        {
            if (!(bottom != null))
                Debug.Fail("bottom!=null");
            float minScore = (float)(firstComparator.Value(bottom.slot));
            if (minScore > minCompetitiveScore)
            {
                scorer.SetMinCompetitiveScore(minScore);
                minCompetitiveScore = minScore;
                totalHitsRelation = TotalHits.Relation.GREATER_THAN_OR_EQUAL_TO;
                if (minScoreAcc != null)
                {
                    minScoreAcc.Accumulate(docBase, minScore);
                }
            }
        }
    }

    /// <summary>
    /// Populate {@link ScoreDoc#score scores} of the given {@code topDocs}.
    /// </summary>
    /// <param name = "topDocs">the top docs to populate</param>
    /// <param name = "searcher">the index searcher that has been used to compute {@code topDocs}</param>
    /// <param name = "query">the query that has been used to compute {@code topDocs}</param>
    /// <exception cref = "IllegalArgumentException">if there is evidence that {@code topDocs} have been computed
    ///     against a different searcher or a different query.</exception>
    /// <remarks>@lucene.experimental</remarks>
    public static void PopulateScores(ScoreDoc[] topDocs, IndexSearcher searcher, Query query)
    {
        // Get the score docs sorted in doc id order
        topDocs = topDocs.Clone();
        DummyArrays.Sort(topDocs, Comparator.ComparingInt(((scoreDoc) => scoreDoc.doc)));
        Weight weight = searcher.CreateWeight(searcher.Rewrite(query), ScoreMode.COMPLETE, 1);
        IList<LeafReaderContext> contexts = searcher.GetIndexReader().Leaves();
        LeafReaderContext currentContext = null;
        Scorer currentScorer = null;
        foreach (ScoreDoc scoreDoc in topDocs)
        {
            if (currentContext == null || scoreDoc.doc >= currentContext.docBase + currentContext.Reader().MaxDoc())
            {
                Objects.CheckIndex(scoreDoc.doc, searcher.GetIndexReader().MaxDoc());
                int newContextIndex = ReaderUtil.SubIndex(scoreDoc.doc, contexts);
                currentContext = contexts[newContextIndex];
                ScorerSupplier scorerSupplier = weight.ScorerSupplier(currentContext);
                if (scorerSupplier == null)
                {
                    throw new ArgumentException("Doc id " + scoreDoc.doc + " doesn't match the query");
                }

                // random-access
                currentScorer = scorerSupplier[1];
            }

            int leafDoc = scoreDoc.doc - currentContext.docBase;
            if (!(leafDoc >= 0))
                Debug.Fail("leafDoc>=0");
            int advanced = currentScorer.GetEnumerator().Advance(leafDoc);
            if (leafDoc != advanced)
            {
                throw new ArgumentException("Doc id " + scoreDoc.doc + " doesn't match the query");
            }

            scoreDoc.score = currentScorer.Score();
        }
    }

    internal void Add(int slot, int doc)
    {
        bottom = pq.Add(new Entry(slot, docBase + doc));
        // The queue is full either when totalHits == numHits (in SimpleFieldCollector), in which case
        // slot = totalHits - 1, or when hitsCollected == numHits (in PagingFieldCollector this is hits
        // on the current page) and slot = hitsCollected - 1.
        if (!(slot < numHits))
            Debug.Fail("slot<numHits");
        queueFull = slot == numHits - 1;
    }

    internal void UpdateBottom(int doc)
    {
        // bottom.score is already set to Float.NaN in add().
        bottom.doc = docBase + doc;
        bottom = pq.UpdateTop();
    }

    protected override void PopulateResults(ScoreDoc[] results, int howMany)
    {
        // avoid casting if unnecessary.
        FieldValueHitQueue<Entry> queue = (FieldValueHitQueue<Entry>)(pq);
        for (int i = howMany - 1; i >= 0; i--)
        {
            results[i] = queue.FillFields(queue.Pop());
        }
    }

    protected override TopDocs NewTopDocs(ScoreDoc[] results, int start)
    {
        if (results == null)
        {
            results = EMPTY_SCOREDOCS;
        }

        // If this is a maxScoring tracking collector and there were no results,
        return new TopFieldDocs(new TotalHits(totalHits, totalHitsRelation), results, ((FieldValueHitQueue<Entry>)(pq)).GetFields());
    }

    public override TopFieldDocs TopDocs()
    {
        return (TopFieldDocs)(base.TopDocs());
    }

    /// <summary>
    /// Return whether collection terminated early.
    /// </summary>
    public virtual bool IsEarlyTerminated()
    {
        return totalHitsRelation == Relation.GREATER_THAN_OR_EQUAL_TO;
    }
}