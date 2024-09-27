using Lucene.Index;
using Lucene.Search.Knn;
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

namespace Lucene.Search;
public abstract class AbstractVectorSimilarityQuery : Query
{
    /// <summary>
    /// Default search strategy used by similarity-threshold vector queries. Uses {@code
    /// filteredSearchThreshold == 0}, which preserves this query's own filter-handling logic by never
    /// delegating to HNSW's built-in filtered-search short-circuit.
    /// </summary>
    internal static readonly KnnSearchStrategy.Hnsw DEFAULT_STRATEGY = new KnnSearchStrategy.Hnsw(0);
    internal static readonly float DECAY_MAX_APPROXIMATION = 0F;
    internal static readonly float DEFAULT_DECAY = 0.5F;
    internal static readonly float DECAY_MAX_QUALITY = 1F;
    protected readonly string field;
    protected readonly float resultSimilarity;
    protected readonly float decay;
    protected readonly Query filter;
    protected readonly KnnSearchStrategy searchStrategy;
    /// <summary>
    /// Search for all (approximate) vectors above a similarity threshold using {@link
    /// VectorSimilarityCollector}, with the {@linkplain #DEFAULT_STRATEGY default search strategy}. If
    /// a filter is applied, it traverses as many nodes as the cost of the filter, and then falls back
    /// to exact search if results are incomplete.
    /// </summary>
    /// <param name = "field">a field that has been indexed as a vector field.</param>
    /// <param name = "resultSimilarity">similarity score for result collection.</param>
    /// <param name = "decay">decay factor for graph traversal buffer.</param>
    /// <param name = "filter">a filter applied before the vector search.</param>
    internal AbstractVectorSimilarityQuery(string field, float resultSimilarity, float decay, Query filter) : this(field, resultSimilarity, decay, filter, DEFAULT_STRATEGY)
    {
    }

    /// <summary>
    /// Search for all (approximate) vectors above a similarity threshold using {@link
    /// VectorSimilarityCollector}, with a caller-supplied {@link KnnSearchStrategy}. If a filter is
    /// applied, it traverses as many nodes as the cost of the filter, and then falls back to exact
    /// search if results are incomplete.
    /// </summary>
    /// <param name = "field">a field that has been indexed as a vector field.</param>
    /// <param name = "resultSimilarity">similarity score for result collection.</param>
    /// <param name = "decay">decay factor for graph traversal buffer.</param>
    /// <param name = "filter">a filter applied before the vector search.</param>
    /// <param name = "searchStrategy">the {@link KnnSearchStrategy} to use during graph search. If {@code
    ///     null}, the {@linkplain #DEFAULT_STRATEGY default strategy} is used. The underlying format
    ///     may not support all strategies and is free to ignore the requested strategy.</param>
    internal AbstractVectorSimilarityQuery(string field, float resultSimilarity, float decay, Query filter, KnnSearchStrategy searchStrategy)
    {
        if (Float.IsNaN(resultSimilarity))
        {
            throw new ArgumentException("resultSimilarity must have a valid value; got " + resultSimilarity);
        }

        if (Float.IsNaN(decay))
        {
            throw new ArgumentException("decay must have a valid value; got " + decay);
        }
        else if (decay < DECAY_MAX_APPROXIMATION || decay > DECAY_MAX_QUALITY)
        {
            throw new ArgumentException("decay must lie in range [DECAY_MAX_APPROXIMATION = 0, DECAY_MAX_QUALITY = 1]; got " + decay);
        }

        this.field = Objects.RequireNonNull(field, "field");
        this.resultSimilarity = resultSimilarity;
        this.decay = decay;
        this.filter = filter;
        this.searchStrategy = searchStrategy == null ? DEFAULT_STRATEGY : searchStrategy;
    }

    /// <summary>
    /// Returns a {@link KnnCollectorManager} that always builds a {@link VectorSimilarityCollector}
    /// configured with this query's {@link #searchStrategy}.
    /// 
    /// <p>The manager's {@code strategy} and {@code LeafReaderContext} parameters are intentionally
    /// ignored: top-k queries may override the strategy on a per-search basis, but similarity-
    /// threshold queries pin the strategy to the query's own value at construction time so that {@link
    /// #equals} / {@link #getSearchStrategy()} remain a faithful description of search behavior.
    /// </summary>
    protected virtual KnnCollectorManager GetKnnCollectorManager()
    {
        return ((visitLimit, _, _) => new VectorSimilarityCollector(resultSimilarity, decay, visitLimit, searchStrategy));
    }

    /// <summary>
    /// </summary>
    /// <returns>the {@link KnnSearchStrategy} used during graph search.</returns>
    public virtual KnnSearchStrategy GetSearchStrategy()
    {
        return searchStrategy;
    }

    internal abstract VectorScorer CreateVectorScorer(LeafReaderContext context);
    protected abstract TopDocs ApproximateSearch(LeafReaderContext context, AcceptDocs acceptDocs, int visitLimit, KnnCollectorManager knnCollectorManager);
    public override Weight CreateWeight(IndexSearcher searcher, ScoreMode scoreMode, float boost)
    {
        return new AnonymousWeight(this, this, searcher, boost);
    }

    private sealed class AnonymousWeight : Weight
    {
        internal readonly Weight filterWeight = this.pclass.filter == null ? null : searcher.CreateWeight(searcher.Rewrite(this.pclass.filter), ScoreMode.COMPLETE_NO_SCORES, 1);
        internal readonly QueryTimeout queryTimeout = searcher.GetTimeout();
        internal readonly TimeLimitingKnnCollectorManager timeLimitingKnnCollectorManager = new TimeLimitingKnnCollectorManager(GetKnnCollectorManager(), queryTimeout);
        public override Explanation Explain(LeafReaderContext context, int doc)
        {
            if (filterWeight != null)
            {
                Scorer filterScorer = filterWeight.Scorer(context);
                if (filterScorer == null || filterScorer.GetEnumerator().Advance(doc) > doc)
                {
                    return Explanation.NoMatch("Doc does not match the filter");
                }
            }

            VectorScorer scorer = this.pclass.CreateVectorScorer(context);
            if (scorer == null)
            {
                return Explanation.NoMatch("Not indexed as the correct vector field");
            }

            DocIdSetIterator iterator = scorer.GetEnumerator();
            int docId = iterator.Advance(doc);
            if (docId == doc)
            {
                float score = scorer.Score();
                if (score >= this.pclass.resultSimilarity)
                {
                    return Explanation.Match(boost * score, "Score above threshold");
                }
                else
                {
                    return Explanation.NoMatch("Score below threshold");
                }
            }
            else
            {
                return Explanation.NoMatch("No vector found for doc");
            }
        }

        public override ScorerSupplier ScorerSupplier(LeafReaderContext context)
        {
            LeafReader leafReader = context.Reader();
            Bits liveDocs = leafReader.GetLiveDocs();
            // If there is no filter
            if (filterWeight == null)
            {
                if (this.pclass.decay == DECAY_MAX_QUALITY)
                {
                    // With DECAY_MAX_QUALITY, the intent is to find all vectors above
                    // resultSimilarity. The approximate graph search may miss nodes,
                    // so use exact search to guarantee completeness.
                    AcceptDocs acceptDocs = AcceptDocs.FromLiveDocs(liveDocs, leafReader.MaxDoc());
                    return VectorSimilarityScorerSupplier.FromAcceptDocs(boost, this.pclass.CreateVectorScorer(context), acceptDocs.GetEnumerator(), this.pclass.resultSimilarity);
                }

                // Return results via approximate graph search
                TopDocs results = this.pclass.ApproximateSearch(context, AcceptDocs.FromLiveDocs(liveDocs, leafReader.MaxDoc()), int.MaxValue, timeLimitingKnnCollectorManager);
                return VectorSimilarityScorerSupplier.FromScoreDocs(boost, results.scoreDocs);
            }
            else
            {
                AcceptDocs acceptDocs = AcceptDocs.FromIteratorSupplier((() =>
                {
                    Scorer scorer = filterWeight.Scorer(context);
                    if (scorer == null)
                    {
                        return DocIdSetIterator.Empty();
                    }
                    else
                    {
                        return scorer.GetEnumerator();
                    }
                }), liveDocs, leafReader.MaxDoc());
                int cardinality = acceptDocs.Cost();
                if (cardinality == 0)
                {
                    // If there are no live matching docs
                    return null;
                }

                if (this.pclass.decay == DECAY_MAX_QUALITY)
                {
                    // With DECAY_MAX_QUALITY, skip approximate search and go straight
                    // to exact search over the filtered docs.
                    return VectorSimilarityScorerSupplier.FromAcceptDocs(boost, this.pclass.CreateVectorScorer(context), acceptDocs.GetEnumerator(), this.pclass.resultSimilarity);
                }

                // Perform an approximate search
                TopDocs results = this.pclass.ApproximateSearch(context, acceptDocs, cardinality, timeLimitingKnnCollectorManager);
                if (results.totalHits.Relation() == TotalHits.Relation.EQUAL_TO || (queryTimeout != null && queryTimeout.ShouldExit()))
                {
                    // Return an iterator over the collected results
                    return VectorSimilarityScorerSupplier.FromScoreDocs(boost, results.scoreDocs);
                }
                else
                {
                    // Return a lazy-loading iterator
                    return VectorSimilarityScorerSupplier.FromAcceptDocs(boost, this.pclass.CreateVectorScorer(context), acceptDocs.GetEnumerator(), this.pclass.resultSimilarity);
                }
            }
        }

        public override bool IsCacheable(LeafReaderContext ctx)
        {
            return true;
        }

        private readonly Lucene.Search.Query query;
        private readonly AbstractVectorSimilarityQuery pclass;
        private readonly IndexSearcher searcher;
        private readonly float boost;
        public AnonymousWeight(Lucene.Search.Query query, AbstractVectorSimilarityQuery pclass, IndexSearcher searcher, float boost) : base(query)
        {
            this.pclass = pclass;
            this.searcher = searcher;
            this.boost = boost;
            filterWeight = this.pclass.filter == null ? null : searcher.CreateWeight(searcher.Rewrite(this.pclass.filter), ScoreMode.COMPLETE_NO_SCORES, 1);
        }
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
        return SameClassAs(o) && Objects.Equals(field, ((AbstractVectorSimilarityQuery)(o)).field) && Float.Compare(((AbstractVectorSimilarityQuery)(o)).resultSimilarity, resultSimilarity) == 0 && Float.Compare(((AbstractVectorSimilarityQuery)(o)).decay, decay) == 0 && Objects.Equals(filter, ((AbstractVectorSimilarityQuery)(o)).filter) && Objects.Equals(searchStrategy, ((AbstractVectorSimilarityQuery)(o)).searchStrategy);
    }

    public override int GetHashCode()
    {
        return Objects.Hash(field, resultSimilarity, decay, filter, searchStrategy);
    }

    private class VectorSimilarityScorerSupplier : ScorerSupplier
    {
        internal readonly DocIdSetIterator iterator;
        internal readonly float[] cachedScore;
        internal VectorSimilarityScorerSupplier(DocIdSetIterator iterator, float[] cachedScore)
        {
            this.iterator = iterator;
            this.cachedScore = cachedScore;
        }

        internal static VectorSimilarityScorerSupplier FromScoreDocs(float boost, ScoreDoc[] scoreDocs)
        {
            if (scoreDocs.Length == 0)
            {
                return null;
            }

            // Sort in ascending order of docid
            DummyArrays.Sort(scoreDocs, Comparator.ComparingInt<ScoreDoc, int>(((scoreDoc) => scoreDoc.doc)));
            float[] cachedScore = new float[1];
            DocIdSetIterator iterator = new AnonymousDocIdSetIterator(this, scoreDocs, boost);
            return new VectorSimilarityScorerSupplier(iterator, cachedScore);
        }

        private sealed class AnonymousDocIdSetIterator : DocIdSetIterator
        {
            internal int index = -1;
            public override int DocID()
            {
                if (index < 0)
                {
                    return -1;
                }
                else if (index >= scoreDocs.Length)
                {
                    return NO_MORE_DOCS;
                }
                else
                {
                    cachedScore[0] = boost * scoreDocs[index].score;
                    return scoreDocs[index].doc;
                }
            }

            public override int NextDoc()
            {
                index++;
                return DocID();
            }

            public override int Advance(int target)
            {
                index = DummyArrays.BinarySearch(scoreDocs, new ScoreDoc(target, 0), Comparator.ComparingInt<ScoreDoc, int>(((scoreDoc) => scoreDoc.doc)));
                if (index < 0)
                {
                    index = -1 - index;
                }

                return DocID();
            }

            public override long Cost()
            {
                return scoreDocs.Length;
            }

            private readonly VectorSimilarityScorerSupplier pclass;
            private readonly ScoreDoc[] scoreDocs;
            private readonly float boost;
            public AnonymousDocIdSetIterator(VectorSimilarityScorerSupplier pclass, ScoreDoc[] scoreDocs, float boost)
            {
                this.cachedScore = cachedScore;
                this.scoreDocs = scoreDocs;
                this.boost = boost;
            }
        }

        internal static VectorSimilarityScorerSupplier FromAcceptDocs(float boost, VectorScorer scorer, DocIdSetIterator acceptDocs, float threshold)
        {
            if (scorer == null)
            {
                return null;
            }

            float[] cachedScore = new float[1];
            DocIdSetIterator vectorIterator = scorer.GetEnumerator();
            DocIdSetIterator conjunction = ConjunctionDISI.CreateConjunction(List.Of(vectorIterator, acceptDocs), List.Of());
            DocIdSetIterator iterator = new AnonymousFilteredDocIdSetIterator(conjunction, this, vectorIterator, scorer, boost, threshold);
            return new VectorSimilarityScorerSupplier(iterator, cachedScore);
        }

        private sealed class AnonymousFilteredDocIdSetIterator : FilteredDocIdSetIterator
        {
            protected override bool Match(int doc)
            {
                // Advance the scorer
                if (!(doc == vectorIterator.DocID()))
                    Debug.Fail("doc==vectorIterator.DocID()");
                // Compute the dot product
                float score = scorer.Score();
                cachedScore[0] = score * boost;
                return score >= threshold;
            }

            private readonly Lucene.Search.DocIdSetIterator conjunction;
            private readonly VectorSimilarityScorerSupplier pclass;
            private readonly DocIdSetIterator vectorIterator;
            private readonly VectorScorer scorer;
            private readonly float boost;
            private readonly float threshold;
            public AnonymousFilteredDocIdSetIterator(Lucene.Search.DocIdSetIterator conjunction, VectorSimilarityScorerSupplier pclass, DocIdSetIterator vectorIterator, VectorScorer scorer, float boost, float threshold) : base(conjunction)
            {
                this.conjunction = conjunction;
                this.cachedScore = cachedScore;
                this.pclass = pclass;
                this.vectorIterator = vectorIterator;
                this.scorer = scorer;
                this.boost = boost;
                this.threshold = threshold;
            }
        }

        public override Scorer Get(long leadCost)
        {
            return new AnonymousScorer(this);
        }

        private sealed class AnonymousScorer : Scorer
        {
            public override int DocID()
            {
                return this.pclass.iterator.DocID();
            }

            public override DocIdSetIterator GetEnumerator()
            {
                return this.pclass.iterator;
            }

            public override float GetMaxScore(int upTo)
            {
                return Float.POSITIVE_INFINITY;
            }

            public override float Score()
            {
                return this.pclass.cachedScore[0];
            }

            private readonly VectorSimilarityScorerSupplier pclass;
            public AnonymousScorer(VectorSimilarityScorerSupplier pclass)
            {
                this.pclass = pclass;
            }
        }

        public override long Cost()
        {
            return iterator.Cost();
        }
    }
}