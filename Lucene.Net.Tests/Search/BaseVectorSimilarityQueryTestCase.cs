using static Org.Apache.Lucene.Search.DocIdSetIterator;
using Org.Apache.Lucene.Document;
using Org.Apache.Lucene.Index;
using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Tests.Index;
using Org.Apache.Lucene.Tests.Util;
using Org.Apache.Lucene.Util.Hnsw;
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
[LuceneTestCase.SuppressCodecs("SimpleText")]
internal abstract class BaseVectorSimilarityQueryTestCase<V, F, Q> : LuceneTestCase
{
    internal string vectorField, idField;
    internal VectorSimilarityFunction function;
    internal int numDocs, dim;
    internal abstract V GetRandomVector(int dim);
    internal abstract float Compare(V vector1, V vector2);
    internal abstract bool CheckEquals(V vector1, V vector2);
    internal abstract F GetVectorField(string name, V vector, VectorSimilarityFunction function);
    internal abstract Q GetVectorQuery(string field, V vector, float traversalSimilarity, float resultSimilarity, Query filter);
    internal abstract Q GetThrowingVectorQuery(string field, V vector, float traversalSimilarity, float resultSimilarity, Query filter);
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

    public virtual void TestEmptyIndex()
    {
        // Do not index any vectors
        numDocs = 0;
        using (Org.Apache.Lucene.Store.Directory indexStore = GetIndexStore(GetRandomVectors(numDocs, dim)))
        using (IndexReader reader = DirectoryReader.Open(indexStore))
        {
            IndexSearcher searcher = NewSearcher(reader);
            Query query = GetVectorQuery(vectorField, GetRandomVector(dim), Float.NEGATIVE_INFINITY, Float.NEGATIVE_INFINITY, null);
            // Check that no vectors are found
            AssertEquals(0, searcher.Count(query));
        }
    }

    public virtual void TestExtremes()
    {
        using (Org.Apache.Lucene.Store.Directory indexStore = GetIndexStore(GetRandomVectors(numDocs, dim)))
        using (IndexReader reader = DirectoryReader.Open(indexStore))
        {
            IndexSearcher searcher = NewSearcher(reader);
            AssumeTrue("graph is disconnected", HnswUtil.GraphIsRooted(reader, vectorField));
            // All vectors are above -Infinity
            Query query1 = GetVectorQuery(vectorField, GetRandomVector(dim), Float.NEGATIVE_INFINITY, Float.NEGATIVE_INFINITY, null);
            // Check that all vectors are found
            AssertEquals(numDocs, searcher.Count(query1));
            // No vectors are above +Infinity
            Query query2 = GetVectorQuery(vectorField, GetRandomVector(dim), Float.POSITIVE_INFINITY, Float.POSITIVE_INFINITY, null);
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
        using (Org.Apache.Lucene.Store.Directory indexStore = GetIndexStore(GetRandomVectors(numDocs, dim)))
        using (IndexReader reader = DirectoryReader.Open(indexStore))
        {
            AssumeTrue("graph is disconnected", HnswUtil.GraphIsRooted(reader, vectorField));
            IndexSearcher searcher = NewSearcher(reader);
            Query query = GetVectorQuery(vectorField, GetRandomVector(dim), Float.NEGATIVE_INFINITY, Float.NEGATIVE_INFINITY, filter);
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
        using (Org.Apache.Lucene.Store.Directory indexStore = GetIndexStore(GetRandomVectors(numDocs, dim)))
        using (IndexReader reader = DirectoryReader.Open(indexStore))
        {
            IndexSearcher searcher = NewSearcher(reader);
            // Non-existent field
            Query filter1 = new TermQuery(new Term("random_field", "random_value"));
            Query query1 = GetVectorQuery(vectorField, GetRandomVector(dim), Float.NEGATIVE_INFINITY, Float.NEGATIVE_INFINITY, filter1);
            // Check that no vectors are found
            AssertEquals(0, searcher.Count(query1));
            // Field exists, but value of -1 is not indexed
            Query filter2 = IntField.NewExactQuery(idField, -1);
            Query query2 = GetVectorQuery(vectorField, GetRandomVector(dim), Float.NEGATIVE_INFINITY, Float.NEGATIVE_INFINITY, filter2);
            // Check that no vectors are found
            AssertEquals(0, searcher.Count(query2));
        }
    }

    public virtual void TestDimensionMismatch()
    {
        // Different dimension
        int newDim = AtLeast(dim + 1);
        using (Org.Apache.Lucene.Store.Directory indexStore = GetIndexStore(GetRandomVectors(numDocs, dim)))
        using (IndexReader reader = DirectoryReader.Open(indexStore))
        {
            IndexSearcher searcher = NewSearcher(reader);
            Query query = GetVectorQuery(vectorField, GetRandomVector(newDim), Float.NEGATIVE_INFINITY, Float.NEGATIVE_INFINITY, null);
            // Check that an exception for differing dimensions is thrown
            ArgumentException e = ExpectThrows(typeof(ArgumentException), (() => searcher.Count(query)));
            AssertEquals(String.Format(Locale.ROOT, "vector query dimension: %d differs from field dimension: %d", newDim, dim), e.GetMessage());
        }
    }

    public virtual void TestNonVectorsField()
    {
        using (Org.Apache.Lucene.Store.Directory indexStore = GetIndexStore(GetRandomVectors(numDocs, dim)))
        using (IndexReader reader = DirectoryReader.Open(indexStore))
        {
            IndexSearcher searcher = NewSearcher(reader);
            // Non-existent field
            Query query1 = GetVectorQuery("random_field", GetRandomVector(dim), Float.NEGATIVE_INFINITY, Float.NEGATIVE_INFINITY, null);
            AssertEquals(0, searcher.Count(query1));
            // Indexed as int field
            Query query2 = GetVectorQuery(idField, GetRandomVector(dim), Float.NEGATIVE_INFINITY, Float.NEGATIVE_INFINITY, null);
            AssertEquals(0, searcher.Count(query2));
        }
    }

    public virtual void TestSomeDeletes()
    {
        // Delete a sub-range from 0 to numDocs
        int startIndex = Random().NextInt(numDocs);
        int endIndex = Random().NextInt(startIndex, numDocs);
        Query delete = IntField.NewRangeQuery(idField, startIndex, endIndex);
        using (Org.Apache.Lucene.Store.Directory indexStore = GetIndexStore(GetRandomVectors(numDocs, dim)))
        using (Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(indexStore, NewIndexWriterConfig()))
        {
            w.DeleteDocuments(delete);
            w.Commit();
            using (IndexReader reader = DirectoryReader.Open(indexStore))
            {
                AssumeTrue("graph is disconnected", HnswUtil.GraphIsRooted(reader, vectorField));
                IndexSearcher searcher = NewSearcher(reader);
                Query query = GetVectorQuery(vectorField, GetRandomVector(dim), Float.NEGATIVE_INFINITY, Float.NEGATIVE_INFINITY, null);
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

    public virtual void TestAllDeletes()
    {
        using (Org.Apache.Lucene.Store.Directory dir = GetIndexStore(GetRandomVectors(numDocs, dim)))
        using (Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig()))
        {
            // Delete all documents
            w.DeleteDocuments(new MatchAllDocsQuery());
            w.Commit();
            using (IndexReader reader = DirectoryReader.Open(dir))
            {
                IndexSearcher searcher = NewSearcher(reader);
                Query query = GetVectorQuery(vectorField, GetRandomVector(dim), Float.NEGATIVE_INFINITY, Float.NEGATIVE_INFINITY, null);
                // Check that no vectors are found
                AssertEquals(0, searcher.Count(query));
            }
        }
    }

    public virtual void TestBoostQuery()
    {
        // Define the boost and allowed delta
        float boost = Random().NextFloat(5, 10);
        float delta = 0.001F;
        using (Org.Apache.Lucene.Store.Directory indexStore = GetIndexStore(GetRandomVectors(numDocs, dim)))
        using (IndexReader reader = DirectoryReader.Open(indexStore))
        {
            IndexSearcher searcher = NewSearcher(reader);
            Query query1 = GetVectorQuery(vectorField, GetRandomVector(dim), Float.NEGATIVE_INFINITY, Float.NEGATIVE_INFINITY, null);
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

    public virtual void TestVectorsAboveSimilarity()
    {
        // Pick number of docs to accept
        int numAccepted = Random().NextInt(numDocs / 3, numDocs / 2);
        float delta = 0.001F;
        V[] vectors = GetRandomVectors(numDocs, dim);
        V queryVector = GetRandomVector(dim);
        // Find score above which we get (at least) numAccepted vectors
        float resultSimilarity = GetSimilarity(vectors, queryVector, numAccepted);
        // Cache scores of vectors
        Dictionary<int, float> scores = new Dictionary();
        for (int i = 0; i < numDocs; i++)
        {
            float score = Compare(queryVector, vectors[i]);
            if (score >= resultSimilarity)
            {
                scores.Put(i, score);
            }
        }

        using (Org.Apache.Lucene.Store.Directory indexStore = GetIndexStore(vectors))
        using (IndexReader reader = DirectoryReader.Open(indexStore))
        {
            IndexSearcher searcher = NewSearcher(reader);
            Query query = GetVectorQuery(vectorField, queryVector, Float.NEGATIVE_INFINITY, resultSimilarity, null);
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
        int numFiltered = Random().NextInt(numDocs / 10, numDocs / 5);
        int targetVisited = Random().NextInt(numFiltered * 2, numDocs);
        V[] vectors = GetRandomVectors(numDocs, dim);
        V queryVector = GetRandomVector(dim);
        float resultSimilarity = GetSimilarity(vectors, queryVector, targetVisited);
        Query filter = IntField.NewSetQuery(idField, GetFiltered(numFiltered));
        using (Org.Apache.Lucene.Store.Directory indexStore = GetIndexStore(vectors))
        using (IndexReader reader = DirectoryReader.Open(indexStore))
        {
            IndexSearcher searcher = NewSearcher(reader);
            Query query = GetThrowingVectorQuery(vectorField, queryVector, resultSimilarity, resultSimilarity, filter);
            // Falls back to exact search
            ExpectThrows(typeof(NotSupportedException), (() => searcher.Count(query)));
        }
    }

    public virtual void TestApproximate()
    {
        // Non-restrictive filter, along with similarity to visit a small number of nodes
        int numFiltered = numDocs - 1;
        int targetVisited = Random().NextInt(1, numFiltered / 10);
        V[] vectors = GetRandomVectors(numDocs, dim);
        V queryVector = GetRandomVector(dim);
        float resultSimilarity = GetSimilarity(vectors, queryVector, targetVisited);
        Query filter = IntField.NewSetQuery(idField, GetFiltered(numFiltered));
        using (Org.Apache.Lucene.Store.Directory indexStore = GetIndexStore(vectors))
        using (Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(indexStore, NewIndexWriterConfig()))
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
    public virtual void TestTimeout()
    {
        V[] vectors = GetRandomVectors(numDocs, dim);
        V queryVector = GetRandomVector(dim);
        using (Org.Apache.Lucene.Store.Directory indexStore = GetIndexStore(vectors))
        using (IndexReader reader = DirectoryReader.Open(indexStore))
        {
            IndexSearcher searcher = NewSearcher(reader);
            // This query is cacheable, explicitly prevent it
            searcher.SetQueryCache(null);
            Query query = new CountingQuery(GetVectorQuery(vectorField, queryVector, Float.NEGATIVE_INFINITY, Float.NEGATIVE_INFINITY, null));
            // Expect some results without timeout
            AssertEquals(numDocs, searcher.Count(query));
            // Immediately timeout
            searcher.SetTimeout((() => true));
            // Expect no results with the timeout
            AssertEquals(0, searcher.Count(query));
            // Do not score all docs
            searcher.SetTimeout(new CountingQueryTimeout(numDocs - 1));
            int count = searcher.Count(query);
            AssertTrue("0 < count=" + count + " < numDocs=" + numDocs, count > 0 && count < numDocs); // Expect partial results
            // Test timeout with filter
            int numFiltered = Random().NextInt(numDocs / 2, numDocs);
            Query filter = IntField.NewSetQuery(idField, GetFiltered(numFiltered));
            Query filteredQuery = new CountingQuery(GetVectorQuery(vectorField, queryVector, Float.NEGATIVE_INFINITY, Float.NEGATIVE_INFINITY, filter));
            // Set a timeout which is never met
            searcher.SetTimeout((() => false));
            AssertEquals(numFiltered, searcher.Count(filteredQuery));
            searcher.SetTimeout(new CountingQueryTimeout(numFiltered - 1)); // Timeout before scoring all filtered docs
            int filteredCount = searcher.Count(filteredQuery);
            AssertTrue("0 < filteredCount=" + filteredCount + " < numFiltered=" + numFiltered, filteredCount > 0 && filteredCount < numFiltered); // Expect partial results
        }
    }

    private float GetSimilarity(V[] vectors, V queryVector, int targetVisited)
    {
        AssertTrue(targetVisited >= 0 && targetVisited <= numDocs);
        if (targetVisited == 0)
        {
            return Float.POSITIVE_INFINITY;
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
        HashSet<int> accepted = new HashSet();
        for (int i = 0; i < numFiltered;)
        {
            int index = Random().NextInt(numDocs);
            if (!accepted.Contains(index))
            {
                accepted.Add(index);
                i++;
            }
        }

        return accepted.Stream().MapToInt(@int.IntValue()).ToArray();
    }

    private int GetId(IndexSearcher searcher, int doc)
    {
        return Objects.RequireNonNull(searcher.StoredFields().Document(doc).GetField(idField)).NumericValue().IntValue();
    }

    internal virtual V[] GetRandomVectors(int numDocs, int dim)
    {
        return (V[])(IntStream.Range(0, numDocs).MapToObj(((i) => GetRandomVector(dim))).ToArray());
    }

    internal Org.Apache.Lucene.Store.Directory GetIndexStore(params V[] vectors)
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        using (RandomIndexWriter writer = new RandomIndexWriter(Random(), dir))
        {
            for (int i = 0; i < vectors.Length; ++i)
            {
                Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
                doc.Add(GetVectorField(vectorField, vectors[i], function));
                doc.Add(new IntField(idField, i, Field.Store.YES));
                writer.AddDocument(doc);
            }
        }

        return dir;
    }

    private class CountingQueryTimeout : QueryTimeout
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
        private CountingQuery(Query @delegate)
        {
            this.@delegate = @delegate;
        }

        public override Weight CreateWeight(IndexSearcher searcher, ScoreMode scoreMode, float boost)
        {
            return new AnonymousWeight(this, this, searcher, scoreMode, boost);
        }

        private sealed class AnonymousWeight : Weight
        {
            internal readonly Weight delegateWeight = this.pclass.@delegate.CreateWeight(searcher, scoreMode, boost);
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

            private readonly Org.Apache.Lucene.Search.Query query;
            private readonly CountingQuery pclass;
            private readonly IndexSearcher searcher;
            private readonly ScoreMode scoreMode;
            private readonly float boost;
            public AnonymousWeight(Org.Apache.Lucene.Search.Query query, CountingQuery pclass, IndexSearcher searcher, ScoreMode scoreMode, float boost) : base(query)
            {
                this.pclass = pclass;
                this.searcher = searcher;
                this.scoreMode = scoreMode;
                this.boost = boost;
            }
        }

        public override string ToString(string field)
        {
            return String.Format(Locale.ROOT, "%s[%s]", GetType().GetSimpleName(), @delegate.ToString(field));
        }

        public override void Visit(QueryVisitor visitor)
        {
            visitor.VisitLeaf(this);
        }

        public override bool Equals(object obj)
        {
            return SameClassAs(obj) && @delegate.Equals(((CountingQuery)(obj)).@delegate);
        }

        public override int GetHashCode()
        {
            return @delegate.GetHashCode();
        }
    }
}