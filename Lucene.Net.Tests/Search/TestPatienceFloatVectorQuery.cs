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
public class TestPatienceFloatVectorQuery : BaseKnnVectorQueryTestCase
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
        KnnFloatVectorQuery knnQuery = new KnnFloatVectorQuery(field, query, k, queryFilter);
        return wrapSeeded ? PatienceKnnVectorQuery.FromSeededQuery(SeededKnnVectorQuery.FromFloatQuery(knnQuery, MatchNoDocsQuery.INSTANCE)) : PatienceKnnVectorQuery.FromFloatQuery(knnQuery);
    }

    internal override AbstractKnnVectorQuery GetThrowingKnnVectorQuery(string field, float[] vec, int k, Query query)
    {
        return PatienceKnnVectorQuery.FromFloatQuery(new ThrowingKnnVectorQuery(field, vec, k, query));
    }

    internal override AbstractKnnVectorQuery GetCappedResultsThrowingKnnVectorQuery(string field, float[] vec, int k, Query query, int maxResults)
    {
        return new TestKnnFloatVectorQuery.CappedResultsThrowingKnnVectorQuery(field, vec, k, query, maxResults);
    }

    internal override float[] RandomVector(int dim)
    {
        return TestVectorUtil.RandomVector(dim);
    }

    internal override Lucene.Document.Field GetKnnVectorField(string name, float[] vector, VectorSimilarityFunction similarityFunction)
    {
        return new KnnFloatVectorField(name, vector, similarityFunction);
    }

    internal override Lucene.Document.Field GetKnnVectorField(string name, float[] vector)
    {
        return new KnnFloatVectorField(name, vector);
    }

    public virtual void TestToString()
    {
        using (Lucene.Store.Directory indexStore = GetIndexStore("field", new float[] { 0, 1 }, new float[] { 1, 2 }, new float[] { 0, 0 }))
        using (IndexReader reader = DirectoryReader.Open(indexStore))
        {
            AbstractKnnVectorQuery query = GetKnnVectorQuery("field", new float[] { 0.0F, 1.0F }, 10);
            AssertEquals("PatienceKnnVectorQuery{saturationThreshold=0.995, patience=7, delegate=" + (wrapSeeded ? "SeededKnnVectorQuery{seed=MatchNoDocsQuery(\"\"), seedWeight=null, delegate=" : "") + "KnnFloatVectorQuery:field[0.0,...][10]" + (wrapSeeded ? "}" : "") + "}", query.ToString("ignored"));
            AssertDocScoreQueryToString(query.Rewrite(NewSearcher(reader)));
            // test with filter
            Query filter = new TermQuery(new Term("id", "text"));
            query = GetKnnVectorQuery("field", new float[] { 0.0F, 1.0F }, 10, filter);
            AssertEquals("PatienceKnnVectorQuery{saturationThreshold=0.995, patience=7, delegate=" + (wrapSeeded ? "SeededKnnVectorQuery{seed=MatchNoDocsQuery(\"\"), seedWeight=null, delegate=" : "") + "KnnFloatVectorQuery:field[0.0,...][10][id:text]" + (wrapSeeded ? "}" : "") + "}", query.ToString("ignored"));
        }
    }

    internal class ThrowingKnnVectorQuery : KnnFloatVectorQuery
    {
        public ThrowingKnnVectorQuery(string field, float[] target, int k, Query filter) : base(field, target, k, filter, new KnnSearchStrategy.Hnsw(0))
        {
        }

        protected override TopDocs ExactSearch(LeafReaderContext context, DocIdSetIterator acceptIterator, QueryTimeout queryTimeout)
        {
            throw new NotSupportedException("exact search is not supported");
        }

        public override string ToString(string field)
        {
            return "ThrowingKnnVectorQuery{" + field + "}";
        }
    }
}