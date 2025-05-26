using static Org.Apache.Lucene.Search.DocIdSetIterator;
using Org.Apache.Lucene.Codecs;
using Org.Apache.Lucene.Index;
using Org.Apache.Lucene.Search.Knn;
using Org.Apache.Lucene.Util;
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
internal abstract class AbstractKnnVectorQuery : Query
{
    private static readonly TopDocs NO_RESULTS = TopDocsCollector.EMPTY_TOPDOCS;
    protected readonly string field;
    protected readonly int k;
    private readonly Query filter;
    public AbstractKnnVectorQuery(string field, int k, Query filter)
    {
        this.field = Objects.RequireNonNull(field, "field");
        this.k = k;
        if (k < 1)
        {
            throw new ArgumentException("k must be at least 1, got: " + k);
        }

        this.filter = filter;
    }

    public override Query Rewrite(IndexSearcher indexSearcher)
    {
        IndexReader reader = indexSearcher.GetIndexReader();
        Weight filterWeight;
        if (filter != null)
        {
            BooleanQuery booleanQuery = new BooleanQuery.Builder().Add(filter, BooleanClause.Occur.FILTER).Add(new FieldExistsQuery(field), BooleanClause.Occur.FILTER).Build();
            Query rewritten = indexSearcher.Rewrite(booleanQuery);
            filterWeight = indexSearcher.CreateWeight(rewritten, ScoreMode.COMPLETE_NO_SCORES, 1F);
        }
        else
        {
            filterWeight = null;
        }

        TimeLimitingKnnCollectorManager knnCollectorManager = new TimeLimitingKnnCollectorManager(GetKnnCollectorManager(k, indexSearcher), indexSearcher.GetTimeout());
        TaskExecutor taskExecutor = indexSearcher.GetTaskExecutor();
        IList<LeafReaderContext> leafReaderContexts = reader.Leaves();
        IList<Callable<TopDocs>> tasks = new List(leafReaderContexts.Count);
        foreach (LeafReaderContext context in leafReaderContexts)
        {
            tasks.Add((() => SearchLeaf(context, filterWeight, knnCollectorManager)));
        }

        TopDocs[] perLeafResults = taskExecutor.InvokeAll(tasks).ToArray<TopDocs[]>();
        // Merge sort the results
        TopDocs topK = MergeLeafResults(perLeafResults);
        if (topK.scoreDocs.Length == 0)
        {
            return new MatchNoDocsQuery();
        }

        return CreateRewrittenQuery(reader, topK);
    }

    private TopDocs SearchLeaf(LeafReaderContext ctx, Weight filterWeight, TimeLimitingKnnCollectorManager timeLimitingKnnCollectorManager)
    {
        TopDocs results = GetLeafResults(ctx, filterWeight, timeLimitingKnnCollectorManager);
        if (ctx.docBase > 0)
        {
            foreach (ScoreDoc scoreDoc in results.scoreDocs)
            {
                scoreDoc.doc += ctx.docBase;
            }
        }

        return results;
    }

    private TopDocs GetLeafResults(LeafReaderContext ctx, Weight filterWeight, TimeLimitingKnnCollectorManager timeLimitingKnnCollectorManager)
    {
        LeafReader reader = ctx.Reader();
        Bits liveDocs = reader.GetLiveDocs();
        if (filterWeight == null)
        {
            return ApproximateSearch(ctx, liveDocs, int.MaxValue, timeLimitingKnnCollectorManager);
        }

        Scorer scorer = filterWeight.Scorer(ctx);
        if (scorer == null)
        {
            return NO_RESULTS;
        }

        Org.Apache.Lucene.Util.BitSet acceptDocs = CreateBitSet(scorer.GetEnumerator(), liveDocs, reader.MaxDoc());
        int cost = acceptDocs.Cardinality();
        QueryTimeout queryTimeout = timeLimitingKnnCollectorManager.GetQueryTimeout();
        if (cost <= k)
        {
            // If there are <= k possible matches, short-circuit and perform exact search, since HNSW
            // must always visit at least k documents
            return ExactSearch(ctx, new BitSetIterator(acceptDocs, cost), queryTimeout);
        }

        // Perform the approximate kNN search
        // We pass cost + 1 here to account for the edge case when we explore exactly cost vectors
        TopDocs results = ApproximateSearch(ctx, acceptDocs, cost + 1, timeLimitingKnnCollectorManager);
        if (results.totalHits.Relation() == TotalHits.Relation.EQUAL_TO || (queryTimeout != null && queryTimeout.ShouldExit()))
        {
            return results;
        }
        else
        {
            // We stopped the kNN search because it visited too many nodes, so fall back to exact search
            return ExactSearch(ctx, new BitSetIterator(acceptDocs, cost), queryTimeout);
        }
    }

    private Org.Apache.Lucene.Util.BitSet CreateBitSet(DocIdSetIterator iterator, Bits liveDocs, int maxDoc)
    {
        if (liveDocs == null && iterator is BitSetIterator bitSetIterator)
        {
            // If we already have a BitSet and no deletions, reuse the BitSet
            return bitSetIterator.GetBitSet();
        }
        else
        {
            // Create a new BitSet from matching and live docs
            FilteredDocIdSetIterator filterIterator = new AnonymousFilteredDocIdSetIterator(iterator, liveDocs);
            return BitSet.Of(filterIterator, maxDoc);
        }
    }

    private sealed class AnonymousFilteredDocIdSetIterator : FilteredDocIdSetIterator
    {
        protected override bool Match(int doc)
        {
            return liveDocs == null || liveDocs[doc];
        }

        private readonly Org.Apache.Lucene.Search.DocIdSetIterator iterator;
        private readonly Bits liveDocs;
        public AnonymousFilteredDocIdSetIterator(Org.Apache.Lucene.Search.DocIdSetIterator iterator, Bits liveDocs) : base(iterator)
        {
            this.iterator = iterator;
            this.liveDocs = liveDocs;
        }
    }

    protected virtual KnnCollectorManager GetKnnCollectorManager(int k, IndexSearcher searcher)
    {
        return new TopKnnCollectorManager(k, searcher);
    }

    protected abstract TopDocs ApproximateSearch(LeafReaderContext context, Bits acceptDocs, int visitedLimit, KnnCollectorManager knnCollectorManager);
    internal abstract VectorScorer CreateVectorScorer(LeafReaderContext context, FieldInfo fi);
    // We allow this to be overridden so that tests can check what search strategy is used
    protected virtual TopDocs ExactSearch(LeafReaderContext context, DocIdSetIterator acceptIterator, QueryTimeout queryTimeout)
    {
        FieldInfo fi = context.Reader().GetFieldInfos().FieldInfo(field);
        if (fi == null || fi.GetVectorDimension() == 0)
        {
            // The field does not exist or does not index vectors
            return NO_RESULTS;
        }

        VectorScorer vectorScorer = CreateVectorScorer(context, fi);
        if (vectorScorer == null)
        {
            return NO_RESULTS;
        }

        int queueSize = Math.Min(k, Math.ToIntExact(acceptIterator.Cost()));
        HitQueue queue = new HitQueue(queueSize, true);
        TotalHits.Relation relation = TotalHits.Relation.EQUAL_TO;
        ScoreDoc topDoc = queue.Top();
        DocIdSetIterator vectorIterator = vectorScorer.GetEnumerator();
        DocIdSetIterator conjunction = ConjunctionDISI.CreateConjunction(List.Of(vectorIterator, acceptIterator), List.Of());
        int doc;
        while ((doc = conjunction.NextDoc()) != DocIdSetIterator.NO_MORE_DOCS)
        {
            // Mark results as partial if timeout is met
            if (queryTimeout != null && queryTimeout.ShouldExit())
            {
                relation = TotalHits.Relation.GREATER_THAN_OR_EQUAL_TO;
                break;
            }

            if (!(vectorIterator.DocID() == doc))
                Debug.Fail("vectorIterator.DocID()==doc");
            float score = vectorScorer.Score();
            if (score > topDoc.score)
            {
                topDoc.score = score;
                topDoc.doc = doc;
                topDoc = queue.UpdateTop();
            }
        }

        // Remove any remaining sentinel values
        while (queue.Count() > 0 && queue.Top().score < 0)
        {
            queue.Pop();
        }

        ScoreDoc[] topScoreDocs = new ScoreDoc[queue.Count()];
        for (int i = topScoreDocs.Length - 1; i >= 0; i--)
        {
            topScoreDocs[i] = queue.Pop();
        }

        TotalHits totalHits = new TotalHits(acceptIterator.Cost(), relation);
        return new TopDocs(totalHits, topScoreDocs);
    }

    /// <summary>
    /// Merges all segment-level kNN results to get the index-level kNN results.
    /// 
    /// <p>The default implementation delegates to {@link TopDocs#merge(int, TopDocs[])} to find the
    /// overall top {@link #k}, which requires input results to be sorted.
    /// 
    /// <p>This method is useful for reading and / or modifying the final results as needed.
    /// </summary>
    /// <param name = "perLeafResults">array of segment-level kNN results.</param>
    /// <returns>index-level kNN results (no constraint on their ordering).</returns>
    /// <remarks>@lucene.experimental</remarks>
    protected virtual TopDocs MergeLeafResults(TopDocs[] perLeafResults)
    {
        return TopDocs.Merge(k, perLeafResults);
    }

    private Query CreateRewrittenQuery(IndexReader reader, TopDocs topK)
    {
        int len = topK.scoreDocs.Length;
        if (!(len > 0))
            Debug.Fail("len>0");
        float maxScore = topK.scoreDocs[0].score;
        DummyArrays.Sort(topK.scoreDocs, Comparator.ComparingInt(((a) => a.doc)));
        int[] docs = new int[len];
        float[] scores = new float[len];
        for (int i = 0; i < len; i++)
        {
            docs[i] = topK.scoreDocs[i].doc;
            scores[i] = topK.scoreDocs[i].score;
        }

        int[] segmentStarts = FindSegmentStarts(reader.Leaves(), docs);
        return new DocAndScoreQuery(docs, scores, maxScore, segmentStarts, reader.GetContext().Id());
    }

    internal static int[] FindSegmentStarts(IList<LeafReaderContext> leaves, int[] docs)
    {
        int[] starts = new int[leaves.Count + 1];
        starts[starts.Length - 1] = docs.Length;
        if (starts.Length == 2)
        {
            return starts;
        }

        int resultIndex = 0;
        for (int i = 1; i < starts.Length - 1; i++)
        {
            int upper = leaves[i].docBase;
            resultIndex = DummyArrays.BinarySearch(docs, resultIndex, docs.Length, upper);
            if (resultIndex < 0)
            {
                resultIndex = -1 - resultIndex;
            }

            starts[i] = resultIndex;
        }

        return starts;
    }

    public override void Visit(QueryVisitor visitor)
    {
        if (visitor.AcceptField(field))
        {
            visitor.VisitLeaf(this);
        }
    }

    public override bool Equals(object o)
    {
        if (this == o)
            return true;
        if (o == null || GetType() != o.GetType())
            return false;
        AbstractKnnVectorQuery that = (AbstractKnnVectorQuery)(o);
        return k == that.k && Objects.Equals(field, that.field) && Objects.Equals(filter, that.filter);
    }

    public override int GetHashCode()
    {
        return Objects.Hash(field, k, filter);
    }

    /// <summary>
    /// </summary>
    /// <returns>the knn vector field where the knn vector search happens.</returns>
    public virtual string GetField()
    {
        return field;
    }

    /// <summary>
    /// </summary>
    /// <returns>the max number of results the KnnVector search returns.</returns>
    public virtual int GetK()
    {
        return k;
    }

    /// <summary>
    /// </summary>
    /// <returns>the filter that is executed before the KnnVector search happens. Only the results
    ///     accepted by this filter are returned by the KnnVector search.</returns>
    public virtual Query GetFilter()
    {
        return filter;
    }

    /// <summary>
    /// Caches the results of a KnnVector search: a list of docs and their scores
    /// </summary>
    internal class DocAndScoreQuery : Query
    {
        private readonly int[] docs;
        private readonly float[] scores;
        private readonly float maxScore;
        private readonly int[] segmentStarts;
        private readonly object contextIdentity;
        /// <summary>
        /// Constructor
        /// </summary>
        /// <param name = "docs">the global docids of documents that match, in ascending order</param>
        /// <param name = "scores">the scores of the matching documents</param>
        /// <param name = "segmentStarts">the indexes in docs and scores corresponding to the first matching
        ///     document in each segment. If a segment has no matching documents, it should be assigned
        ///     the index of the next segment that does. There should be a final entry that is always
        ///     docs.length-1.</param>
        /// <param name = "contextIdentity">an object identifying the reader context that was used to build this
        ///     query</param>
        internal DocAndScoreQuery(int[] docs, float[] scores, float maxScore, int[] segmentStarts, object contextIdentity)
        {
            this.docs = docs;
            this.scores = scores;
            this.maxScore = maxScore;
            this.segmentStarts = segmentStarts;
            this.contextIdentity = contextIdentity;
        }

        public override Weight CreateWeight(IndexSearcher searcher, ScoreMode scoreMode, float boost)
        {
            if (searcher.GetIndexReader().GetContext().Id() != contextIdentity)
            {
                throw new InvalidOperationException("This DocAndScore query was created by a different reader");
            }

            return new AnonymousWeight(this, this, boost);
        }

        private sealed class AnonymousDocIdSetIterator : DocIdSetIterator
        {
            public override int DocID()
            {
                return DocIdNoShadow();
            }

            public override int NextDoc()
            {
                if (upTo == -1)
                {
                    upTo = lower;
                }
                else
                {
                    ++upTo;
                }

                return DocIdNoShadow();
            }

            public override int Advance(int target)
            {
                return SlowAdvance(target);
            }

            public override long Cost()
            {
                return upper - lower;
            }
        }

        private sealed class AnonymousScorer : Scorer
        {
            internal readonly int lower = this.pclass.segmentStarts[context.ord];
            internal readonly int upper = this.pclass.segmentStarts[context.ord + 1];
            internal int upTo = -1;
            public override DocIdSetIterator GetEnumerator()
            {
                return new AnonymousDocIdSetIterator();
            }

            public override float GetMaxScore(int docId)
            {
                return this.pclass.maxScore * boost;
            }

            public override float Score()
            {
                return this.pclass.scores[upTo] * boost;
            }

            /// <summary>
            /// move the implementation of docID() into a differently-named method so we can call
            /// it from DocIDSetIterator.docID() even though this class is anonymous
            /// </summary>
            /// <returns>the current docid</returns>
            private int DocIdNoShadow()
            {
                if (upTo == -1)
                {
                    return -1;
                }

                if (upTo >= upper)
                {
                    return NO_MORE_DOCS;
                }

                return this.pclass.docs[upTo] - context.docBase;
            }

            public override int DocID()
            {
                return DocIdNoShadow();
            }

            private readonly AnonymousWeight pclass;
            private readonly LeafReaderContext context;
            public AnonymousScorer(AnonymousWeight pclass, LeafReaderContext context)
            {
                this.pclass = pclass;
                this.context = context;
            }
        }

        private sealed class AnonymousWeight : Weight
        {
            public override Explanation Explain(LeafReaderContext context, int doc)
            {
                int found = DummyArrays.BinarySearch(this.pclass.docs, doc + context.docBase);
                if (found < 0)
                {
                    return Explanation.NoMatch("not in top " + this.pclass.docs.length + " docs");
                }

                return Explanation.Match(this.pclass.scores[found] * boost, "within top " + this.pclass.docs.length + " docs");
            }

            public override int Count(LeafReaderContext context)
            {
                return this.pclass.segmentStarts[context.ord + 1] - this.pclass.segmentStarts[context.ord];
            }

            public override ScorerSupplier ScorerSupplier(LeafReaderContext context)
            {
                if (this.pclass.segmentStarts[context.ord] == this.pclass.segmentStarts[context.ord + 1])
                {
                    return null;
                }

                var scorer = new AnonymousScorer(this, context);
                return new DefaultScorerSupplier(scorer);
            }

            public override bool IsCacheable(LeafReaderContext ctx)
            {
                return true;
            }

            private readonly Org.Apache.Lucene.Search.Query query;
            private readonly DocAndScoreQuery pclass;
            private readonly float boost;
            public AnonymousWeight(Org.Apache.Lucene.Search.Query query, DocAndScoreQuery pclass, float boost) : base(query)
            {
                this.pclass = pclass;
                this.boost = boost;
            }
        }

        public override string ToString(string field)
        {
            return "DocAndScoreQuery[" + docs[0] + ",...][" + scores[0] + ",...]," + maxScore;
        }

        public override void Visit(QueryVisitor visitor)
        {
            visitor.VisitLeaf(this);
        }

        public override bool Equals(object obj)
        {
            if (SameClassAs(obj) == false)
            {
                return false;
            }

            return contextIdentity == ((DocAndScoreQuery)(obj)).contextIdentity && DummyArrays.Equals(docs, ((DocAndScoreQuery)(obj)).docs) && DummyArrays.Equals(scores, ((DocAndScoreQuery)(obj)).scores);
        }

        public override int GetHashCode()
        {
            return Objects.Hash(ClassHash(), contextIdentity, DummyArrays.GetHashCode(docs), DummyArrays.GetHashCode(scores));
        }
    }
}
