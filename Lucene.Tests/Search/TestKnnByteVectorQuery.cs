using Lucene.Document;
using Lucene.Index;
using Lucene.Search.Knn;
using Lucene.Store;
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
public class TestKnnByteVectorQuery : BaseKnnVectorQueryTestCase
{
    internal override AbstractKnnVectorQuery GetKnnVectorQuery(string field, float[] query, int k, Query queryFilter)
    {
        return new KnnByteVectorQuery(field, FloatToBytes(query), k, queryFilter);
    }

    internal override AbstractKnnVectorQuery GetThrowingKnnVectorQuery(string field, float[] vec, int k, Query query)
    {
        return new ThrowingKnnVectorQuery(field, FloatToBytes(vec), k, query);
    }

    internal override AbstractKnnVectorQuery GetCappedResultsThrowingKnnVectorQuery(string field, float[] vec, int k, Query query, int maxResults)
    {
        return new CappedResultsThrowingKnnVectorQuery(field, FloatToBytes(vec), k, query, maxResults);
    }

    internal override float[] RandomVector(int dim)
    {
        byte[] b = TestVectorUtil.RandomVectorBytes(dim);
        float[] v = new float[b.Length];
        int vi = 0;
        for (int i = 0; i < v.Length; i++)
        {
            v[vi++] = (sbyte)b[i];
        }

        return v;
    }

    internal override Lucene.Document.Field GetKnnVectorField(string name, float[] vector, VectorSimilarityFunction similarityFunction)
    {
        return new KnnByteVectorField(name, FloatToBytes(vector), similarityFunction);
    }

    internal override Lucene.Document.Field GetKnnVectorField(string name, float[] vector)
    {
        return new KnnByteVectorField(name, FloatToBytes(vector), VectorSimilarityFunction.EUCLIDEAN);
    }

    internal static byte[] FloatToBytes(float[] query)
    {
        byte[] bytes = new byte[query.Length];
        for (int i = 0; i < query.Length; i++)
        {
            if (Asserts.Enabled && !(query[i] <= sbyte.MaxValue && query[i] >= sbyte.MinValue && (query[i] % 1) == 0))
                throw new InvalidOperationException("float value cannot be converted to byte; provided: " + query[i]);
            bytes[i] = (byte)(int)(query[i]);
        }

        return bytes;
    }

    public virtual void TestToString()
    {
        using (Lucene.Store.Directory indexStore = GetIndexStore("field", new float[] { 0, 1 }, new float[] { 1, 2 }, new float[] { 0, 0 }))
        using (IndexReader reader = DirectoryReader.Open(indexStore))
        {
            AbstractKnnVectorQuery query = GetKnnVectorQuery("field", new float[] { 0, 1 }, 10);
            AssertEquals("KnnByteVectorQuery:field[0,...][10]", query.ToString("ignored"));
            AssertDocScoreQueryToString(query.Rewrite(NewSearcher(reader)));
            // test with filter
            Query filter = new TermQuery(new Term("id", "text"));
            query = GetKnnVectorQuery("field", new float[] { 0, 1 }, 10, filter);
            AssertEquals("KnnByteVectorQuery:field[0,...][10][id:text]", query.ToString("ignored"));
        }
    }

    public virtual void TestGetTarget()
    {
        byte[] queryVectorBytes = FloatToBytes(new float[] { 0, 1 });
        KnnByteVectorQuery q1 = new KnnByteVectorQuery("f1", queryVectorBytes, 10);
        AssertArrayEquals(queryVectorBytes, q1.GetTargetCopy());
        AssertNotSame(queryVectorBytes, q1.GetTargetCopy());
    }

    public virtual void TestVectorEncodingMismatch()
    {
        using (Lucene.Store.Directory indexStore = GetIndexStore("field", new float[] { 0, 1 }, new float[] { 1, 2 }, new float[] { 0, 0 }))
        using (IndexReader reader = DirectoryReader.Open(indexStore))
        {
            Query filter = null;
            if (Random().NextBoolean())
            {
                filter = MatchAllDocsQuery.INSTANCE;
            }

            AbstractKnnVectorQuery query = new KnnFloatVectorQuery("field", new float[] { 0, 1 }, 10, filter);
            IndexSearcher searcher = NewSearcher(reader);
            ExpectThrows<InvalidOperationException>(typeof(InvalidOperationException), (() => searcher.Search(query, 10)));
        }
    }

    internal class ThrowingKnnVectorQuery : KnnByteVectorQuery
    {
        public ThrowingKnnVectorQuery(string field, byte[] target, int k, Query filter) : base(field, target, k, filter, new KnnSearchStrategy.Hnsw(0))
        {
        }

        public override TopDocs ExactSearch(LeafReaderContext context, DocIdSetIterator acceptIterator, QueryTimeout queryTimeout)
        {
            throw new NotSupportedException("exact search is not supported");
        }

        public override string ToString(string field)
        {
            return null;
        }
    }

    internal class CappedResultsThrowingKnnVectorQuery : ThrowingKnnVectorQuery
    {
        private readonly int maxResults;
        public CappedResultsThrowingKnnVectorQuery(string field, byte[] target, int k, Query filter, int maxResults) : base(field, target, k, filter)
        {
            this.maxResults = maxResults;
        }

        public override TopDocs ApproximateSearch(LeafReaderContext context, AcceptDocs acceptDocs, int visitedLimit, KnnCollectorManager knnCollectorManager)
        {
            TopDocs topDocs = base.ApproximateSearch(context, acceptDocs, int.MaxValue, knnCollectorManager);
            long results = Math.Min(topDocs.totalHits.value, maxResults);
            ScoreDoc[] scoreDocs = new ScoreDoc[(int)(results)];
            Array.Copy(topDocs.scoreDocs, 0, scoreDocs, 0, scoreDocs.Length);
            return new TopDocs(new TotalHits(results, TotalHits.Relation.EQUAL_TO), scoreDocs);
        }
    }
}