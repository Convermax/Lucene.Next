using static Lucene.Codecs.Lucene99.Lucene99HnswVectorsFormat;
using static Lucene.Search.AbstractVectorSimilarityQuery;
using static Lucene.Search.DocIdSetIterator;
using Lucene.Codecs.Lucene99;
using Lucene.Document;
using Lucene.Index;
using Lucene.Search.Knn;
using Lucene.Store;
using Lucene.Tests.Index;
using Lucene.Tests.Util;
using Lucene.Util.Hnsw;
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

using static System.MatcherAssert.Matchers;
namespace Lucene.Search;
[LuceneTestCase.SuppressCodecs("SimpleText")]
public abstract class BaseVectorSimilarityQueryTestCase<V, F, Q> : LuceneTestCase
    where F: Field
    where Q: AbstractVectorSimilarityQuery
{
    internal string vectorField, idField;
    internal VectorSimilarityFunction function;
    internal int numDocs, dim;

    public BaseVectorSimilarityQueryTestCase()
    {
        SetUp();
    }
    internal abstract V GetRandomVector(int dim);
    internal abstract float Compare(V vector1, V vector2);
    internal abstract bool CheckEquals(V vector1, V vector2);
    internal abstract F GetVectorField(string name, V vector, VectorSimilarityFunction function);
    internal abstract Q GetVectorQuery(string field, V vector, float resultSimilarity, float decay, Query filter);
    internal abstract Q GetVectorQuery(string field, V vector, float resultSimilarity, float decay, Query filter, KnnSearchStrategy searchStrategy);
    internal abstract Q GetThrowingVectorQuery(string field, V vector, float resultSimilarity, float decay, Query filter);
    public virtual void TestEquals()
    {
        string field1 = "f1", field2 = "f2";
        V vector1 = GetRandomVector(dim);
        V vector2;
        do
        {
            vector2 = GetRandomVector(dim);
        }
        while (CheckEquals(vector1, vector2));
        float resultSimilarity1 = 0.4F, resultSimilarity2 = 0.5F;
        float decay1 = 0.5F, decay2 = 0.6F;
        Query filter1 = new TermQuery(new Term("t1", "v1"));
        Query filter2 = new TermQuery(new Term("t2", "v2"));
        Query query = GetVectorQuery(field1, vector1, resultSimilarity1, decay1, filter1);
        // Everything is equal
        AssertEquals(query, GetVectorQuery(field1, vector1, resultSimilarity1, decay1, filter1));
        // Null check
        AssertNotEquals(null, query);
        // Different field
        AssertNotEquals(query, GetVectorQuery(field2, vector1, resultSimilarity1, decay1, filter1));
        // Different vector
        AssertNotEquals(query, GetVectorQuery(field1, vector2, resultSimilarity1, decay1, filter1));
        // Different decay
        AssertNotEquals(query, GetVectorQuery(field1, vector1, resultSimilarity1, decay2, filter1));
        // Different resultSimilarity
        AssertNotEquals(query, GetVectorQuery(field1, vector1, resultSimilarity2, decay1, filter1));
        // Different filter
        AssertNotEquals(query, GetVectorQuery(field1, vector1, resultSimilarity1, decay1, filter2));
    }

    public virtual void TestEqualsWithSearchStrategy()
    {
        string field = "f";
        V vector = GetRandomVector(dim);
        float resultSimilarity = 0.4F;
        float decay = 0.5F;
        Query filter = new TermQuery(new Term("t", "v"));
        KnnSearchStrategy strategyA = new KnnSearchStrategy.Hnsw(10);
        KnnSearchStrategy strategyB = new KnnSearchStrategy.Hnsw(20);
        Q queryA = GetVectorQuery(field, vector, resultSimilarity, decay, filter, strategyA);
        Q queryB = GetVectorQuery(field, vector, resultSimilarity, decay, filter, strategyB);
        Q queryADup = GetVectorQuery(field, vector, resultSimilarity, decay, filter, strategyA);
        // Queries with the same non-default strategy are equal.
        AssertEquals(queryA, queryADup);
        AssertEquals(queryA.GetHashCode(), queryADup.GetHashCode());
        // Queries that differ only in strategy are not equal.
        AssertNotEquals(queryA, queryB);
        // Query with default strategy is not equal to one with non-default strategy.
        Q queryDefault = GetVectorQuery(field, vector, resultSimilarity, decay, filter);
        AssertNotEquals(queryDefault, queryA);
    }

    public virtual void TestGetSearchStrategy()
    {
        string field = "f";
        V vector = GetRandomVector(dim);
        KnnSearchStrategy strategy = new KnnSearchStrategy.Hnsw(42);
        // Default strategy is exposed via getter.
        AbstractVectorSimilarityQuery defaultQuery = GetVectorQuery(field, vector, 0.4F, 0.5F, null);
        AssertEquals(AbstractVectorSimilarityQuery.DEFAULT_STRATEGY, defaultQuery.GetSearchStrategy());
        // Custom strategy is propagated through to the getter.
        AbstractVectorSimilarityQuery customQuery = GetVectorQuery(field, vector, 0.4F, 0.5F, null, strategy);
        AssertSame(strategy, customQuery.GetSearchStrategy());
    }

    public virtual void TestNullSearchStrategyDefaultsToDefault()
    {
        string field = "f";
        V vector = GetRandomVector(dim);
        Q query = GetVectorQuery(field, vector, 0.4F, 0.5F, null, null);
        AssertSame(AbstractVectorSimilarityQuery.DEFAULT_STRATEGY, query.GetSearchStrategy());
    }

    /// <summary>
    /// Verify that the {@link KnnSearchStrategy} supplied to the query is propagated through the
    /// {@code KnnCollectorManager} into the {@link VectorSimilarityCollector} that performs the
    /// search. This is a contract-level check on the query → manager → collector wiring and does not
    /// depend on which callbacks the underlying graph search happens to invoke. The manager produced
    /// by {@code AbstractVectorSimilarityQuery#getKnnCollectorManager()} ignores its strategy and
    /// {@code LeafReaderContext} arguments (it pins the strategy to the query's own at construction
    /// time), so this test does not need a real index.
    /// </summary>
    public virtual void TestSearchStrategyReachesCollector()
    {
        KnnSearchStrategy strategy = new KnnSearchStrategy.Hnsw(7);
        Q query = GetVectorQuery("field", GetRandomVector(dim), 0.5F, 0.5F, null, strategy);
        KnnCollector collector = query.GetKnnCollectorManager().NewCollector(int.MaxValue, null, null);
        AssertSame(strategy, collector.GetSearchStrategy());
    }

    public virtual void TestIllegalParams()
    {
        ExpectThrows(typeof(ArgumentException), (() => GetVectorQuery(vectorField, GetRandomVector(dim), Float.NaN, DEFAULT_DECAY, null)));
        ExpectThrows(typeof(ArgumentException), (() => GetVectorQuery(vectorField, GetRandomVector(dim), 0F, Float.NaN, null)));
        ExpectThrows(typeof(ArgumentException), (() => GetVectorQuery(vectorField, GetRandomVector(dim), 0F, MathUtils.NextDown(DECAY_MAX_APPROXIMATION), null)));
        ExpectThrows(typeof(ArgumentException), (() => GetVectorQuery(vectorField, GetRandomVector(dim), 0F, MathUtils.NextUp(DECAY_MAX_QUALITY), null)));
    }

    public virtual void TestEmptyIndex()
    {
        // Do not index any vectors
        numDocs = 0;
        using (Lucene.Store.Directory indexStore = GetIndexStore(GetRandomVectors(numDocs, dim)))
        using (IndexReader reader = DirectoryReader.Open(indexStore))
        {
            IndexSearcher searcher = NewSearcher(reader);
            Query query = GetVectorQuery(vectorField, GetRandomVector(dim), Float.NEGATIVE_INFINITY, DECAY_MAX_QUALITY, null);
            // Check that no vectors are found
            AssertEquals(0, searcher.Count(query));
        }
    }

    public virtual void TestExtremes()
    {
        using (Lucene.Store.Directory indexStore = GetIndexStore(GetRandomVectors(numDocs, dim)))
        using (IndexReader reader = DirectoryReader.Open(indexStore))
        {
            IndexSearcher searcher = NewSearcher(reader);
            AssumeTrue("graph is disconnected", HnswUtil.GraphIsRooted(reader, vectorField));
            // All vectors are above -Infinity
            Query query1 = GetVectorQuery(vectorField, GetRandomVector(dim), Float.NEGATIVE_INFINITY, DECAY_MAX_QUALITY, null);
            // Check that all vectors are found
            AssertEquals(numDocs, searcher.Count(query1));
            // No vectors are above +Infinity
            Query query2 = GetVectorQuery(vectorField, GetRandomVector(dim), Float.POSITIVE_INFINITY, DECAY_MAX_QUALITY, null);
            // Check that no vectors are found
            AssertEquals(0, searcher.Count(query2));
        }
    }

    public virtual void TestRandomFilter()
    {
        // Filter a sub-range from 0 to numDocs
        int startIndex = Random().NextInt(numDocs);
        int endIndex = Random().NextInt(startIndex, numDocs);
        Query filter = IntField.NewRangeQuery(idField, startIndex, endIndex);
        using (Lucene.Store.Directory indexStore = GetIndexStore(GetRandomVectors(numDocs, dim)))
        using (IndexReader reader = DirectoryReader.Open(indexStore))
        {
            AssumeTrue("graph is disconnected", HnswUtil.GraphIsRooted(reader, vectorField));
            IndexSearcher searcher = NewSearcher(reader);
            Query query = GetVectorQuery(vectorField, GetRandomVector(dim), Float.NEGATIVE_INFINITY, DECAY_MAX_QUALITY, filter);
            ScoreDoc[] scoreDocs = searcher.Search(query, numDocs).scoreDocs;
            foreach (ScoreDoc scoreDoc in scoreDocs)
            {
                int id = GetId(searcher, scoreDoc.doc);
                // Check that returned document is in selected range
                AssertTrue(id >= startIndex && id <= endIndex);
            }

            // Check that all filtered vectors are found
            AssertEquals(endIndex - startIndex + 1, scoreDocs.Length);
        }
    }

    public virtual void TestFilterWithNoMatches()
    {
        using (Lucene.Store.Directory indexStore = GetIndexStore(GetRandomVectors(numDocs, dim)))
        using (IndexReader reader = DirectoryReader.Open(indexStore))
        {
            IndexSearcher searcher = NewSearcher(reader);
            // Non-existent field
            Query filter1 = new TermQuery(new Term("random_field", "random_value"));
            Query query1 = GetVectorQuery(vectorField, GetRandomVector(dim), Float.NEGATIVE_INFINITY, DECAY_MAX_QUALITY, filter1);
            // Check that no vectors are found
            AssertEquals(0, searcher.Count(query1));
            // Field exists, but value of -1 is not indexed
            Query filter2 = IntField.NewExactQuery(idField, -1);
            Query query2 = GetVectorQuery(vectorField, GetRandomVector(dim), Float.NEGATIVE_INFINITY, DECAY_MAX_QUALITY, filter2);
            // Check that no vectors are found
            AssertEquals(0, searcher.Count(query2));
        }
    }

    public virtual void TestDimensionMismatch()
    {
        // Different dimension
        int newDim = AtLeast(dim + 1);
        using (Lucene.Store.Directory indexStore = GetIndexStore(GetRandomVectors(numDocs, dim)))
        using (IndexReader reader = DirectoryReader.Open(indexStore))
        {
            IndexSearcher searcher = NewSearcher(reader);
            Query query = GetVectorQuery(vectorField, GetRandomVector(newDim), Float.NEGATIVE_INFINITY, DECAY_MAX_QUALITY, null);
            // Check that an exception for differing dimensions is thrown
            ArgumentException e = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() => searcher.Count(query)));
            AssertEquals(String.Format(Locale.ROOT, "vector query dimension: {0} differs from field dimension: {1}", newDim, dim), e.GetMessage());
        }
    }

    public virtual void TestNonVectorsField()
    {
        using (Lucene.Store.Directory indexStore = GetIndexStore(GetRandomVectors(numDocs, dim)))
        using (IndexReader reader = DirectoryReader.Open(indexStore))
        {
            IndexSearcher searcher = NewSearcher(reader);
            // Non-existent field
            Query query1 = GetVectorQuery("random_field", GetRandomVector(dim), Float.NEGATIVE_INFINITY, DECAY_MAX_QUALITY, null);
            AssertEquals(0, searcher.Count(query1));
            // Indexed as int field
            Query query2 = GetVectorQuery(idField, GetRandomVector(dim), Float.NEGATIVE_INFINITY, DECAY_MAX_QUALITY, null);
            AssertEquals(0, searcher.Count(query2));
        }
    }

    public virtual void TestSomeDeletes()
    {
        // Delete a sub-range from 0 to numDocs
        int startIndex = Random().NextInt(numDocs);
        int endIndex = Random().NextInt(startIndex, numDocs);
        Query delete = IntField.NewRangeQuery(idField, startIndex, endIndex);
        using (Lucene.Store.Directory indexStore = GetIndexStore(GetRandomVectors(numDocs, dim)))
        using (Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(indexStore, NewIndexWriterConfig()))
        {
            w.DeleteDocuments(delete);
            w.Commit();
            using (IndexReader reader = DirectoryReader.Open(indexStore))
            {
                AssumeTrue("graph is disconnected", HnswUtil.GraphIsRooted(reader, vectorField));
                IndexSearcher searcher = NewSearcher(reader);
                Query query = GetVectorQuery(vectorField, GetRandomVector(dim), Float.NEGATIVE_INFINITY, DECAY_MAX_QUALITY, null);
                ScoreDoc[] scoreDocs = searcher.Search(query, numDocs).scoreDocs;
                foreach (ScoreDoc scoreDoc in scoreDocs)
                {
                    int id = GetId(searcher, scoreDoc.doc);
                    // Check that returned document is not deleted
                    AssertThat(id, Either(LessThan(startIndex)).Or(GreaterThan(endIndex)));
                }

                // Check that all live docs are returned
                AssertEquals(numDocs - endIndex + startIndex - 1, scoreDocs.Length);
            }
        }
    }

    public virtual void TestAllDeletes()
    {
        using (Lucene.Store.Directory dir = GetIndexStore(GetRandomVectors(numDocs, dim)))
        using (Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig()))
        {
            // Delete all documents
            w.DeleteDocuments(MatchAllDocsQuery.INSTANCE);
            w.Commit();
            using (IndexReader reader = DirectoryReader.Open(dir))
            {
                IndexSearcher searcher = NewSearcher(reader);
                Query query = GetVectorQuery(vectorField, GetRandomVector(dim), Float.NEGATIVE_INFINITY, DECAY_MAX_QUALITY, null);
                // Check that no vectors are found
                AssertEquals(0, searcher.Count(query));
            }
        }
    }

    public virtual void TestBoostQuery()
    {
        // Define the boost and allowed delta
        float boost = Random().NextFloat(5, 10);
        float delta = 1E-3F;
        using (Lucene.Store.Directory indexStore = GetIndexStore(GetRandomVectors(numDocs, dim)))
        using (IndexReader reader = DirectoryReader.Open(indexStore))
        {
            IndexSearcher searcher = NewSearcher(reader);
            Query query1 = GetVectorQuery(vectorField, GetRandomVector(dim), Float.NEGATIVE_INFINITY, DECAY_MAX_QUALITY, null);
            ScoreDoc[] scoreDocs1 = searcher.Search(query1, numDocs).scoreDocs;
            Query query2 = new BoostQuery(query1, boost);
            ScoreDoc[] scoreDocs2 = searcher.Search(query2, numDocs).scoreDocs;
            // Check that original scores and boosted scores are equal considering the delta to account
            // for floating point precision limitations. Don't take the exact result order into
            // consideration as for small original scores with tiny differences
            // the boosted scores can be become the same, which might affect the result order.
            AssertEquals(scoreDocs1.Length, scoreDocs2.Length);
            for (int i = 0; i < scoreDocs1.Length; i++)
            {
                int idx = i;
                Optional<ScoreDoc> boostedDoc = DummyArrays.Stream(scoreDocs2).Filter(((d) => d.doc == scoreDocs1[idx].doc)).FindFirst();
                AssertTrue(boostedDoc.IsPresent());
                AssertEquals(boost * scoreDocs1[i].score, boostedDoc.Get().score, delta);
            }
        }
    }

    internal virtual void TestVectorsAboveSimilarity()
    {
        // Pick number of docs to accept
        int numAccepted = Random().NextInt(numDocs / 3, numDocs / 2);
        float delta = 1E-3F;
        V[] vectors = GetRandomVectors(numDocs, dim);
        V queryVector = GetRandomVector(dim);
        // Find score above which we get (at least) numAccepted vectors
        float resultSimilarity = GetSimilarity(vectors, queryVector, numAccepted);
        // Cache scores of vectors
        Dictionary<int, float> scores = new Dictionary<int, float>();
        for (int i = 0; i < numDocs; i++)
        {
            float score = Compare(queryVector, vectors[i]);
            if (score >= resultSimilarity)
            {
                scores.Put(i, score);
            }
        }

        // TODO test with random codec params via getIndexStore(vectors);
        // this is challenging because scores will vary in a quantized index
        // and precomputing as above will not be accurate
        using (Lucene.Store.Directory indexStore = GetStableIndexStore(vectors))
        using (IndexReader reader = DirectoryReader.Open(indexStore))
        {
            IndexSearcher searcher = NewSearcher(reader);
            Query query = GetVectorQuery(vectorField, queryVector, resultSimilarity, DECAY_MAX_QUALITY, null);
            ScoreDoc[] scoreDocs = searcher.Search(query, numDocs).scoreDocs;
            foreach (ScoreDoc scoreDoc in scoreDocs)
            {
                int id = GetId(searcher, scoreDoc.doc);
                // Check that the collected result is above accepted similarity
                AssertTrue(scores.ContainsKey(id));
                // Check that the score is correct
                AssertEquals(scores[id], scoreDoc.score, delta);
            }

            // Check that all results are collected
            AssertEquals(scores.Count, scoreDocs.Length);
        }
    }

    public virtual void TestFallbackToExact()
    {
        // Restrictive filter, along with similarity to visit a large number of nodes
        int numFiltered = numDocs / 5;
        int targetVisited = numDocs;
        V[] vectors = GetRandomVectors(numDocs, dim);
        V queryVector = GetRandomVector(dim);
        float resultSimilarity = GetSimilarity(vectors, queryVector, targetVisited);
        Query filter = IntField.NewSetQuery(idField, GetFiltered(numFiltered));
        using (Lucene.Store.Directory indexStore = GetIndexStore(vectors))
        using (IndexReader reader = DirectoryReader.Open(indexStore))
        {
            IndexSearcher searcher = NewSearcher(reader);
            Query query = GetThrowingVectorQuery(vectorField, queryVector, resultSimilarity, DECAY_MAX_APPROXIMATION, filter);
            // Falls back to exact search, even with DECAY_MAX_APPROXIMATION
            ExpectThrows(typeof(NotSupportedException), (() => searcher.Count(query)));
            Query exactQuery = GetThrowingVectorQuery(vectorField, queryVector, Float.NEGATIVE_INFINITY, DECAY_MAX_QUALITY, null);
            // Exact search should be used directly with DECAY_MAX_QUALITY
            ExpectThrows(typeof(NotSupportedException), (() => searcher.Count(exactQuery)));
        }
    }

    [Monster("indexes and searches a large number of vectors")]
    public virtual void TestApproximate()
    {
        numDocs = 1000;
        // Non-restrictive filter, along with similarity to visit a small number of nodes
        int numFiltered = numDocs - 1;
        int targetVisited = Random().NextInt(1, numFiltered / 10);
        V[] vectors = GetRandomVectors(numDocs, dim);
        V queryVector = GetRandomVector(dim);
        float resultSimilarity = GetSimilarity(vectors, queryVector, targetVisited);
        Query filter = IntField.NewSetQuery(idField, GetFiltered(numFiltered));
        using (Lucene.Store.Directory indexStore = GetIndexStore(vectors))
        using (Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(indexStore, NewIndexWriterConfig().SetCodec(TestUtil.AlwaysKnnVectorsFormat(new Lucene99HnswVectorsFormat(DEFAULT_MAX_CONN, DEFAULT_BEAM_WIDTH, 0)))))
        {
            // Force merge because smaller segments have few filtered docs and often fall back to exact
            // search, making this test flaky
            w.ForceMerge(1);
            w.Commit();
            using (IndexReader reader = DirectoryReader.Open(indexStore))
            {
                IndexSearcher searcher = NewSearcher(reader);
                // Use DECAY_MAX_APPROXIMATION to avoid fallback to exact search
                Query query = GetThrowingVectorQuery(vectorField, queryVector, resultSimilarity, DECAY_MAX_APPROXIMATION, filter);
                // Does not fall back to exact search
                AssertTrue(searcher.Count(query) <= numFiltered);
            }
        }
    }

    /// <summary>
    /// Test that the query times out correctly.
    /// </summary>
    public virtual void TestTimeout()
    {
        V[] vectors = GetRandomVectors(numDocs, dim);
        V queryVector = GetRandomVector(dim);
        using (Lucene.Store.Directory indexStore = GetIndexStore(vectors))
        using (IndexReader reader = DirectoryReader.Open(indexStore))
        {
            AssumeTrue("graph is fully reachable", HnswUtil.GraphIsRooted(reader, vectorField));
            IndexSearcher searcher = NewSearcher(reader);
            // This query is cacheable, explicitly prevent it
            searcher.SetQueryCache(null);
            // Use Math.nextDown(DECAY_MAX_QUALITY) to ensure approximate graph search is used,
            // since DECAY_MAX_QUALITY now triggers exact search which bypasses graph traversal
            float highQualityNoExact = MathUtils.NextDown(DECAY_MAX_QUALITY);
            Query query = new CountingQuery(GetVectorQuery(vectorField, queryVector, Float.NEGATIVE_INFINITY, highQualityNoExact, null));
            // Expect some results without timeout
            AssertEquals(numDocs, searcher.Count(query));
            // Immediately timeout
            searcher.SetTimeout((() => true));
            // Expect no results with the timeout
            AssertEquals(0, searcher.Count(query));
            // Do not score all docs
            searcher.SetTimeout(new CountingQueryTimeout(numDocs - 1).ShouldExit);
            int count = searcher.Count(query);
            AssertTrue("0 < count=" + count + " < numDocs=" + numDocs, count > 0 && count < numDocs); // Expect partial results
            // Test timeout with filter
            int numFiltered = Random().NextInt(numDocs / 2, numDocs);
            Query filter = IntField.NewSetQuery(idField, GetFiltered(numFiltered));
            Query filteredQuery = new CountingQuery(GetVectorQuery(vectorField, queryVector, Float.NEGATIVE_INFINITY, highQualityNoExact, filter));
            // Set a timeout which is never met
            searcher.SetTimeout((() => false));
            AssertEquals(numFiltered, searcher.Count(filteredQuery));
            searcher.SetTimeout(new CountingQueryTimeout(numFiltered - 1).ShouldExit);// Timeout before scoring all filtered docs
            int filteredCount = searcher.Count(filteredQuery);
            AssertTrue("0 < filteredCount=" + filteredCount + " < numFiltered=" + numFiltered, filteredCount > 0 && filteredCount < numFiltered); // Expect partial results
        }
    }

    private float GetSimilarity(V[] vectors, V queryVector, int targetVisited)
    {
        AssertTrue(targetVisited >= 0 && targetVisited <= numDocs);
        if (targetVisited == 0)
        {
            return float.PositiveInfinity;
        }

        float[] scores = new float[numDocs];
        for (int i = 0; i < numDocs; i++)
        {
            scores[i] = Compare(queryVector, vectors[i]);
        }

        DummyArrays.Sort(scores);
        return scores[numDocs - targetVisited];
    }

    private int[] GetFiltered(int numFiltered)
    {
        HashSet<int> accepted = new HashSet<int>();
        for (int i = 0; i < numFiltered;)
        {
            int index = Random().NextInt(numDocs);
            if (!accepted.Contains(index))
            {
                accepted.Add(index);
                i++;
            }
        }

        return accepted.Stream().MapToInt(v=>v).ToArray();
    }

    private int GetId(IndexSearcher searcher, int doc)
    {
        return Objects.RequireNonNull(searcher.StoredFields().Document(doc).GetField(idField)).NumericValue().IntValue();
    }

    internal virtual V[] GetRandomVectors(int numDocs, int dim)
    {
        return (V[])(IntStream.Range(0, numDocs).MapToObj(((_) => GetRandomVector(dim))).ToArray());
    }

    internal Lucene.Store.Directory GetIndexStore(params V[] vectors)
    {
        Lucene.Store.Directory dir = NewDirectory();
        using (RandomIndexWriter writer = new RandomIndexWriter(Random(), dir, NewIndexWriterConfig().SetCodec(TestUtil.AlwaysKnnVectorsFormat(new Lucene99HnswVectorsFormat(DEFAULT_MAX_CONN, DEFAULT_BEAM_WIDTH, 0)))))
        {
            for (int i = 0; i < vectors.Length; ++i)
            {
                Lucene.Document.Document doc = new Lucene.Document.Document();
                doc.Add(GetVectorField(vectorField, vectors[i], function));
                doc.Add(new IntField(idField, i, Field.Store.YES));
                writer.AddDocument(doc);
            }
        }

        return dir;
    }

    [SafeVarargs]
    internal Lucene.Store.Directory GetStableIndexStore(params V[] vectors)
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriterConfig iwc = new Lucene.Index.IndexWriterConfig().SetCodec(TestUtil.GetDefaultCodec());
        using (Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(dir, iwc))
        {
            for (int i = 0; i < vectors.Length; ++i)
            {
                Lucene.Document.Document doc = new Lucene.Document.Document();
                doc.Add(GetVectorField(vectorField, vectors[i], function));
                doc.Add(new IntField(idField, i, Field.Store.YES));
                writer.AddDocument(doc);
            }
        }

        return dir;
    }

    private class CountingQueryTimeout/* : QueryTimeout*/
    {
        private int remaining;
        public CountingQueryTimeout(int count)
        {
            remaining = count;
        }

        public virtual bool ShouldExit()
        {
            if (remaining > 0)
            {
                remaining--;
                return false;
            }

            return true;
        }
    }

    /// <summary>
    /// A {@link Query} that emulates {@link Weight#count(LeafReaderContext)} by counting number of
    /// docs of underlying {@link Scorer#iterator()}. TODO: This is a workaround to count partial
    /// results of {@link #delegate} because {@link TimeLimitingBulkScorer} immediately discards
    /// results after timeout.
    /// </summary>
    private class CountingQuery : Query
    {
        private readonly Query @delegate;
        public CountingQuery(Query @delegate)
        {
            this.@delegate = @delegate;
        }

        public override Weight CreateWeight(IndexSearcher searcher, ScoreMode scoreMode, float boost)
        {
            return new AnonymousWeight(this, this, searcher, scoreMode, boost);
        }

        private sealed class AnonymousWeight : Weight
        {
            internal readonly Weight delegateWeight;
            public override Explanation Explain(LeafReaderContext context, int doc)
            {
                return delegateWeight.Explain(context, doc);
            }

            public override ScorerSupplier ScorerSupplier(LeafReaderContext context)
            {
                return delegateWeight.ScorerSupplier(context);
            }

            public override int Count(LeafReaderContext context)
            {
                Scorer scorer = Scorer(context);
                if (scorer == null)
                {
                    return 0;
                }

                int count = 0;
                DocIdSetIterator iterator = scorer.GetEnumerator();
                while (iterator.NextDoc() != NO_MORE_DOCS)
                {
                    count++;
                }

                return count;
            }

            public override bool IsCacheable(LeafReaderContext ctx)
            {
                return delegateWeight.IsCacheable(ctx);
            }

            private readonly Lucene.Search.Query query;
            private readonly CountingQuery pclass;
            private readonly IndexSearcher searcher;
            private readonly ScoreMode scoreMode;
            private readonly float boost;
            public AnonymousWeight(Lucene.Search.Query query, CountingQuery pclass, IndexSearcher searcher, ScoreMode scoreMode, float boost) : base(query)
            {
                this.pclass = pclass;
                this.searcher = searcher;
                this.scoreMode = scoreMode;
                this.boost = boost;
                delegateWeight = this.pclass.@delegate.CreateWeight(searcher, scoreMode, boost);
            }
        }

        public override string ToString(string field)
        {
            return String.Format(Locale.ROOT, "{0}[{1}]", GetType().GetSimpleName(), @delegate.ToString(field));
        }

        public override void Visit(QueryVisitor visitor)
        {
            visitor.VisitLeaf(this);
        }

        public override bool Equals(Query obj)
        {
            return SameClassAs(obj) && @delegate.Equals(((CountingQuery)(obj)).@delegate);
        }

        public override int GetHashCode()
        {
            return @delegate.GetHashCode();
        }
    }
}