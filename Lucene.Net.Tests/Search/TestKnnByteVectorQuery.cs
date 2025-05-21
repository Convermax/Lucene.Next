using Org.Apache.Lucene.Document;
using Org.Apache.Lucene.Index;
using Org.Apache.Lucene.Store;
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

    internal override float[] RandomVector(int dim)
    {
        byte[] b = TestVectorUtil.RandomVectorBytes(dim);
        float[] v = new float[b.Length];
        int vi = 0;
        for (int i = 0; i < v.Length; i++)
        {
            v[vi++] = b[i];
        }

        return v;
    }

    internal override Org.Apache.Lucene.Document.Field GetKnnVectorField(string name, float[] vector, VectorSimilarityFunction similarityFunction)
    {
        return new KnnByteVectorField(name, FloatToBytes(vector), similarityFunction);
    }

    internal override Org.Apache.Lucene.Document.Field GetKnnVectorField(string name, float[] vector)
    {
        return new KnnByteVectorField(name, FloatToBytes(vector), VectorSimilarityFunction.EUCLIDEAN);
    }

    private static byte[] FloatToBytes(float[] query)
    {
        byte[] bytes = new byte[query.Length];
        for (int i = 0; i < query.Length; i++)
        {
            if (!(query[i] <= byte.MaxValue && query[i] >= byte.MinValue && (query[i] % 1) == 0))
                Debug.Fail("float value cannot be converted to byte; provided: " + query[i]);
            bytes[i] = (byte)(query[i]);
        }

        return bytes;
    }

    public virtual void TestToString()
    {
        using (Org.Apache.Lucene.Store.Directory indexStore = GetIndexStore("field", new float[] { 0, 1 }, new float[] { 1, 2 }, new float[] { 0, 0 }))
        using (IndexReader reader = DirectoryReader.Open(indexStore))
        {
            AbstractKnnVectorQuery query = GetKnnVectorQuery("field", new float[] { 0, 1 }, 10);
            AssertEquals("KnnByteVectorQuery:field[0,...][10]", query.ToString("ignored"));
            AssertDocScoreQueryToString(query.Rewrite(NewSearcher(reader)));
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
        using (Org.Apache.Lucene.Store.Directory indexStore = GetIndexStore("field", new float[] { 0, 1 }, new float[] { 1, 2 }, new float[] { 0, 0 }))
        using (IndexReader reader = DirectoryReader.Open(indexStore))
        {
            Query filter = null;
            if (Random().NextBoolean())
            {
                filter = new MatchAllDocsQuery();
            }

            AbstractKnnVectorQuery query = new KnnFloatVectorQuery("field", new float[] { 0, 1 }, 10, filter);
            IndexSearcher searcher = NewSearcher(reader);
            ExpectThrows(typeof(InvalidOperationException), (() => searcher.Search(query, 10)));
        }
    }

    private class ThrowingKnnVectorQuery : KnnByteVectorQuery
    {
        public ThrowingKnnVectorQuery(string field, byte[] target, int k, Query filter) : base(field, target, k, filter)
        {
        }

        protected override TopDocs ExactSearch(LeafReaderContext context, DocIdSetIterator acceptIterator, QueryTimeout queryTimeout)
        {
            throw new NotSupportedException("exact search is not supported");
        }

        public override string ToString(string field)
        {
            return null;
        }
    }
}