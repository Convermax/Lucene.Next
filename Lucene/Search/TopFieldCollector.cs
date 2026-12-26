using System.Runtime.CompilerServices;
using Lucene.Index;
using Lucene.Search.Comparators;
using Lucene.Util;

namespace Lucene.Search;

/// <summary>
/// <para>
/// A <c>Collector</c> that sorts by <see cref="SortField"/> using <c>FieldComparator</c>s.
/// </para>
/// <para>
/// See the constructor of <see cref="TopFieldCollectorManager"/> for instantiating a
/// TopFieldCollectorManager with support for concurrency in IndexSearcher.
/// </para>
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public abstract class TopFieldCollector : TopDocsCollector<FieldValueHitQueue.Entry>, IDocCollectorBase
{
    /// <summary>
    /// How a document is compared with the bottom of the queue. HotSpot sees through the calls to the comparator and from there to the values, .NET guesses
    /// what is behind a call by what the process did first. But it compiles a method anew for every struct that stands for a type, and so the comparator
    /// becomes a part of the collector.
    /// </summary>
    private interface IBottomComparison
    {
        static abstract int CompareBottom(TopFieldLeafCollector collector, int doc);
    }

    private readonly struct TextComparison : IBottomComparison
    {
        public static int CompareBottom(TopFieldLeafCollector collector, int doc) => collector.textComparator.CompareBottom(doc);
    }

    private readonly struct AnyComparison : IBottomComparison
    {
        public static int CompareBottom(TopFieldLeafCollector collector, int doc) => collector.compareBottom(doc);
    }

    private abstract class TopFieldLeafCollector : ILeafCollector, IEndingCollector
    {
        internal readonly ILeafFieldComparator comparator;
        internal readonly TermOrdValComparator.TermOrdValLeafComparator textComparator;
        internal readonly Func<int, int> compareBottom; // the interface would look for the class at every document
        internal readonly int reverseMul;
        internal readonly IndexSortedLeafFieldComparator sorted; // null if the segment is not in the order of the search
        internal Scorable scorer;
        internal TopFieldLeafCollector(FieldValueHitQueue<FieldValueHitQueue.Entry> queue, LeafReaderContext context, bool paging, TopFieldCollector pclass)
        {
            this.pclass = pclass;
            // Whether the search sort is a prefix of the index sort is decided per segment: a MultiReader
            // may combine segments with different index sorts (GITHUB#14399).

            this.comparator = queue.GetLeafComparator(context, paging);
            sorted = comparator as IndexSortedLeafFieldComparator;
            textComparator = comparator as TermOrdValComparator.TermOrdValLeafComparator;
            compareBottom = comparator.CompareBottom;
            if (this.pclass.totalHitsRelation == TotalHitsRelation.GreaterThanOrEqualTo)
            {
                // we only get told when the threshold is crossed, which may have been in a previous segment
                comparator.SetHitsThresholdReached();
            }

            int[] reverseMuls = queue.ReverseMul;
            this.reverseMul = reverseMuls.Length == 1 ? reverseMuls[0] : 1;
        }

        internal virtual void CountHit()
        {
            int hitCountSoFar = ++this.pclass.totalHits;
            if (this.pclass.minScoreAcc != null && (hitCountSoFar & this.pclass.minScoreAcc.modInterval) == 0)
            {
                this.pclass.UpdateGlobalMinCompetitiveScore(scorer);
            }

            if (this.pclass.scoreMode.IsExhaustive == false && this.pclass.totalHitsRelation == TotalHitsRelation.EqualTo && this.pclass.totalHits > this.pclass.totalHitsThreshold)
            {
                // for the first time hitsThreshold is reached, notify comparator about this
                comparator.SetHitsThresholdReached();
                this.pclass.totalHitsRelation = TotalHitsRelation.GreaterThanOrEqualTo;
            }
        }

        internal bool ThresholdCheck<TComparison>(int doc) where TComparison : struct, IBottomComparison
        {
            if (reverseMul * TComparison.CompareBottom(this, doc) <= 0)
            {
                // since docs are visited in doc Id order, if compare is 0, it means
                // this document is larger than anything else in the queue, and
                // therefore not competitive.
                if (this.pclass.totalHitsRelation == TotalHitsRelation.EqualTo)
                {
                    // we can start setting the min competitive score if the
                    // threshold is reached for the first time here.
                    this.pclass.UpdateMinCompetitiveScore(scorer);
                }

                return true;
            }

            return false;
        }

        internal virtual void CollectCompetitiveHit(int doc)
        {
            // This hit is competitive - replace bottom element in queue & adjustTop
            comparator.Copy(this.pclass.bottom.Slot, doc);
            this.pclass.UpdateBottom(doc);
            comparator.SetBottom(this.pclass.bottom.Slot);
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
                comparator.SetBottom(this.pclass.bottom.Slot);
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

        public virtual DocIdSetIterator GetCompetitiveIterator()
        {
            return comparator.GetCompetitiveIterator();
        }

        public abstract void Collect(int doc);

        public bool MayEnd => sorted != null;

        public bool CallerAsks
        {
            set => sorted.Quiet = value;
        }

        public bool HasEnded => sorted.Terminated;

        private readonly TopFieldCollector pclass;
    }

    /*
     * Implements a TopFieldCollector over one SortField criteria, with tracking
     * document scores and maxScore.
     */
    internal class SimpleFieldCollector : TopFieldCollector
    {
        internal readonly Sort sort;
        internal readonly FieldValueHitQueue<FieldValueHitQueue.Entry> queue;
        private int[] blockDocs;
        public SimpleFieldCollector(Sort sort, FieldValueHitQueue<FieldValueHitQueue.Entry> queue, int numHits, int totalHitsThreshold, MaxScoreAccumulator minScoreAcc) : base(queue, numHits, totalHitsThreshold, sort.NeedsScores, minScoreAcc)
        {
            this.sort = sort;
            this.queue = queue;
        }

        public override ILeafCollector GetLeafCollector(LeafReaderContext context)
        {
            // reset the minimum competitive score
            minCompetitiveScore = 0F;
            docBase = context.DocBase;
            ILeafCollector collector = new AnonymousTopFieldLeafCollector(queue, context, this);
            if (needsScores)
            {
                // score-based comparators may need to call score() multiple times, e.g. once for the
                // comparison, and once to copy the score into the priority queue
                collector = ScoreCachingWrappingScorer.Wrap(collector);
            }

            return collector;
        }

        private sealed class AnonymousTopFieldLeafCollector : TopFieldLeafCollector, ILeafCollector
        {
            // The class is the same for every sort, because a call that has met one more class takes longer for all of them. What differs is behind this.
            private readonly IOIntConsumer collect;
            public override void Collect(int doc) => collect(doc);

            public void Collect(DocIdStream stream)
            {
                if (sorted != null)
                {
                    CollectSorted(stream);
                    return;
                }
                else if (blocks == null)
                {
                    stream.ForEach(collect);
                    return;
                }

                int[] docs = this.pclass.blockDocs ??= new int[512];
                for (int size = stream.IntoArray(docs); size > 0; size = stream.IntoArray(docs))
                {
                    CollectBlock(docs, size);
                }
            }

            /// <summary>
            /// Java compares one document after the other with the last of the best ones. Mostly none of a block is better.
            /// </summary>
            private void CollectBlock(int[] docs, int size)
            {
                // Until there are enough hits, and all are counted that have to be, each is a case of its own
                int i = 0;
                while (i < size && !(this.pclass.queueFull && (this.pclass.totalHitsRelation != TotalHitsRelation.EqualTo || this.pclass.scoreMode.IsExhaustive)))
                {
                    collect(docs[i++]);
                }

                if (i == size)
                {
                    return;
                }

                this.pclass.totalHits += size - i;
                blocks.LoadBlock(docs, size);
                bool reverse = reverseMul < 0;
                for (i = blocks.NextCompetitive(i, reverse); i < size; i = blocks.NextCompetitive(i + 1, reverse))
                {
                    CollectCompetitiveHit(docs[i]);
                }
            }

            /// <summary>
            /// The documents come in the order of the search. After the first that is not better than the last of the best ones, Java looks at each of
            /// those that still have to be counted. Here they are counted together.
            /// </summary>
            private void CollectSorted(DocIdStream stream)
            {
                int rest = 0;
                if (sorted.Exhausted == false)
                {
                    int[] docs = this.pclass.blockDocs ??= new int[Math.Min(512, this.pclass.numHits + 1)];
                    int size = stream.IntoArray(docs);
                    int i = 0;
                    while (i < size)
                    {
                        collect(docs[i++]);
                        if (sorted.Exhausted)
                        {
                            break;
                        }
                        else if (i == size)
                        {
                            size = stream.IntoArray(docs);
                            i = 0;
                        }
                    }

                    if (sorted.Exhausted == false || sorted.Terminated)
                    {
                        return;
                    }

                    rest = size - i;
                }

                if (stream.MayHaveRemaining())
                {
                    rest += stream.Count();
                }

                if (this.pclass.scoreMode.IsExhaustive || this.pclass.totalHits + rest <= this.pclass.totalHitsThreshold)
                {
                    this.pclass.totalHits += rest;
                    return;
                }

                // The first hit beyond the threshold ends it
                this.pclass.totalHits = Math.Max(this.pclass.totalHits, this.pclass.totalHitsThreshold + 1);
                this.pclass.totalHitsRelation = TotalHitsRelation.GreaterThanOrEqualTo;
                sorted.SetHitsThresholdReached();
                sorted.Terminate();
            }

            [MethodImpl(MethodImplOptions.NoInlining)] // else the one that came first becomes a part of Collect(int), at the cost of the others
            private void Collect<TComparison>(int doc) where TComparison : struct, IBottomComparison
            {
                CountHit();
                if (this.pclass.queueFull)
                {
                    if (ThresholdCheck<TComparison>(doc))
                    {
                        return;
                    }

                    CollectCompetitiveHit(doc);
                }
                else
                {
                    CollectAnyHit(doc, this.pclass.totalHits);
                }
            }

            private readonly SimpleFieldCollector pclass;
            private readonly IBlockComparator blocks; // null if it has none
            public AnonymousTopFieldLeafCollector(FieldValueHitQueue<FieldValueHitQueue.Entry> queue, LeafReaderContext context, SimpleFieldCollector pclass) : base(queue, context, false, pclass)
            {
                this.pclass = pclass;
                collect = textComparator != null ? Collect<TextComparison> : Collect<AnyComparison>;
                blocks = comparator is IBlockComparator { HasBlocks: true } some ? some : null;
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
        internal readonly FieldValueHitQueue<FieldValueHitQueue.Entry> queue;
        internal readonly FieldDoc after;
        public PagingFieldCollector(Sort sort, FieldValueHitQueue<FieldValueHitQueue.Entry> queue, FieldDoc after, int numHits, int totalHitsThreshold, MaxScoreAccumulator minScoreAcc) : base(queue, numHits, totalHitsThreshold, sort.NeedsScores, minScoreAcc)
        {
            this.sort = sort;
            this.queue = queue;
            this.after = after;
            FieldComparator[] comparators = queue.Comparators;
            // Tell all comparators their top value:
            for (int i = 0; i < comparators.Length; i++)
            {
                FieldComparator comparator = (FieldComparator)comparators[i];
                comparator.SetTopValue(after.Fields.GetValue(i));
            }
        }

        public override ILeafCollector GetLeafCollector(LeafReaderContext context)
        {
            // reset the minimum competitive score
            minCompetitiveScore = 0F;
            docBase = context.DocBase;
            int afterDoc = after.Doc - docBase;
            ILeafCollector collector = new AnonymousTopFieldLeafCollector1(queue, context, this, afterDoc);
            if (needsScores)
            {
                // score-based comparators may need to call score() multiple times, e.g. once for the
                // comparison, and once to copy the score into the priority queue
                collector = ScoreCachingWrappingScorer.Wrap(collector);
            }

            return collector;
        }

        private sealed class AnonymousTopFieldLeafCollector1 : TopFieldLeafCollector, ILeafCollector
        {
            public void Collect(DocIdStream stream)
            {
                if (sorted == null)
                {
                    stream.ForEach(Collect);
                    return;
                }

                // So many at a time that the last one of the page is mostly among them, but not all of a window
                int[] docs = new int[64];
                for (int size = stream.IntoArray(docs); size > 0; size = stream.IntoArray(docs))
                {
                    for (int i = 0; i < size; i++)
                    {
                        Collect(docs[i]);
                        if (sorted.Terminated)
                        {
                            return;
                        }
                    }
                }
            }

            public override void Collect(int doc)
            {
                CountHit();
                if (this.pclass.queueFull)
                {
                    if (ThresholdCheck<AnyComparison>(doc))
                    {
                        return;
                    }
                }

                int topCmp = reverseMul * comparator.CompareTop(doc);
                if (topCmp > 0 || (topCmp == 0 && doc <= afterDoc))
                {
                    // Already collected on a previous page
                    if (this.pclass.totalHitsRelation == TotalHitsRelation.EqualTo)
                    {
                        this.pclass.// check if totalHitsThreshold is reached and we can update competitive score
                        // necessary to account for possible update to global min competitive score
                        UpdateMinCompetitiveScore(scorer);
                    }

                    return;
                }

                if (this.pclass.queueFull)
                {
                    CollectCompetitiveHit(doc);
                }
                else
                {
                    this.pclass.collectedHits++;
                    CollectAnyHit(doc, this.pclass.collectedHits);
                }
            }

            private readonly PagingFieldCollector pclass;
            private readonly int afterDoc;
            public AnonymousTopFieldLeafCollector1(FieldValueHitQueue<FieldValueHitQueue.Entry> queue, LeafReaderContext context, PagingFieldCollector pclass, int afterDoc) : base(queue, context, true, pclass)
            {
                this.pclass = pclass;
                this.afterDoc = afterDoc;
            }
        }
    }

    private static readonly ScoreDoc[] EmptyScoredocs = new ScoreDoc[0];
    internal readonly int numHits;
    internal readonly int totalHitsThreshold;
    internal readonly FieldComparator firstComparator;
    internal readonly bool canSetMinScore;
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
    private TopFieldCollector(FieldValueHitQueue<FieldValueHitQueue.Entry> pq, int numHits, int totalHitsThreshold, bool needsScores, MaxScoreAccumulator minScoreAcc) : base(pq)
    {
        this.needsScores = needsScores;
        this.numHits = numHits;
        this.totalHitsThreshold = Math.Max(totalHitsThreshold, numHits);
        this.numComparators = pq.Comparators.Length;
        this.firstComparator = pq.Comparators[0];
        int reverseMul = pq.ReverseMul[0];
        if (firstComparator.GetType().Equals(typeof(FieldComparator.RelevanceComparator)) && reverseMul == 1 && totalHitsThreshold != int.MaxValue)
        {
            scoreMode = Search.ScoreMode.TopScores;
            canSetMinScore = true;
        }
        else
        {
            canSetMinScore = false;
            if (totalHitsThreshold != int.MaxValue)
            {
                scoreMode = needsScores ? Search.ScoreMode.TopDocsWithScores : Search.ScoreMode.TopDocs;
            }
            else
            {
                scoreMode = needsScores ? Search.ScoreMode.Complete : Search.ScoreMode.CompleteNoScores;
            }
        }

        this.minScoreAcc = minScoreAcc;
    }

    public override ScoreMode ScoreMode => scoreMode;

    protected virtual void UpdateGlobalMinCompetitiveScore(Scorable scorer)
    {
        if (Asserts.Enabled && !(minScoreAcc != null))
            throw new InvalidOperationException("minScoreAcc!=null");
        if (canSetMinScore)
        {
            // we can start checking the global maximum score even if the local queue is not full or if
            // the threshold is not reached on the local competitor: the fact that there is a shared min
            // competitive score implies that one of the collectors hit its totalHitsThreshold already
            long maxMinScore = minScoreAcc.Raw;
            float score;
            if (maxMinScore != long.MinValue && (score = DocScoreEncoder.ToScore(maxMinScore)) > minCompetitiveScore)
            {
                scorer.SetMinCompetitiveScore(score);
                minCompetitiveScore = score;
                totalHitsRelation = TotalHitsRelation.GreaterThanOrEqualTo;
            }
        }
    }

    protected virtual void UpdateMinCompetitiveScore(Scorable scorer)
    {
        if (canSetMinScore && queueFull && totalHits > totalHitsThreshold)
        {
            if (Asserts.Enabled && !(bottom != null))
                throw new InvalidOperationException("bottom!=null");
            float minScore = (float)firstComparator.GetObjectValue(bottom.Slot);
            if (minScore > minCompetitiveScore)
            {
                scorer.SetMinCompetitiveScore(minScore);
                minCompetitiveScore = minScore;
                totalHitsRelation = TotalHitsRelation.GreaterThanOrEqualTo;
                if (minScoreAcc != null)
                {
                    minScoreAcc.Accumulate(DocScoreEncoder.Encode(docBase, minScore));
                }
            }
        }
    }

    /// <summary>
    /// Populate scores of the given <c>topDocs</c>.
    /// </summary>
    /// <param name="topDocs">the top docs to populate</param>
    /// <param name="searcher">the index searcher that has been used to compute <c>topDocs</c></param>
    /// <param name="query">the query that has been used to compute <c>topDocs</c></param>
    /// <exception cref="ArgumentException">if there is evidence that <c>topDocs</c> have been computed
    ///     against a different searcher or a different query.</exception>
    /// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
    public static void PopulateScores(ScoreDoc[] topDocs, IndexSearcher searcher, Query query)
    {
        // Get the score docs sorted in doc id order
        topDocs = (ScoreDoc[])topDocs.Clone();
        Arrays.Sort(topDocs, Comparator.ComparingInt<ScoreDoc>((scoreDoc) => scoreDoc.Doc));
        Weight weight = searcher.CreateWeight(searcher.Rewrite(query), Search.ScoreMode.Complete, 1);
        IList<LeafReaderContext> contexts = searcher.IndexReader.Leaves;
        LeafReaderContext currentContext = null;
        Scorer currentScorer = null;
        foreach (ScoreDoc scoreDoc in topDocs)
        {
            if (currentContext == null || scoreDoc.Doc >= currentContext.DocBase + currentContext.Reader.MaxDoc)
            {
                Objects.CheckIndex(scoreDoc.Doc, searcher.IndexReader.MaxDoc);
                int newContextIndex = ReaderUtil.GetSubIndex(scoreDoc.Doc, contexts);
                currentContext = contexts[newContextIndex];
                ScorerSupplier scorerSupplier = weight.GetScorerSupplier(currentContext);
                if (scorerSupplier == null)
                {
                    throw new ArgumentException("Doc id " + scoreDoc.Doc + " doesn't match the query");
                }

                // random-access
                currentScorer = scorerSupplier[1];
            }

            int leafDoc = scoreDoc.Doc - currentContext.DocBase;
            if (Asserts.Enabled && !(leafDoc >= 0))
                throw new InvalidOperationException("leafDoc>=0");
            int advanced = currentScorer.GetIterator().Advance(leafDoc);
            if (leafDoc != advanced)
            {
                throw new ArgumentException("Doc id " + scoreDoc.Doc + " doesn't match the query");
            }

            scoreDoc.Score = currentScorer.Score();
        }
    }

    internal void Add(int slot, int doc)
    {
        bottom = pq.Add(new FieldValueHitQueue.Entry(slot, docBase + doc));
        // The queue is full either when totalHits == numHits (in SimpleFieldCollector), in which case
        // slot = totalHits - 1, or when hitsCollected == numHits (in PagingFieldCollector this is hits
        // on the current page) and slot = hitsCollected - 1.
        if (Asserts.Enabled && !(slot < numHits))
            throw new InvalidOperationException("slot<numHits");
        queueFull = slot == numHits - 1;
    }

    internal void UpdateBottom(int doc)
    {
        // bottom.score is already set to float.NaN in add().
        bottom.Doc = docBase + doc;
        bottom = pq.UpdateTop();
    }

    protected override void PopulateResults(ScoreDoc[] results, int howMany)
    {
        // avoid casting if unnecessary.
        FieldValueHitQueue<FieldValueHitQueue.Entry> queue = (FieldValueHitQueue<FieldValueHitQueue.Entry>)pq;
        for (int i = howMany - 1; i >= 0; i--)
        {
            results[i] = queue.FillFields(queue.Pop());
        }
    }

    protected override TopDocs NewTopDocs(ScoreDoc[] results, int start)
    {
        if (results == null)
        {
            results = EmptyScoredocs;
        }

        // If this is a maxScoring tracking collector and there were no results,
        return new TopFieldDocs(new TotalHits(totalHits, totalHitsRelation), results, ((FieldValueHitQueue<FieldValueHitQueue.Entry>)pq).Fields);
    }

    public override TopFieldDocs GetTopDocs()
    {
        return (TopFieldDocs)base.GetTopDocs();
    }

    /// <summary>
    /// Return whether collection terminated early.
    /// </summary>
    public virtual bool IsEarlyTerminated => totalHitsRelation == TotalHitsRelation.GreaterThanOrEqualTo;
}
