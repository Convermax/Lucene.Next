using Org.Apache.Lucene.Index;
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
using Xunit;
using Xunit.Abstractions;

namespace Org.Apache.Lucene.Search;
internal abstract class AbstractVectorSimilarityQuery : Query
{
    protected readonly string field;
    protected readonly float traversalSimilarity, resultSimilarity;
    protected readonly Query filter;
    /// <summary>
    /// Search for all (approximate) vectors above a similarity threshold using {@link
    /// VectorSimilarityCollector}. If a filter is applied, it traverses as many nodes as the cost of
    /// the filter, and then falls back to exact search if results are incomplete.
    /// </summary>
    /// <param name = "field">a field that has been indexed as a vector field.</param>
    /// <param name = "traversalSimilarity">(lower) similarity score for graph traversal.</param>
    /// <param name = "resultSimilarity">(higher) similarity score for result collection.</param>
    /// <param name = "filter">a filter applied before the vector search.</param>
    internal AbstractVectorSimilarityQuery(string field, float traversalSimilarity, float resultSimilarity, Query filter)
    {
        if (traversalSimilarity > resultSimilarity)
        {
            throw new ArgumentException("traversalSimilarity should be <= resultSimilarity");
        }

        this.field = Objects.RequireNonNull(field, "field");
        this.traversalSimilarity = traversalSimilarity;
        this.resultSimilarity = resultSimilarity;
        this.filter = filter;
    }

    internal abstract VectorScorer CreateVectorScorer(LeafReaderContext context);
    protected abstract TopDocs ApproximateSearch(LeafReaderContext context, Bits acceptDocs, int visitLimit);
    public override Weight CreateWeight(IndexSearcher searcher, ScoreMode scoreMode, float boost)
    {
        return new AnonymousWeight(this, this, searcher, boost);
    }

    private sealed class AnonymousFilteredDocIdSetIterator : FilteredDocIdSetIterator
    {
        protected override bool Match(int doc)
        {
            return liveDocs == null || liveDocs[doc];
        }

        private readonly Org.Apache.Lucene.Search.DocIdSetIterator innerIter;
        private readonly Bits liveDocs;
        public AnonymousFilteredDocIdSetIterator(Org.Apache.Lucene.Search.DocIdSetIterator innerIter, Bits liveDocs) : base(innerIter)
        {
            this.liveDocs = liveDocs;
        }
    }

    private sealed class AnonymousWeight : Weight
    {
        internal readonly Weight filterWeight = this.pclass.filter == null ? null : searcher.CreateWeight(searcher.Rewrite(this.pclass.filter), ScoreMode.COMPLETE_NO_SCORES, 1);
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
            Scorer vectorSimilarityScorer;
            // If there is no filter
            if (filterWeight == null)
            {
                // Return exhaustive results
                TopDocs results = this.pclass.ApproximateSearch(context, liveDocs, int.MaxValue);
                if (results.scoreDocs.Length == 0)
                {
                    return null;
                }

                vectorSimilarityScorer = VectorSimilarityScorer.FromScoreDocs(this, boost, results.scoreDocs);
            }
            else
            {
                Scorer scorer = filterWeight.Scorer(context);
                if (scorer == null)
                {
                    // If the filter does not match any documents
                    return null;
                }

                Org.Apache.Lucene.Util.BitSet acceptDocs;
                if (liveDocs == null && scorer.GetEnumerator()is BitSetIterator bitSetIterator)
                {
                    // If there are no deletions, and matching docs are already cached
                    acceptDocs = bitSetIterator.GetBitSet();
                }
                else
                {
                    // Else collect all matching docs
                    FilteredDocIdSetIterator filtered = new AnonymousFilteredDocIdSetIterator(scorer.GetEnumerator(), liveDocs);
                    acceptDocs = BitSet.Of(filtered, leafReader.MaxDoc());
                }

                int cardinality = acceptDocs.Cardinality();
                if (cardinality == 0)
                {
                    // If there are no live matching docs
                    return null;
                }

                // Perform an approximate search
                TopDocs results = this.pclass.ApproximateSearch(context, acceptDocs, cardinality);
                // If the limit was exhausted
                if (results.totalHits.relation == TotalHits.Relation.GREATER_THAN_OR_EQUAL_TO)
                {
                    // Return a lazy-loading iterator
                    vectorSimilarityScorer = VectorSimilarityScorer.FromAcceptDocs(this, boost, this.pclass.CreateVectorScorer(context), new BitSetIterator(acceptDocs, cardinality), this.pclass.resultSimilarity);
                }
                else if (results.scoreDocs.Length == 0)
                {
                    return null;
                }
                else
                {
                    // Return an iterator over the collected results
                    vectorSimilarityScorer = VectorSimilarityScorer.FromScoreDocs(this, boost, results.scoreDocs);
                }
            }

            return new DefaultScorerSupplier(vectorSimilarityScorer);
        }

        public override bool IsCacheable(LeafReaderContext ctx)
        {
            return true;
        }

        private readonly Org.Apache.Lucene.Search.Query query;
        private readonly AbstractVectorSimilarityQuery pclass;
        private readonly IndexSearcher searcher;
        private readonly float boost;
        public AnonymousWeight(Org.Apache.Lucene.Search.Query query, AbstractVectorSimilarityQuery pclass, IndexSearcher searcher, float boost) : base(query)
        {
            this.pclass = pclass;
            this.searcher = searcher;
            this.boost = boost;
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
        return SameClassAs(o) && Objects.Equals(field, ((AbstractVectorSimilarityQuery)(o)).field) && Float.Compare(((AbstractVectorSimilarityQuery)(o)).traversalSimilarity, traversalSimilarity) == 0 && Float.Compare(((AbstractVectorSimilarityQuery)(o)).resultSimilarity, resultSimilarity) == 0 && Objects.Equals(filter, ((AbstractVectorSimilarityQuery)(o)).filter);
    }

    public override int GetHashCode()
    {
        return Objects.Hash(field, traversalSimilarity, resultSimilarity, filter);
    }

    private class VectorSimilarityScorer : Scorer
    {
        internal readonly DocIdSetIterator iterator;
        internal readonly float[] cachedScore;
        internal VectorSimilarityScorer(DocIdSetIterator iterator, float[] cachedScore)
        {
            this.iterator = iterator;
            this.cachedScore = cachedScore;
        }

        internal static VectorSimilarityScorer FromScoreDocs(Weight weight, float boost, ScoreDoc[] scoreDocs)
        {
            // Sort in ascending order of docid
            Arrays.Sort(scoreDocs, Comparator.ComparingInt(((scoreDoc) => scoreDoc.doc)));
            float[] cachedScore = new float[1];
            DocIdSetIterator iterator = new AnonymousDocIdSetIterator(this, scoreDocs, boost);
            return new VectorSimilarityScorer(iterator, cachedScore);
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
                else if (index >= scoreDocs.length)
                {
                    return NO_MORE_DOCS;
                }
                else
                {
                    this.pclass.cachedScore[0] = boost * scoreDocs[index].score;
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
                index = Arrays.BinarySearch(scoreDocs, new ScoreDoc(target, 0), Comparator.ComparingInt(((scoreDoc) => scoreDoc.doc)));
                if (index < 0)
                {
                    index = -1 - index;
                }

                return DocID();
            }

            public override long Cost()
            {
                return scoreDocs.length;
            }

            private readonly VectorSimilarityScorer pclass;
            private readonly ScoreDoc[] scoreDocs;
            private readonly float boost;
            public AnonymousDocIdSetIterator(VectorSimilarityScorer pclass, ScoreDoc[] scoreDocs, float boost)
            {
                this.pclass = pclass;
                this.scoreDocs = scoreDocs;
                this.boost = boost;
            }
        }

        internal static VectorSimilarityScorer FromAcceptDocs(Weight weight, float boost, VectorScorer scorer, DocIdSetIterator acceptDocs, float threshold)
        {
            if (scorer == null)
            {
                return null;
            }

            float[] cachedScore = new float[1];
            DocIdSetIterator vectorIterator = scorer.GetEnumerator();
            DocIdSetIterator conjunction = ConjunctionDISI.CreateConjunction(List.Of(vectorIterator, acceptDocs), List.Of());
            DocIdSetIterator iterator = new AnonymousFilteredDocIdSetIterator1(conjunction, this, scorer, boost, threshold);
            return new VectorSimilarityScorer(iterator, cachedScore);
        }

        private sealed class AnonymousFilteredDocIdSetIterator1 : FilteredDocIdSetIterator
        {
            protected override bool Match(int doc)
            {
                // Compute the dot product
                float score = scorer.Score();
                this.pclass.cachedScore[0] = score * boost;
                return score >= threshold;
            }

            private readonly Org.Apache.Lucene.Search.DocIdSetIterator conjunction;
            private readonly VectorSimilarityScorer pclass;
            private readonly VectorScorer scorer;
            private readonly float boost;
            private readonly float threshold;
            public AnonymousFilteredDocIdSetIterator1(Org.Apache.Lucene.Search.DocIdSetIterator conjunction, VectorSimilarityScorer pclass, VectorScorer scorer, float boost, float threshold) : base(conjunction)
            {
                this.conjunction = conjunction;
                this.pclass = pclass;
                this.scorer = scorer;
                this.boost = boost;
                this.threshold = threshold;
            }
        }

        public override int DocID()
        {
            return iterator.DocID();
        }

        public override DocIdSetIterator GetEnumerator()
        {
            return iterator;
        }

        public override float GetMaxScore(int upTo)
        {
            return Float.POSITIVE_INFINITY;
        }

        public override float Score()
        {
            return cachedScore[0];
        }
    }
}