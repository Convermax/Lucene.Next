using static Lucene.Search.TestKnnByteVectorQuery;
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
public class TestPatienceByteVectorQuery : BaseKnnVectorQueryTestCase
{
    private bool wrapSeeded;
    [Before]
    public override void SetUp()
    {
        base.SetUp();
        wrapSeeded = Random().NextBoolean();
    }

    internal override PatienceKnnVectorQuery GetKnnVectorQuery(string field, float[] query, int k, Query queryFilter)
    {
        KnnByteVectorQuery knnQuery = new KnnByteVectorQuery(field, FloatToBytes(query), k, queryFilter);
        return wrapSeeded ? PatienceKnnVectorQuery.FromSeededQuery(SeededKnnVectorQuery.FromByteQuery(knnQuery, MatchNoDocsQuery.INSTANCE)) : PatienceKnnVectorQuery.FromByteQuery(knnQuery);
    }

    internal override AbstractKnnVectorQuery GetThrowingKnnVectorQuery(string field, float[] vec, int k, Query query)
    {
        return PatienceKnnVectorQuery.FromByteQuery(new ThrowingKnnVectorQuery(field, FloatToBytes(vec), k, query));
    }

    internal override AbstractKnnVectorQuery GetCappedResultsThrowingKnnVectorQuery(string field, float[] vec, int k, Query query, int maxResults)
    {
        return new TestKnnByteVectorQuery.CappedResultsThrowingKnnVectorQuery(field, FloatToBytes(vec), k, query, maxResults);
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

    public virtual void TestToString()
    {
        using (Lucene.Store.Directory indexStore = GetIndexStore("field", new float[] { 0, 1 }, new float[] { 1, 2 }, new float[] { 0, 0 }))
        using (IndexReader reader = DirectoryReader.Open(indexStore))
        {
            AbstractKnnVectorQuery query = GetKnnVectorQuery("field", new float[] { 0.0F, 1.0F }, 10);
            AssertEquals("PatienceKnnVectorQuery{saturationThreshold=0.995, patience=7, delegate=" + (wrapSeeded ? "SeededKnnVectorQuery{seed=MatchNoDocsQuery(\"\"), seedWeight=null, delegate=" : "") + "KnnByteVectorQuery:field[0,...][10]" + (wrapSeeded ? "}" : "") + "}", query.ToString("ignored"));
            AssertDocScoreQueryToString(query.Rewrite(NewSearcher(reader)));
            // test with filter
            Query filter = new TermQuery(new Term("id", "text"));
            query = GetKnnVectorQuery("field", new float[] { 0.0F, 1.0F }, 10, filter);
            AssertEquals("PatienceKnnVectorQuery{saturationThreshold=0.995, patience=7, delegate=" + (wrapSeeded ? "SeededKnnVectorQuery{seed=MatchNoDocsQuery(\"\"), seedWeight=null, delegate=" : "") + "KnnByteVectorQuery:field[0,...][10][id:text]" + (wrapSeeded ? "}" : "") + "}", query.ToString("ignored"));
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
            return "ThrowingKnnVectorQuery{" + field + "}";
        }
    }
}