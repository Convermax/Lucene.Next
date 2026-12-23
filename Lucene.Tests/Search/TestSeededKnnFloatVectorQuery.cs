using static Lucene.Codecs.Lucene99.Lucene99HnswVectorsFormat;
using Lucene.Codecs.Lucene99;
using Lucene.Document;
using Lucene.Index;
using Lucene.Store;
using Lucene.Tests.Index;
using Lucene.Tests.Util;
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
public class TestSeededKnnFloatVectorQuery : BaseKnnVectorQueryTestCase
{
    private static readonly Query MATCH_NONE = MatchNoDocsQuery.INSTANCE;
    internal override AbstractKnnVectorQuery GetKnnVectorQuery(string field, float[] query, int k, Query queryFilter)
    {
        KnnFloatVectorQuery knnQuery = new KnnFloatVectorQuery(field, query, k, queryFilter);
        return SeededKnnVectorQuery.FromFloatQuery(knnQuery, MATCH_NONE);
    }

    internal override AbstractKnnVectorQuery GetThrowingKnnVectorQuery(string field, float[] vec, int k, Query query)
    {
        KnnFloatVectorQuery knnQuery = new TestKnnFloatVectorQuery.ThrowingKnnVectorQuery(field, vec, k, query);
        return SeededKnnVectorQuery.FromFloatQuery(knnQuery, MATCH_NONE);
    }

    internal override AbstractKnnVectorQuery GetCappedResultsThrowingKnnVectorQuery(string field, float[] vec, int k, Query query, int maxResults)
    {
        KnnFloatVectorQuery knnQuery = new TestKnnFloatVectorQuery.CappedResultsThrowingKnnVectorQuery(field, vec, k, query, maxResults);
        return SeededKnnVectorQuery.FromFloatQuery(knnQuery, MATCH_NONE);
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

    public virtual void TestSeedWithTimeout()
    {
        int numDocs = AtLeast(50);
        int dimension = AtLeast(5);
        int numIters = AtLeast(5);
        using (Lucene.Store.Directory d = NewDirectoryForTest())
        {
            Lucene.Index.IndexWriterConfig iwc = new Lucene.Index.IndexWriterConfig().SetCodec(TestUtil.GetDefaultCodec());
            RandomIndexWriter w = new RandomIndexWriter(Random(), d, iwc);
            for (int i = 0; i < numDocs; i++)
            {
                Lucene.Document.Document doc = new Lucene.Document.Document();
                doc.Add(GetKnnVectorField("field", RandomVector(dimension)));
                doc.Add(new NumericDocValuesField("tag", i));
                doc.Add(new IntPoint("tag", i));
                w.AddDocument(doc);
            }

            w.Dispose();
            using (IndexReader reader = DirectoryReader.Open(d))
            {
                IndexSearcher searcher = NewSearcher(reader);
                searcher.SetTimeout((() => true));
                int k = Random().NextInt(80) + 1;
                for (int i = 0; i < numIters; i++)
                {
                    // All documents as seeds
                    Query seed = Random().NextBoolean() ? IntPoint.NewRangeQuery("tag", 1, 6) : MatchAllDocsQuery.INSTANCE;
                    Query filter = Random().NextBoolean() ? null : MatchAllDocsQuery.INSTANCE;
                    KnnFloatVectorQuery knnFloatVectorQuery = new KnnFloatVectorQuery("field", RandomVector(dimension), k, filter);
                    Query knnQuery = SeededKnnVectorQuery.FromFloatQuery(knnFloatVectorQuery, seed);
                    AssertEquals(0, searcher.Count(knnQuery));
                    // No seed documents -- falls back on full approx search
                    seed = MatchNoDocsQuery.INSTANCE;
                    knnQuery = SeededKnnVectorQuery.FromFloatQuery(knnFloatVectorQuery, seed);
                    AssertEquals(0, searcher.Count(knnQuery));
                }
            }
        }
    }

    /// <summary>
    /// Tests with random vectors and a random seed. Uses RandomIndexWriter.
    /// </summary>
    public virtual void TestRandomWithSeed()
    {
        int numDocs = 1000;
        int dimension = AtLeast(5);
        int numIters = AtLeast(10);
        int numDocsWithVector = 0;
        using (Lucene.Store.Directory d = NewDirectoryForTest())
        {
            // Always use the default kNN format to have predictable behavior around when it hits
            // visitedLimit. This is fine since the test targets AbstractKnnVectorQuery logic, not the kNN
            // format
            // implementation.
            Lucene.Index.IndexWriterConfig iwc = new Lucene.Index.IndexWriterConfig().SetCodec(TestUtil.AlwaysKnnVectorsFormat(new Lucene99HnswVectorsFormat(DEFAULT_MAX_CONN, DEFAULT_BEAM_WIDTH, 0)));
            RandomIndexWriter w = new RandomIndexWriter(Random(), d, iwc);
            for (int i = 0; i < numDocs; i++)
            {
                Lucene.Document.Document doc = new Lucene.Document.Document();
                if (Random().NextBoolean())
                {
                    // Randomly skip some vectors to test the mapping from docid to ordinals
                    doc.Add(GetKnnVectorField("field", RandomVector(dimension)));
                    numDocsWithVector += 1;
                }

                doc.Add(new NumericDocValuesField("tag", i));
                doc.Add(new IntPoint("tag", i));
                w.AddDocument(doc);
            }

            w.ForceMerge(1);
            w.Dispose();
            using (IndexReader reader = DirectoryReader.Open(d))
            {
                IndexSearcher searcher = NewSearcher(reader);
                for (int i = 0; i < numIters; i++)
                {
                    // verify timeout collector wrapping is used
                    if (Random().NextBoolean())
                    {
                        searcher.SetTimeout((() => false));
                    }
                    else
                    {
                        searcher.SetTimeout(null);
                    }

                    int k = Random().NextInt(10) + 1;
                    int n = Random().NextInt(100) + 1;
                    // we may get fewer results than requested if there are deletions, but this test doesn't
                    // check that
                    if (Asserts.Enabled && !(reader.HasDeletions() == false))
                        throw new InvalidOperationException("reader.HasDeletions()==false");
                    // All documents as seeds
                    AtomicInt32 seedCalls = new AtomicInt32();
                    Query seed1 = MatchAllDocsQuery.INSTANCE;
                    Query filter = Random().NextBoolean() ? null : MatchAllDocsQuery.INSTANCE;
                    KnnFloatVectorQuery knnFloatVectorQuery = new KnnFloatVectorQuery("field", RandomVector(dimension), k, filter);
                    TestSeededKnnByteVectorQuery.AssertingSeededKnnVectorQuery query = new TestSeededKnnByteVectorQuery.AssertingSeededKnnVectorQuery(knnFloatVectorQuery, seed1, null, seedCalls);
                    TopDocs results = searcher.Search(query, n);
                    AssertEquals(seedCalls.Get(), 1);
                    int expected = Math.Min(Math.Min(n, k), numDocsWithVector);
                    AssertEquals(expected, results.scoreDocs.Length);
                    AssertTrue(results.totalHits.value >= results.scoreDocs.Length);
                    // verify the results are in descending score order
                    float last = float.MaxValue;
                    foreach (ScoreDoc scoreDoc in results.scoreDocs)
                    {
                        AssertTrue(scoreDoc.score <= last);
                        last = scoreDoc.score;
                    }

                    // Restrictive seed query -- 6 documents
                    Query seed2 = IntPoint.NewRangeQuery("tag", 1, 6);
                    int seedCount = searcher.Count(new BooleanQuery.Builder().Add(seed2, BooleanClause.Occur.MUST).Add(new FieldExistsQuery("field"), BooleanClause.Occur.MUST).Build());
                    query = new TestSeededKnnByteVectorQuery.AssertingSeededKnnVectorQuery(knnFloatVectorQuery, seed2, null, seedCount > 0 ? seedCalls : null);
                    results = searcher.Search(query, n);
                    AssertEquals(seedCalls.Get(), seedCount > 0 ? 2 : 1);
                    expected = Math.Min(Math.Min(n, k), reader.NumDocs());
                    AssertEquals(expected, results.scoreDocs.Length);
                    AssertTrue(results.totalHits.value >= results.scoreDocs.Length);
                    // verify the results are in descending score order
                    last = float.MaxValue;
                    foreach (ScoreDoc scoreDoc in results.scoreDocs)
                    {
                        AssertTrue(scoreDoc.score <= last);
                        last = scoreDoc.score;
                    }

                    // No seed documents -- falls back on full approx search
                    Query seed3 = MatchNoDocsQuery.INSTANCE;
                    query = new TestSeededKnnByteVectorQuery.AssertingSeededKnnVectorQuery(knnFloatVectorQuery, seed3, null, null);
                    results = searcher.Search(query, n);
                    expected = Math.Min(Math.Min(n, k), reader.NumDocs());
                    AssertEquals(expected, results.scoreDocs.Length);
                    AssertTrue(results.totalHits.value >= results.scoreDocs.Length);
                    // verify the results are in descending score order
                    last = float.MaxValue;
                    foreach (ScoreDoc scoreDoc in results.scoreDocs)
                    {
                        AssertTrue(scoreDoc.score <= last);
                        last = scoreDoc.score;
                    }
                }
            }
        }
    }
}