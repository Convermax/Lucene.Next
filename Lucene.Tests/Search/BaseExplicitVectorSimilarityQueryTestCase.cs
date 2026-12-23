using Lucene.Index;
using static Lucene.Tests.Index.AssertingLeafReader;
using Lucene.Tests.Util;
using Lucene.Codecs.Lucene99;
using static Lucene.Codecs.Lucene99.Lucene99HnswVectorsFormat;
using Lucene.Document;
using static Lucene.Search.DocIdSetIterator;
using Lucene.Store;
using Lucene.Tests.Index;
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

namespace Lucene.Search;
[Obsolete]
[LuceneTestCase.SuppressCodecs("SimpleText")]
public abstract class BaseExplicitVectorSimilarityQueryTestCase<V, F, Q> : LuceneTestCase
    where F : Lucene.Document.Field
    where Q : AbstractVectorSimilarityQuery
{
    internal string vectorField, idField;
    internal VectorSimilarityFunction function;
    internal int numDocs, dim;

    public BaseExplicitVectorSimilarityQueryTestCase()
    {
        SetUp();
    }

    internal abstract V GetRandomVector(int dim);

    internal abstract float Compare(V vector1, V vector2);

    internal abstract bool CheckEquals(V vector1, V vector2);

    internal abstract F GetVectorField(string name, V vector, VectorSimilarityFunction function);

    internal abstract Q GetVectorQuery(string field, V vector, float traversalSimilarity, float resultSimilarity, Query filter);

    internal abstract Q GetThrowingVectorQuery(string field, V vector, float traversalSimilarity, float resultSimilarity, Query filter);

    public void TestEquals()
    {
        string field1 = "f1", field2 = "f2";

        V vector1 = GetRandomVector(dim);
        V vector2;
        do
        {
            vector2 = GetRandomVector(dim);
        }
        while (CheckEquals(vector1, vector2));

        float traversalSimilarity1 = 0.3F, traversalSimilarity2 = 0.4F;
        float resultSimilarity1 = 0.4F, resultSimilarity2 = 0.5F;

        Query filter1 = new TermQuery(new Term("t1", "v1"));
        Query filter2 = new TermQuery(new Term("t2", "v2"));

        Query query = GetVectorQuery(field1, vector1, traversalSimilarity1, resultSimilarity1, filter1);

        // Everything is equal
        AssertEquals(query, GetVectorQuery(field1, vector1, traversalSimilarity1, resultSimilarity1, filter1));

        // Null check
        AssertNotEquals(query, null);

        // Different field
        AssertNotEquals(query, GetVectorQuery(field2, vector1, traversalSimilarity1, resultSimilarity1, filter1));

        // Different vector
        AssertNotEquals(query, GetVectorQuery(field1, vector2, traversalSimilarity1, resultSimilarity1, filter1));

        // Different traversalSimilarity
        AssertNotEquals(query, GetVectorQuery(field1, vector1, traversalSimilarity2, resultSimilarity1, filter1));

        // Different resultSimilarity
        AssertNotEquals(query, GetVectorQuery(field1, vector1, traversalSimilarity1, resultSimilarity2, filter1));

        // Different filter
        AssertNotEquals(query, GetVectorQuery(field1, vector1, traversalSimilarity1, resultSimilarity1, filter2));
    }

    public void TestEmptyIndex()
    {
        // Do not index any vectors
        numDocs = 0;

        using (Lucene.Store.Directory indexStore = GetIndexStore(GetRandomVectors(numDocs, dim)))
        using (IndexReader reader = DirectoryReader.Open(indexStore))
        {
            IndexSearcher searcher = NewSearcher(reader);

            Query query = GetVectorQuery(vectorField, GetRandomVector(dim), float.NegativeInfinity, float.NegativeInfinity, null);

            // Check that no vectors are found
            AssertEquals(0, searcher.Count(query));
        }
    }

    public void TestExtremes()
    {
        using (Lucene.Store.Directory indexStore = GetIndexStore(GetRandomVectors(numDocs, dim)))
        using (IndexReader reader = DirectoryReader.Open(indexStore))
        {
            IndexSearcher searcher = NewSearcher(reader);
            AssumeTrue("graph is disconnected", HnswUtil.GraphIsRooted(reader, vectorField));

            // All vectors are above -Infinity
            Query query1 = GetVectorQuery(vectorField, GetRandomVector(dim), float.NegativeInfinity, float.NegativeInfinity, null);

            // Check that all vectors are found
            AssertEquals(numDocs, searcher.Count(query1));

            // No vectors are above +Infinity
            Query query2 = GetVectorQuery(vectorField, GetRandomVector(dim), float.PositiveInfinity, float.PositiveInfinity, null);

            // Check that no vectors are found
            AssertEquals(0, searcher.Count(query2));
        }
    }

    public void TestRandomFilter()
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

            Query query = GetVectorQuery(vectorField, GetRandomVector(dim), float.NegativeInfinity, float.NegativeInfinity, filter);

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

    public void TestFilterWithNoMatches()
    {
        using (Lucene.Store.Directory indexStore = GetIndexStore(GetRandomVectors(numDocs, dim)))
        using (IndexReader reader = DirectoryReader.Open(indexStore))
        {
            IndexSearcher searcher = NewSearcher(reader);

            // Non-existent field
            Query filter1 = new TermQuery(new Term("random_field", "random_value"));
            Query query1 = GetVectorQuery(vectorField, GetRandomVector(dim), float.NegativeInfinity, float.NegativeInfinity, filter1);

            // Check that no vectors are found
            AssertEquals(0, searcher.Count(query1));

            // Field exists, but value of -1 is not indexed
            Query filter2 = IntField.NewExactQuery(idField, -1);
            Query query2 = GetVectorQuery(vectorField, GetRandomVector(dim), float.NegativeInfinity, float.NegativeInfinity, filter2);

            // Check that no vectors are found
            AssertEquals(0, searcher.Count(query2));
        }
    }

    public void TestDimensionMismatch()
    {
        // Different dimension
        int newDim = AtLeast(dim + 1);

        using (Lucene.Store.Directory indexStore = GetIndexStore(GetRandomVectors(numDocs, dim)))
        using (IndexReader reader = DirectoryReader.Open(indexStore))
        {
            IndexSearcher searcher = NewSearcher(reader);

            Query query = GetVectorQuery(vectorField, GetRandomVector(newDim), float.NegativeInfinity, float.NegativeInfinity, null);

            // Check that an exception for differing dimensions is thrown
            ArgumentException e = ExpectThrows<ArgumentException>(typeof(ArgumentException), () => searcher.Count(query));
            AssertEquals(String.Format(Locale.ROOT, "vector query dimension: {0} differs from field dimension: {1}", newDim, dim), e.GetMessage());
        }
    }

    public void TestNonVectorsField()
    {
        using (Lucene.Store.Directory indexStore = GetIndexStore(GetRandomVectors(numDocs, dim)))
        using (IndexReader reader = DirectoryReader.Open(indexStore))
        {
            IndexSearcher searcher = NewSearcher(reader);

            // Non-existent field
            Query query1 = GetVectorQuery("random_field", GetRandomVector(dim), float.NegativeInfinity, float.NegativeInfinity, null);
            AssertEquals(0, searcher.Count(query1));

            // Indexed as int field
            Query query2 = GetVectorQuery(idField, GetRandomVector(dim), float.NegativeInfinity, float.NegativeInfinity, null);
            AssertEquals(0, searcher.Count(query2));
        }
    }

    public void TestSomeDeletes()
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

                Query query = GetVectorQuery(vectorField, GetRandomVector(dim), float.NegativeInfinity, float.NegativeInfinity, null);

                ScoreDoc[] scoreDocs = searcher.Search(query, numDocs).scoreDocs;
                foreach (ScoreDoc scoreDoc in scoreDocs)
                {
                    int id = GetId(searcher, scoreDoc.doc);

                    // Check that returned document is not deleted
                    AssertFalse(id >= startIndex && id <= endIndex);
                }
                // Check that all live docs are returned
                AssertEquals(numDocs - endIndex + startIndex - 1, scoreDocs.Length);
            }
        }
    }

    public void TestAllDeletes()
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

                Query query = GetVectorQuery(vectorField, GetRandomVector(dim), float.NegativeInfinity, float.NegativeInfinity, null);

                // Check that no vectors are found
                AssertEquals(0, searcher.Count(query));
            }
        }
    }

    public void TestBoostQuery()
    {
        // Define the boost and allowed delta
        float boost = Random().NextFloat(5, 10);
        float delta = 1e-3F;

        using (Lucene.Store.Directory indexStore = GetIndexStore(GetRandomVectors(numDocs, dim)))
        using (IndexReader reader = DirectoryReader.Open(indexStore))
        {
            IndexSearcher searcher = NewSearcher(reader);

            Query query1 = GetVectorQuery(vectorField, GetRandomVector(dim), float.NegativeInfinity, float.NegativeInfinity, null);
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
                Optional<ScoreDoc> boostedDoc = DummyArrays.Stream(scoreDocs2).Filter(d => d.doc == scoreDocs1[idx].doc).FindFirst();

                AssertTrue(boostedDoc.IsPresent());
                AssertEquals(boost * scoreDocs1[i].score, boostedDoc.Get().score, delta);
            }
        }
    }

    public void TestVectorsAboveSimilarity()
    {
        // Pick number of docs to accept
        int numAccepted = Random().NextInt(numDocs / 3, numDocs / 2);
        float delta = 1e-3F;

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

        using (Lucene.Store.Directory indexStore = GetIndexStore(vectors))
        using (IndexReader reader = DirectoryReader.Open(indexStore))
        {
            IndexSearcher searcher = NewSearcher(reader);

            Query query = GetVectorQuery(vectorField, queryVector, float.NegativeInfinity, resultSimilarity, null);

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

    public void TestFallbackToExact()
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

            Query query = GetThrowingVectorQuery(vectorField, queryVector, resultSimilarity, resultSimilarity, filter);

            // Falls back to exact search
            ExpectThrows<NotSupportedException>(typeof(NotSupportedException), () => searcher.Count(query));
        }
    }

    public void TestApproximate()
    {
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

                Query query = GetThrowingVectorQuery(vectorField, queryVector, resultSimilarity, resultSimilarity, filter);

                // Does not fall back to exact search
                AssertTrue(searcher.Count(query) <= numFiltered);
            }
        }
    }

    /// <summary>
    /// Test that the query times out correctly.
    /// </summary>
    public void TestTimeout()
    {
        V[] vectors = GetRandomVectors(numDocs, dim);
        V queryVector = GetRandomVector(dim);

        using (Lucene.Store.Directory indexStore = GetIndexStore(vectors))
        using (IndexReader reader = DirectoryReader.Open(indexStore))
        {
            IndexSearcher searcher = NewSearcher(reader);

            // This query is cacheable, explicitly prevent it
            searcher.SetQueryCache(null);

            Query query = new CountingQuery(GetVectorQuery(vectorField, queryVector, float.NegativeInfinity, float.NegativeInfinity, null));

            AssertEquals(numDocs, searcher.Count(query)); // Expect some results without timeout

            searcher.SetTimeout(() => true); // Immediately timeout
            AssertEquals(0, searcher.Count(query)); // Expect no results with the timeout

            searcher.SetTimeout(new CountingQueryTimeout(numDocs - 1).ShouldExit); // Do not score all docs
            int count = searcher.Count(query);
            AssertTrue("0 < count=" + count + " < numDocs=" + numDocs, count > 0 && count < numDocs); // Expect partial results

            // Test timeout with filter
            int numFiltered = Random().NextInt(numDocs / 2, numDocs);
            Query filter = IntField.NewSetQuery(idField, GetFiltered(numFiltered));
            Query filteredQuery = new CountingQuery(GetVectorQuery(vectorField, queryVector, float.NegativeInfinity, float.NegativeInfinity, filter));

            searcher.SetTimeout(() => false); // Set a timeout which is never met
            AssertEquals(numFiltered, searcher.Count(filteredQuery));

            searcher.SetTimeout(new CountingQueryTimeout(numFiltered - 1).ShouldExit); // Timeout before scoring all filtered docs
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

        return accepted.ToArray();
    }

    private int GetId(IndexSearcher searcher, int doc)
    {
        return Objects.RequireNonNull(searcher.StoredFields().Document(doc).GetField(idField)).NumericValue().IntValue();
    }

    V[] GetRandomVectors(int numDocs, int dim)
    {
        return (V[])IntStream.Range(0, numDocs).MapToObj(_ => GetRandomVector(dim)).ToArray();
    }

    Lucene.Store.Directory GetIndexStore(params V[] vectors)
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

    private class CountingQueryTimeout/* : QueryTimeout*/
    {
        private int remaining;

        public CountingQueryTimeout(int count)
        {
            remaining = count;
        }

        public bool ShouldExit()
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
        private Query @delegate;

        internal CountingQuery(Query @delegate)
        {
            this.@delegate = @delegate;
        }

        public override Weight CreateWeight(IndexSearcher searcher, ScoreMode scoreMode, float boost)
        {
            return new AnonymousWeight(this, searcher, scoreMode, boost);
        }

        private sealed class AnonymousWeight(CountingQuery pclass, IndexSearcher searcher, ScoreMode scoreMode, float boost) : Weight(pclass)
        {
            internal readonly Weight delegateWeight = pclass.@delegate.CreateWeight(searcher, scoreMode, boost);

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
            return SameClassAs(obj) && @delegate.Equals(((CountingQuery)obj).@delegate);
        }

        public override int GetHashCode()
        {
            return @delegate.GetHashCode();
        }
    }
}
