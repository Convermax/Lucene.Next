using static Org.Apache.Lucene.Index.VectorSimilarityFunction;
using static Org.Apache.Lucene.Search.DocIdSetIterator;
using Org.Apache.Lucene.Codecs;
using Org.Apache.Lucene.Document;
using Org.Apache.Lucene.Index;
using Org.Apache.Lucene.Search.Knn;
using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Tests.Analysis;
using Org.Apache.Lucene.Tests.Codecs.Asserting;
using Org.Apache.Lucene.Tests.Index;
using Org.Apache.Lucene.Tests.Store;
using Org.Apache.Lucene.Tests.Util;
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
internal abstract class BaseKnnVectorQueryTestCase : LuceneTestCase
{
    internal abstract AbstractKnnVectorQuery GetKnnVectorQuery(string field, float[] query, int k, Query queryFilter);
    internal abstract AbstractKnnVectorQuery GetThrowingKnnVectorQuery(string field, float[] query, int k, Query queryFilter);
    internal virtual AbstractKnnVectorQuery GetKnnVectorQuery(string field, float[] query, int k)
    {
        return GetKnnVectorQuery(field, query, k, null);
    }

    internal abstract float[] RandomVector(int dim);
    internal abstract Org.Apache.Lucene.Document.Field GetKnnVectorField(string name, float[] vector, VectorSimilarityFunction similarityFunction);
    internal abstract Org.Apache.Lucene.Document.Field GetKnnVectorField(string name, float[] vector);
    /// <summary>
    /// Creates a new directory. Subclasses can override to test different directory implementations.
    /// </summary>
    protected virtual BaseDirectoryWrapper NewDirectoryForTest()
    {
        return LuceneTestCase.NewDirectory(Random());
    }

    public virtual void TestEquals()
    {
        AbstractKnnVectorQuery q1 = GetKnnVectorQuery("f1", new float[] { 0, 1 }, 10);
        Query filter1 = new TermQuery(new Term("id", "id1"));
        AbstractKnnVectorQuery q2 = GetKnnVectorQuery("f1", new float[] { 0, 1 }, 10, filter1);
        AssertNotEquals(q2, q1);
        AssertNotEquals(q1, q2);
        AssertEquals(q2, GetKnnVectorQuery("f1", new float[] { 0, 1 }, 10, filter1));
        Query filter2 = new TermQuery(new Term("id", "id2"));
        AssertNotEquals(q2, GetKnnVectorQuery("f1", new float[] { 0, 1 }, 10, filter2));
        AssertEquals(q1, GetKnnVectorQuery("f1", new float[] { 0, 1 }, 10));
        AssertNotEquals(null, q1);
        AssertNotEquals(q1, new TermQuery(new Term("f1", "x")));
        AssertNotEquals(q1, GetKnnVectorQuery("f2", new float[] { 0, 1 }, 10));
        AssertNotEquals(q1, GetKnnVectorQuery("f1", new float[] { 1, 1 }, 10));
        AssertNotEquals(q1, GetKnnVectorQuery("f1", new float[] { 0, 1 }, 2));
        AssertNotEquals(q1, GetKnnVectorQuery("f1", new float[] { 0 }, 10));
    }

    public virtual void TestGetField()
    {
        AbstractKnnVectorQuery q1 = GetKnnVectorQuery("f1", new float[] { 0, 1 }, 10);
        Query filter1 = new TermQuery(new Term("id", "id1"));
        AbstractKnnVectorQuery q2 = GetKnnVectorQuery("f2", new float[] { 0, 1 }, 10, filter1);
        AssertEquals("f1", q1.GetField());
        AssertEquals("f2", q2.GetField());
    }

    public virtual void TestGetK()
    {
        AbstractKnnVectorQuery q1 = GetKnnVectorQuery("f1", new float[] { 0, 1 }, 6);
        Query filter1 = new TermQuery(new Term("id", "id1"));
        AbstractKnnVectorQuery q2 = GetKnnVectorQuery("f2", new float[] { 0, 1 }, 7, filter1);
        AssertEquals(6, q1.GetK());
        AssertEquals(7, q2.GetK());
    }

    public virtual void TestGetFilter()
    {
        AbstractKnnVectorQuery q1 = GetKnnVectorQuery("f1", new float[] { 0, 1 }, 6);
        Query filter1 = new TermQuery(new Term("id", "id1"));
        AbstractKnnVectorQuery q2 = GetKnnVectorQuery("f2", new float[] { 0, 1 }, 7, filter1);
        AssertNull(q1.GetFilter());
        AssertEquals(filter1, q2.GetFilter());
    }

    /// <summary>
    /// Tests if a AbstractKnnVectorQuery is rewritten to a MatchNoDocsQuery when there are no
    /// documents to match.
    /// </summary>
    public virtual void TestEmptyIndex()
    {
        using (Org.Apache.Lucene.Store.Directory indexStore = GetIndexStore("field"))
        using (IndexReader reader = DirectoryReader.Open(indexStore))
        {
            IndexSearcher searcher = NewSearcher(reader);
            AbstractKnnVectorQuery kvq = GetKnnVectorQuery("field", new float[] { 1, 2 }, 10);
            AssertMatches(searcher, kvq, 0);
            Query q = searcher.Rewrite(kvq);
            AssertTrue(q is MatchNoDocsQuery);
        }
    }

    /// <summary>
    /// Tests that a AbstractKnnVectorQuery whose topK &gt;= numDocs returns all the documents in score
    /// order
    /// </summary>
    public virtual void TestFindAll()
    {
        using (Org.Apache.Lucene.Store.Directory indexStore = GetIndexStore("field", new float[] { 0, 1 }, new float[] { 1, 2 }, new float[] { 0, 0 }))
        using (IndexReader reader = DirectoryReader.Open(indexStore))
        {
            IndexSearcher searcher = NewSearcher(reader);
            AbstractKnnVectorQuery kvq = GetKnnVectorQuery("field", new float[] { 0, 0 }, 10);
            AssertMatches(searcher, kvq, 3);
            ScoreDoc[] scoreDocs = searcher.Search(kvq, 3).scoreDocs;
            AssertIdMatches(reader, "id2", scoreDocs[0]);
            AssertIdMatches(reader, "id0", scoreDocs[1]);
            AssertIdMatches(reader, "id1", scoreDocs[2]);
        }
    }

    public virtual void TestFindFewer()
    {
        using (Org.Apache.Lucene.Store.Directory indexStore = GetIndexStore("field", new float[] { 0, 1 }, new float[] { 1, 2 }, new float[] { 0, 0 }))
        using (IndexReader reader = DirectoryReader.Open(indexStore))
        {
            IndexSearcher searcher = NewSearcher(reader);
            AbstractKnnVectorQuery kvq = GetKnnVectorQuery("field", new float[] { 0, 0 }, 2);
            AssertMatches(searcher, kvq, 2);
            ScoreDoc[] scoreDocs = searcher.Search(kvq, 3).scoreDocs;
            AssertEquals(scoreDocs.Length, 2);
            AssertIdMatches(reader, "id2", scoreDocs[0]);
            AssertIdMatches(reader, "id0", scoreDocs[1]);
        }
    }

    public virtual void TestSearchBoost()
    {
        using (Org.Apache.Lucene.Store.Directory indexStore = GetIndexStore("field", new float[] { 0, 1 }, new float[] { 1, 2 }, new float[] { 0, 0 }))
        using (IndexReader reader = DirectoryReader.Open(indexStore))
        {
            IndexSearcher searcher = NewSearcher(reader);
            Query vectorQuery = GetKnnVectorQuery("field", new float[] { 0, 0 }, 10);
            ScoreDoc[] scoreDocs = searcher.Search(vectorQuery, 3).scoreDocs;
            Query boostQuery = new BoostQuery(vectorQuery, 3.0F);
            ScoreDoc[] boostScoreDocs = searcher.Search(boostQuery, 3).scoreDocs;
            AssertEquals(scoreDocs.Length, boostScoreDocs.Length);
            for (int i = 0; i < scoreDocs.Length; i++)
            {
                ScoreDoc scoreDoc = scoreDocs[i];
                ScoreDoc boostScoreDoc = boostScoreDocs[i];
                AssertEquals(scoreDoc.doc, boostScoreDoc.doc);
                AssertEquals(scoreDoc.score * 3.0F, boostScoreDoc.score, 0.001F);
            }
        }
    }

    /// <summary>
    /// Tests that a AbstractKnnVectorQuery applies the filter query
    /// </summary>
    public virtual void TestSimpleFilter()
    {
        using (Org.Apache.Lucene.Store.Directory indexStore = GetIndexStore("field", new float[] { 0, 1 }, new float[] { 1, 2 }, new float[] { 0, 0 }))
        using (IndexReader reader = DirectoryReader.Open(indexStore))
        {
            IndexSearcher searcher = NewSearcher(reader);
            Query filter = new TermQuery(new Term("id", "id2"));
            Query kvq = GetKnnVectorQuery("field", new float[] { 0, 0 }, 10, filter);
            TopDocs topDocs = searcher.Search(kvq, 3);
            AssertEquals(1, topDocs.totalHits.Value());
            AssertIdMatches(reader, "id2", topDocs.scoreDocs[0]);
        }
    }

    public virtual void TestFilterWithNoVectorMatches()
    {
        using (Org.Apache.Lucene.Store.Directory indexStore = GetIndexStore("field", new float[] { 0, 1 }, new float[] { 1, 2 }, new float[] { 0, 0 }))
        using (IndexReader reader = DirectoryReader.Open(indexStore))
        {
            IndexSearcher searcher = NewSearcher(reader);
            Query filter = new TermQuery(new Term("other", "value"));
            Query kvq = GetKnnVectorQuery("field", new float[] { 0, 0 }, 10, filter);
            TopDocs topDocs = searcher.Search(kvq, 3);
            AssertEquals(0, topDocs.totalHits.Value());
        }
    }

    /// <summary>
    /// testDimensionMismatch
    /// </summary>
    public virtual void TestDimensionMismatch()
    {
        using (Org.Apache.Lucene.Store.Directory indexStore = GetIndexStore("field", new float[] { 0, 1 }, new float[] { 1, 2 }, new float[] { 0, 0 }))
        using (IndexReader reader = DirectoryReader.Open(indexStore))
        {
            IndexSearcher searcher = NewSearcher(reader);
            AbstractKnnVectorQuery kvq = GetKnnVectorQuery("field", new float[] { 0 }, 1);
            ArgumentException e = ExpectThrows(typeof(ArgumentException), (() => searcher.Search(kvq, 10)));
            AssertEquals("vector query dimension: 1 differs from field dimension: 2", e.GetMessage());
        }
    }

    /// <summary>
    /// testNonVectorField
    /// </summary>
    public virtual void TestNonVectorField()
    {
        using (Org.Apache.Lucene.Store.Directory indexStore = GetIndexStore("field", new float[] { 0, 1 }, new float[] { 1, 2 }, new float[] { 0, 0 }))
        using (IndexReader reader = DirectoryReader.Open(indexStore))
        {
            IndexSearcher searcher = NewSearcher(reader);
            AssertMatches(searcher, GetKnnVectorQuery("xyzzy", new float[] { 0 }, 10), 0);
            AssertMatches(searcher, GetKnnVectorQuery("id", new float[] { 0 }, 10), 0);
        }
    }

    /// <summary>
    /// Test bad parameters
    /// </summary>
    public virtual void TestIllegalArguments()
    {
        ExpectThrows(typeof(ArgumentException), (() => GetKnnVectorQuery("xx", new float[] { 1 }, 0)));
    }

    public virtual void TestDifferentReader()
    {
        using (Org.Apache.Lucene.Store.Directory indexStore = GetIndexStore("field", new float[] { 0, 1 }, new float[] { 1, 2 }, new float[] { 0, 0 }))
        using (IndexReader reader = DirectoryReader.Open(indexStore))
        {
            AbstractKnnVectorQuery query = GetKnnVectorQuery("field", new float[] { 2, 3 }, 3);
            Query dasq = query.Rewrite(NewSearcher(reader));
            IndexSearcher leafSearcher = NewSearcher(reader.Leaves()[0].Reader());
            ExpectThrows(typeof(InvalidOperationException), (() => dasq.CreateWeight(leafSearcher, ScoreMode.COMPLETE, 1)));
        }
    }

    public virtual void TestScoreEuclidean()
    {
        float[][] vectors = new float[5][];
        for (int j = 0; j < 5; j++)
        {
            vectors[j] = new float[]
            {
                j,
                j
            };
        }

        using (Org.Apache.Lucene.Store.Directory d = GetStableIndexStore("field", vectors))
        using (IndexReader reader = DirectoryReader.Open(d))
        {
            IndexSearcher searcher = new IndexSearcher(reader);
            AbstractKnnVectorQuery query = GetKnnVectorQuery("field", new float[] { 2, 3 }, 3);
            Query rewritten = query.Rewrite(searcher);
            Weight weight = searcher.CreateWeight(rewritten, ScoreMode.COMPLETE, 1);
            Scorer scorer = weight.Scorer(reader.Leaves()[0]);
            // prior to advancing, score is 0
            AssertEquals(-1, scorer.DocID());
            ExpectThrows(typeof(IndexOutOfBoundsException), scorer.Score());
            // This is 1 / ((l2distance((2,3), (2, 2)) = 1) + 1) = 0.5
            AssertEquals(1 / 2F, scorer.GetMaxScore(2), 0);
            AssertEquals(1 / 2F, scorer.GetMaxScore(int.MaxValue), 0);
            DocIdSetIterator it = scorer.GetEnumerator();
            AssertEquals(3, it.Cost());
            int firstDoc = it.NextDoc();
            if (firstDoc == 1)
            {
                AssertEquals(1 / 6F, scorer.Score(), 0);
                AssertEquals(3, it.Advance(3));
                AssertEquals(1 / 2F, scorer.Score(), 0);
                AssertEquals(NO_MORE_DOCS, it.Advance(4));
            }
            else
            {
                AssertEquals(2, firstDoc);
                AssertEquals(1 / 2F, scorer.Score(), 0);
                AssertEquals(4, it.Advance(4));
                AssertEquals(1 / 6F, scorer.Score(), 0);
                AssertEquals(NO_MORE_DOCS, it.Advance(5));
            }

            ExpectThrows(typeof(IndexOutOfBoundsException), scorer.Score());
        }
    }

    public virtual void TestScoreCosine()
    {
        using (Org.Apache.Lucene.Store.Directory d = NewDirectoryForTest())
        {
            using (Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(d, new Org.Apache.Lucene.Index.IndexWriterConfig()))
            {
                for (int j = 1; j <= 5; j++)
                {
                    Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
                    doc.Add(GetKnnVectorField("field", new float[] { j, j * j }, COSINE));
                    w.AddDocument(doc);
                }
            }

            using (IndexReader reader = DirectoryReader.Open(d))
            {
                AssertEquals(1, reader.Leaves().Count);
                IndexSearcher searcher = new IndexSearcher(reader);
                AbstractKnnVectorQuery query = GetKnnVectorQuery("field", new float[] { 2, 3 }, 3);
                Query rewritten = query.Rewrite(searcher);
                Weight weight = searcher.CreateWeight(rewritten, ScoreMode.COMPLETE, 1);
                Scorer scorer = weight.Scorer(reader.Leaves()[0]);
                // prior to advancing, score is undefined
                AssertEquals(-1, scorer.DocID());
                ExpectThrows(typeof(IndexOutOfBoundsException), scorer.Score());
                /* score0 = ((2,3) * (1, 1) = 5) / (||2, 3|| * ||1, 1|| = sqrt(26)), then
                 * normalized by (1 + x) /2.
                 */
                float score0 = (float)(((1 + (2 * 1 + 3 * 1) / Math.Sqrt((2 * 2 + 3 * 3) * (1 * 1 + 1 * 1))) / 2));
                /* score1 = ((2,3) * (2, 4) = 16) / (||2, 3|| * ||2, 4|| = sqrt(260)), then
                 * normalized by (1 + x) /2
                 */
                float score1 = (float)(((1 + (2 * 2 + 3 * 4) / Math.Sqrt((2 * 2 + 3 * 3) * (2 * 2 + 4 * 4))) / 2));
                // doc 1 happens to have the maximum score
                AssertEquals(score1, scorer.GetMaxScore(2), 0.0001);
                AssertEquals(score1, scorer.GetMaxScore(int.MaxValue), 0.0001);
                DocIdSetIterator it = scorer.GetEnumerator();
                AssertEquals(3, it.Cost());
                AssertEquals(0, it.NextDoc());
                // doc 0 has (1, 1)
                AssertEquals(score0, scorer.Score(), 0.0001);
                AssertEquals(1, it.Advance(1));
                AssertEquals(score1, scorer.Score(), 0.0001);
                // since topK was 3
                AssertEquals(NO_MORE_DOCS, it.Advance(4));
                ExpectThrows(typeof(IndexOutOfBoundsException), scorer.Score());
            }
        }
    }

    public virtual void TestScoreMIP()
    {
        using (Org.Apache.Lucene.Store.Directory indexStore = GetIndexStore("field", VectorSimilarityFunction.MAXIMUM_INNER_PRODUCT, new float[] { 0, 1 }, new float[] { 1, 2 }, new float[] { 0, 0 }))
        using (IndexReader reader = DirectoryReader.Open(indexStore))
        {
            IndexSearcher searcher = NewSearcher(reader);
            AbstractKnnVectorQuery kvq = GetKnnVectorQuery("field", new float[] { 0, -1 }, 10);
            AssertMatches(searcher, kvq, 3);
            ScoreDoc[] scoreDocs = searcher.Search(kvq, 3).scoreDocs;
            AssertIdMatches(reader, "id2", scoreDocs[0]);
            AssertIdMatches(reader, "id0", scoreDocs[1]);
            AssertIdMatches(reader, "id1", scoreDocs[2]);
            AssertEquals(1.0, scoreDocs[0].score, 1E-7);
            AssertEquals(1 / 2F, scoreDocs[1].score, 1E-7);
            AssertEquals(1 / 3F, scoreDocs[2].score, 1E-7);
        }
    }

    public virtual void TestExplain()
    {
        using (Org.Apache.Lucene.Store.Directory d = NewDirectoryForTest())
        {
            using (Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(d, new Org.Apache.Lucene.Index.IndexWriterConfig()))
            {
                for (int j = 0; j < 5; j++)
                {
                    Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
                    doc.Add(GetKnnVectorField("field", new float[] { j, j }));
                    w.AddDocument(doc);
                }
            }

            using (IndexReader reader = DirectoryReader.Open(d))
            {
                IndexSearcher searcher = new IndexSearcher(reader);
                AbstractKnnVectorQuery query = GetKnnVectorQuery("field", new float[] { 2, 3 }, 3);
                Explanation matched = searcher.Explain(query, 2);
                AssertTrue(matched.IsMatch());
                AssertEquals(1 / 2F, matched.GetValue());
                AssertEquals(0, matched.GetDetails().Length);
                AssertEquals("within top 3 docs", matched.GetDescription());
                Explanation nomatch = searcher.Explain(query, 5);
                AssertFalse(nomatch.IsMatch());
                AssertEquals(0F, nomatch.GetValue());
                AssertEquals(0, matched.GetDetails().Length);
                AssertEquals("not in top 3 docs", nomatch.GetDescription());
            }
        }
    }

    public virtual void TestExplainMultipleSegments()
    {
        using (Org.Apache.Lucene.Store.Directory d = NewDirectoryForTest())
        {
            using (Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(d, new Org.Apache.Lucene.Index.IndexWriterConfig()))
            {
                for (int j = 0; j < 5; j++)
                {
                    Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
                    doc.Add(GetKnnVectorField("field", new float[] { j, j }));
                    w.AddDocument(doc);
                    w.Commit();
                }
            }

            using (IndexReader reader = DirectoryReader.Open(d))
            {
                IndexSearcher searcher = new IndexSearcher(reader);
                AbstractKnnVectorQuery query = GetKnnVectorQuery("field", new float[] { 2, 3 }, 3);
                Explanation matched = searcher.Explain(query, 2);
                AssertTrue(matched.IsMatch());
                AssertEquals(1 / 2F, matched.GetValue());
                AssertEquals(0, matched.GetDetails().Length);
                AssertEquals("within top 3 docs", matched.GetDescription());
                Explanation nomatch = searcher.Explain(query, 4);
                AssertFalse(nomatch.IsMatch());
                AssertEquals(0F, nomatch.GetValue());
                AssertEquals(0, matched.GetDetails().Length);
                AssertEquals("not in top 3 docs", nomatch.GetDescription());
            }
        }
    }

    /// <summary>
    /// Test that when vectors are abnormally distributed among segments, we still find the top K
    /// </summary>
    public virtual void TestSkewedIndex()
    {
        /* We have to choose the numbers carefully here so that some segment has more than the expected
         * number of top K documents, but no more than K documents in total (otherwise we might occasionally
         * randomly fail to find one).
         */
        using (Org.Apache.Lucene.Store.Directory d = NewDirectoryForTest())
        {
            using (Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(d, new Org.Apache.Lucene.Index.IndexWriterConfig()))
            {
                int r = 0;
                for (int i = 0; i < 5; i++)
                {
                    for (int j = 0; j < 5; j++)
                    {
                        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
                        doc.Add(GetKnnVectorField("field", new float[] { r, r }));
                        doc.Add(new StringField("id", "id" + r, Field.Store.YES));
                        w.AddDocument(doc);
                        ++r;
                    }

                    w.Flush();
                }
            }

            using (IndexReader reader = DirectoryReader.Open(d))
            {
                IndexSearcher searcher = NewSearcher(reader);
                TopDocs results = searcher.Search(GetKnnVectorQuery("field", new float[] { 0, 0 }, 8), 10);
                AssertEquals(8, results.scoreDocs.Length);
                AssertIdMatches(reader, "id0", results.scoreDocs[0]);
                AssertIdMatches(reader, "id7", results.scoreDocs[7]);
                // test some results in the middle of the sequence - also tests docid tiebreaking
                results = searcher.Search(GetKnnVectorQuery("field", new float[] { 10, 10 }, 8), 10);
                AssertEquals(8, results.scoreDocs.Length);
                AssertIdMatches(reader, "id10", results.scoreDocs[0]);
                AssertIdMatches(reader, "id6", results.scoreDocs[7]);
            }
        }
    }

    /// <summary>
    /// Tests with random vectors, number of documents, etc. Uses RandomIndexWriter.
    /// </summary>
    public virtual void TestRandom()
    {
        int numDocs = AtLeast(100);
        int dimension = AtLeast(5);
        int numIters = AtLeast(10);
        bool everyDocHasAVector = Random().NextBoolean();
        using (Org.Apache.Lucene.Store.Directory d = NewDirectoryForTest())
        {
            RandomIndexWriter w = new RandomIndexWriter(Random(), d);
            for (int i = 0; i < numDocs; i++)
            {
                Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
                if (everyDocHasAVector || Random().NextInt(10) != 2)
                {
                    doc.Add(GetKnnVectorField("field", RandomVector(dimension)));
                }

                w.AddDocument(doc);
            }

            w.Dispose();
            using (IndexReader reader = DirectoryReader.Open(d))
            {
                IndexSearcher searcher = NewSearcher(reader);
                for (int i = 0; i < numIters; i++)
                {
                    int k = Random().NextInt(80) + 1;
                    AbstractKnnVectorQuery query = GetKnnVectorQuery("field", RandomVector(dimension), k);
                    int n = Random().NextInt(100) + 1;
                    TopDocs results = searcher.Search(query, n);
                    int expected = Math.Min(Math.Min(n, k), reader.NumDocs());
                    // we may get fewer results than requested if there are deletions, but this test doesn't
                    // test that
                    if (!(reader.HasDeletions() == false))
                        Debug.Fail("reader.HasDeletions()==false");
                    AssertEquals(expected, results.scoreDocs.Length);
                    AssertTrue(results.totalHits.Value() >= results.scoreDocs.Length);
                    // verify the results are in descending score order
                    float last = float.MaxValue;
                    foreach (ScoreDoc scoreDoc in results.scoreDocs)
                    {
                        AssertTrue(scoreDoc.score <= last);
                        last = scoreDoc.score;
                    }
                }
            }
        }
    }

    /// <summary>
    /// Tests with random vectors and a random filter. Uses RandomIndexWriter.
    /// </summary>
    public virtual void TestRandomWithFilter()
    {
        int numDocs = 1000;
        int dimension = AtLeast(5);
        int numIters = AtLeast(10);
        using (Org.Apache.Lucene.Store.Directory d = NewDirectoryForTest())
        {
            // Always use the default kNN format to have predictable behavior around when it hits
            // visitedLimit. This is fine since the test targets AbstractKnnVectorQuery logic, not the kNN
            // format
            // implementation.
            Org.Apache.Lucene.Index.IndexWriterConfig iwc = new Org.Apache.Lucene.Index.IndexWriterConfig().SetCodec(TestUtil.GetDefaultCodec());
            RandomIndexWriter w = new RandomIndexWriter(Random(), d, iwc);
            for (int i = 0; i < numDocs; i++)
            {
                Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
                doc.Add(GetKnnVectorField("field", RandomVector(dimension)));
                doc.Add(new NumericDocValuesField("tag", i));
                doc.Add(new IntPoint("tag", i));
                w.AddDocument(doc);
            }

            w.ForceMerge(1);
            w.Dispose();
            using (Org.Apache.Lucene.Index.DirectoryReader reader = DirectoryReader.Open(d))
            {
                IndexSearcher searcher = NewSearcher(reader);
                for (int i = 0; i < numIters; i++)
                {
                    int lower = Random().NextInt(500);
                    // Test a filter with cost less than k and check we use exact search
                    Query filter1 = IntPoint.NewRangeQuery("tag", lower, lower + 8);
                    TopDocs results = searcher.Search(GetKnnVectorQuery("field", RandomVector(dimension), 10, filter1), numDocs);
                    AssertEquals(9, results.totalHits.Value());
                    AssertEquals(results.totalHits.Value(), results.scoreDocs.Length);
                    ExpectThrows(typeof(NotSupportedException), (() => searcher.Search(GetThrowingKnnVectorQuery("field", RandomVector(dimension), 10, filter1), numDocs)));
                    // Test a restrictive filter and check we use exact search
                    Query filter2 = IntPoint.NewRangeQuery("tag", lower, lower + 6);
                    results = searcher.Search(GetKnnVectorQuery("field", RandomVector(dimension), 5, filter2), numDocs);
                    AssertEquals(5, results.totalHits.Value());
                    AssertEquals(results.totalHits.Value(), results.scoreDocs.Length);
                    ExpectThrows(typeof(NotSupportedException), (() => searcher.Search(GetThrowingKnnVectorQuery("field", RandomVector(dimension), 5, filter2), numDocs)));
                    // Test an unrestrictive filter and check we use approximate search
                    Query filter3 = IntPoint.NewRangeQuery("tag", lower, numDocs);
                    results = searcher.Search(GetThrowingKnnVectorQuery("field", RandomVector(dimension), 5, filter3), numDocs, new Sort(new SortField("tag", SortField.Type.INT)));
                    AssertEquals(5, results.totalHits.Value());
                    AssertEquals(results.totalHits.Value(), results.scoreDocs.Length);
                    foreach (ScoreDoc scoreDoc in results.scoreDocs)
                    {
                        FieldDoc fieldDoc = (FieldDoc)(scoreDoc);
                        AssertEquals(1, fieldDoc.fields.Length);
                        int tag = (int)(fieldDoc.fields[0]);
                        AssertTrue(lower <= tag && tag <= numDocs);
                    }

                    // Test a filter that exhausts visitedLimit in upper levels, and switches to exact search
                    Query filter4 = IntPoint.NewRangeQuery("tag", lower, lower + 2);
                    ExpectThrows(typeof(NotSupportedException), (() => searcher.Search(GetThrowingKnnVectorQuery("field", RandomVector(dimension), 1, filter4), numDocs)));
                }
            }
        }
    }

    /// <summary>
    /// Tests filtering when all vectors have the same score.
    /// </summary>
    [AwaitsFix(bugUrl: "https://github.com/apache/lucene/issues/11787")]
    public virtual void TestFilterWithSameScore()
    {
        int numDocs = 100;
        int dimension = AtLeast(5);
        using (Org.Apache.Lucene.Store.Directory d = NewDirectoryForTest())
        {
            // Always use the default kNN format to have predictable behavior around when it hits
            // visitedLimit. This is fine since the test targets AbstractKnnVectorQuery logic, not the kNN
            // format
            // implementation.
            Org.Apache.Lucene.Index.IndexWriterConfig iwc = new Org.Apache.Lucene.Index.IndexWriterConfig().SetCodec(TestUtil.GetDefaultCodec());
            Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(d, iwc);
            float[] vector = RandomVector(dimension);
            for (int i = 0; i < numDocs; i++)
            {
                Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
                doc.Add(GetKnnVectorField("field", vector));
                doc.Add(new IntPoint("tag", i));
                w.AddDocument(doc);
            }

            w.ForceMerge(1);
            w.Dispose();
            using (Org.Apache.Lucene.Index.DirectoryReader reader = DirectoryReader.Open(d))
            {
                IndexSearcher searcher = NewSearcher(reader);
                int lower = Random().NextInt(50);
                int size = 5;
                // Test a restrictive filter, which usually performs exact search
                Query filter1 = IntPoint.NewRangeQuery("tag", lower, lower + 6);
                TopDocs results = searcher.Search(GetKnnVectorQuery("field", RandomVector(dimension), size, filter1), size);
                AssertEquals(size, results.scoreDocs.Length);
                // Test an unrestrictive filter, which usually performs approximate search
                Query filter2 = IntPoint.NewRangeQuery("tag", lower, numDocs);
                results = searcher.Search(GetKnnVectorQuery("field", RandomVector(dimension), size, filter2), size);
                AssertEquals(size, results.scoreDocs.Length);
            }
        }
    }

    public virtual void TestDeletes()
    {
        using (Org.Apache.Lucene.Store.Directory dir = NewDirectoryForTest())
        using (Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig()))
        {
            int numDocs = AtLeast(100);
            int dim = 30;
            for (int i = 0; i < numDocs; ++i)
            {
                Org.Apache.Lucene.Document.Document d = new Org.Apache.Lucene.Document.Document();
                d.Add(new StringField("index", String.ValueOf(i), Field.Store.YES));
                if (Frequently())
                {
                    d.Add(GetKnnVectorField("vector", RandomVector(dim)));
                }

                w.AddDocument(d);
            }

            w.Commit();
            // Delete some documents at random, both those with and without vectors
            HashSet<Term> toDelete = new HashSet();
            for (int i = 0; i < 25; i++)
            {
                int index = Random().NextInt(numDocs);
                toDelete.Add(new Term("index", String.ValueOf(index)));
            }

            w.DeleteDocuments(toDelete.ToArray(new Term[0]));
            w.Commit();
            int hits = 50;
            using (IndexReader reader = DirectoryReader.Open(dir))
            {
                HashSet<string> allIds = new HashSet();
                IndexSearcher searcher = new IndexSearcher(reader);
                AbstractKnnVectorQuery query = GetKnnVectorQuery("vector", RandomVector(dim), hits);
                TopDocs topDocs = searcher.Search(query, numDocs);
                StoredFields storedFields = reader.StoredFields();
                foreach (ScoreDoc scoreDoc in topDocs.scoreDocs)
                {
                    Org.Apache.Lucene.Document.Document doc = storedFields.Document(scoreDoc.doc, Set.Of("index"));
                    string index = doc["index"];
                    AssertFalse("search returned a deleted document: " + index, toDelete.Contains(new Term("index", index)));
                    allIds.Add(index);
                }

                AssertEquals("search missed some documents", hits, allIds.Count);
            }
        }
    }

    public virtual void TestAllDeletes()
    {
        using (Org.Apache.Lucene.Store.Directory dir = NewDirectoryForTest())
        using (Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig()))
        {
            int numDocs = AtLeast(100);
            int dim = 30;
            for (int i = 0; i < numDocs; ++i)
            {
                Org.Apache.Lucene.Document.Document d = new Org.Apache.Lucene.Document.Document();
                d.Add(GetKnnVectorField("vector", RandomVector(dim)));
                w.AddDocument(d);
            }

            w.Commit();
            w.DeleteDocuments(new MatchAllDocsQuery());
            w.Commit();
            using (IndexReader reader = DirectoryReader.Open(dir))
            {
                IndexSearcher searcher = new IndexSearcher(reader);
                AbstractKnnVectorQuery query = GetKnnVectorQuery("vector", RandomVector(dim), numDocs);
                TopDocs topDocs = searcher.Search(query, numDocs);
                AssertEquals(0, topDocs.scoreDocs.Length);
            }
        }
    }

    // Test ghost fields, that have a field info but no values
    public virtual void TestMergeAwayAllValues()
    {
        int dim = 30;
        using (Org.Apache.Lucene.Store.Directory dir = NewDirectoryForTest())
        using (Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig()))
        {
            Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
            doc.Add(new StringField("id", "0", Field.Store.NO));
            w.AddDocument(doc);
            doc = new Org.Apache.Lucene.Document.Document();
            doc.Add(new StringField("id", "1", Field.Store.NO));
            doc.Add(GetKnnVectorField("field", RandomVector(dim)));
            w.AddDocument(doc);
            w.Commit();
            w.DeleteDocuments(new Term("id", "1"));
            w.ForceMerge(1);
            using (Org.Apache.Lucene.Index.DirectoryReader reader = DirectoryReader.Open(w))
            {
                LeafReader leafReader = GetOnlyLeafReader(reader);
                FieldInfo fi = leafReader.GetFieldInfos().FieldInfo("field");
                AssertNotNull(fi);
                KnnVectorValues vectorValues;
                switch (fi.GetVectorEncoding())
                {
                    case BYTE:
                        vectorValues = leafReader.GetByteVectorValues("field");
                        break;
                    case FLOAT32:
                        vectorValues = leafReader.GetFloatVectorValues("field");
                        break;
                    default:
                        throw new InvalidOperationException();
                        break;
                }

                AssertNotNull(vectorValues);
                AssertEquals(NO_MORE_DOCS, vectorValues.GetEnumerator().NextDoc());
            }
        }
    }

    /// <summary>
    /// Check that the query behaves reasonably when using a custom filter reader where there are no
    /// live docs.
    /// </summary>
    public virtual void TestNoLiveDocsReader()
    {
        Org.Apache.Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig();
        using (Org.Apache.Lucene.Store.Directory dir = NewDirectoryForTest())
        using (Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, iwc))
        {
            int numDocs = 10;
            int dim = 30;
            for (int i = 0; i < numDocs; ++i)
            {
                Org.Apache.Lucene.Document.Document d = new Org.Apache.Lucene.Document.Document();
                d.Add(new StringField("index", String.ValueOf(i), Field.Store.NO));
                d.Add(GetKnnVectorField("vector", RandomVector(dim)));
                w.AddDocument(d);
            }

            w.Commit();
            using (Org.Apache.Lucene.Index.DirectoryReader reader = DirectoryReader.Open(dir))
            {
                Org.Apache.Lucene.Index.DirectoryReader wrappedReader = new NoLiveDocsDirectoryReader(reader);
                IndexSearcher searcher = new IndexSearcher(wrappedReader);
                AbstractKnnVectorQuery query = GetKnnVectorQuery("vector", RandomVector(dim), numDocs);
                TopDocs topDocs = searcher.Search(query, numDocs);
                AssertEquals(0, topDocs.scoreDocs.Length);
            }
        }
    }

    /// <summary>
    /// Test that AbstractKnnVectorQuery optimizes the case where the filter query is backed by {@link
    /// BitSetIterator}.
    /// </summary>
    public virtual void TestBitSetQuery()
    {
        Org.Apache.Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig();
        using (Org.Apache.Lucene.Store.Directory dir = NewDirectoryForTest())
        using (Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, iwc))
        {
            int numDocs = 100;
            int dim = 30;
            for (int i = 0; i < numDocs; ++i)
            {
                Org.Apache.Lucene.Document.Document d = new Org.Apache.Lucene.Document.Document();
                d.Add(GetKnnVectorField("vector", RandomVector(dim)));
                w.AddDocument(d);
            }

            w.Commit();
            using (Org.Apache.Lucene.Index.DirectoryReader reader = DirectoryReader.Open(dir))
            {
                IndexSearcher searcher = new IndexSearcher(reader);
                Query filter = new ThrowingBitSetQuery(new FixedBitSet(numDocs));
                ExpectThrows(typeof(NotSupportedException), (() => searcher.Search(GetKnnVectorQuery("vector", RandomVector(dim), 10, filter), numDocs)));
            }
        }
    }

    /// <summary>
    /// Test functionality of {@link TimeLimitingKnnCollectorManager}.
    /// </summary>
    public virtual void TestTimeLimitingKnnCollectorManager()
    {
        using (Org.Apache.Lucene.Store.Directory indexStore = GetIndexStore("field", new float[] { 0, 1 }, new float[] { 1, 2 }, new float[] { 0, 0 }))
        using (IndexReader reader = DirectoryReader.Open(indexStore))
        {
            IndexSearcher searcher = NewSearcher(reader);
            KnnCollectorManager @delegate = new TopKnnCollectorManager(3, searcher);
            // A collector manager with no timeout
            TimeLimitingKnnCollectorManager noTimeoutManager = new TimeLimitingKnnCollectorManager(@delegate, null);
            KnnCollector noTimeoutCollector = noTimeoutManager.NewCollector(int.MaxValue, searcher.leafContexts[0]);
            // Check that a normal collector is created without timeout
            AssertFalse(noTimeoutCollector is TimeLimitingKnnCollectorManager.TimeLimitingKnnCollector);
            noTimeoutCollector.Collect(0, 0);
            AssertFalse(noTimeoutCollector.EarlyTerminated());
            // Check that results are complete
            TopDocs noTimeoutTopDocs = noTimeoutCollector.TopDocs();
            AssertEquals(TotalHits.Relation.EQUAL_TO, noTimeoutTopDocs.totalHits.Relation());
            AssertEquals(1, noTimeoutTopDocs.scoreDocs.Length);
            // A collector manager that immediately times out
            TimeLimitingKnnCollectorManager timeoutManager = new TimeLimitingKnnCollectorManager(@delegate, (() => true));
            KnnCollector timeoutCollector = timeoutManager.NewCollector(int.MaxValue, searcher.leafContexts[0]);
            // Check that a time limiting collector is created, which returns partial results
            AssertFalse(timeoutCollector is TopKnnCollector);
            timeoutCollector.Collect(0, 0);
            AssertTrue(timeoutCollector.EarlyTerminated());
            // Check that partial results are returned
            TopDocs timeoutTopDocs = timeoutCollector.TopDocs();
            AssertEquals(TotalHits.Relation.GREATER_THAN_OR_EQUAL_TO, timeoutTopDocs.totalHits.Relation());
            AssertEquals(1, timeoutTopDocs.scoreDocs.Length);
        }
    }

    /// <summary>
    /// Test that the query times out correctly.
    /// </summary>
    public virtual void TestTimeout()
    {
        using (Org.Apache.Lucene.Store.Directory indexStore = GetIndexStore("field", new float[] { 0, 1 }, new float[] { 1, 2 }, new float[] { 0, 0 }))
        using (IndexReader reader = DirectoryReader.Open(indexStore))
        {
            IndexSearcher searcher = NewSearcher(reader);
            AbstractKnnVectorQuery query = GetKnnVectorQuery("field", new float[] { 0.0F, 1.0F }, 2);
            AbstractKnnVectorQuery exactQuery = GetKnnVectorQuery("field", new float[] { 0.0F, 1.0F }, 10, new MatchAllDocsQuery());
            // Expect some results without timeout
            AssertEquals(2, searcher.Count(query));
            // Same for exact search
            AssertEquals(3, searcher.Count(exactQuery));
            // Immediately timeout
            searcher.SetTimeout((() => true));
            // Expect no results with the timeout
            AssertEquals(0, searcher.Count(query));
            // Same for exact search
            AssertEquals(0, searcher.Count(exactQuery));
            // Only score 1 doc
            searcher.SetTimeout(new CountingQueryTimeout(1));
            // Note: We get partial results when the HNSW graph has 1 layer, but no results for > 1 layer
            // because the timeout is exhausted while finding the best entry node for the last level
            // Expect at most 1 result
            AssertTrue(searcher.Count(query) <= 1);
            // Only score 1 doc
            searcher.SetTimeout(new CountingQueryTimeout(1));
            // Expect only 1 result
            AssertEquals(1, searcher.Count(exactQuery));
        }
    }

    /// <summary>
    /// Creates a new directory and adds documents with the given vectors as kNN vector fields
    /// </summary>
    internal virtual Org.Apache.Lucene.Store.Directory GetIndexStore(string field, params float[] contents)
    {
        return GetIndexStore(field, VectorSimilarityFunction.EUCLIDEAN, contents);
    }

    /// <summary>
    /// Creates a new directory and adds documents with the given vectors with similarity as kNN vector
    /// fields
    /// </summary>
    internal virtual Org.Apache.Lucene.Store.Directory GetIndexStore(string field, VectorSimilarityFunction vectorSimilarityFunction, params float[] contents)
    {
        Org.Apache.Lucene.Store.Directory indexStore = NewDirectoryForTest();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), indexStore);
        for (int i = 0; i < contents.Length; ++i)
        {
            Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
            doc.Add(GetKnnVectorField(field, contents[i], vectorSimilarityFunction));
            doc.Add(new StringField("id", "id" + i, Field.Store.YES));
            writer.AddDocument(doc);
            if (RandomBoolean())
            {
                // Add some documents without a vector
                for (int j = 0; j < RandomIntBetween(1, 5); j++)
                {
                    doc = new Org.Apache.Lucene.Document.Document();
                    doc.Add(new StringField("other", "value", Field.Store.NO));
                    // Add fields that will be matched by our test filters but won't have vectors
                    doc.Add(new StringField("id", "id" + j, Field.Store.YES));
                    writer.AddDocument(doc);
                }
            }
        }

        // Add some documents without a vector
        for (int i = 0; i < 5; i++)
        {
            Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
            doc.Add(new StringField("other", "value", Field.Store.NO));
            writer.AddDocument(doc);
        }

        writer.Dispose();
        return indexStore;
    }

    /// <summary>
    /// Creates a new directory and adds documents with the given vectors as kNN vector fields,
    /// preserving the order of the added documents.
    /// </summary>
    private Org.Apache.Lucene.Store.Directory GetStableIndexStore(string field, params float[] contents)
    {
        Org.Apache.Lucene.Store.Directory indexStore = NewDirectoryForTest();
        using (Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(indexStore, new Org.Apache.Lucene.Index.IndexWriterConfig()))
        {
            for (int i = 0; i < contents.Length; ++i)
            {
                Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
                doc.Add(GetKnnVectorField(field, contents[i]));
                doc.Add(new StringField("id", "id" + i, Field.Store.YES));
                writer.AddDocument(doc);
            }

            // Add some documents without a vector
            for (int i = 0; i < 5; i++)
            {
                Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
                doc.Add(new StringField("other", "value", Field.Store.NO));
                writer.AddDocument(doc);
            }
        }

        return indexStore;
    }

    private void AssertMatches(IndexSearcher searcher, Query q, int expectedMatches)
    {
        ScoreDoc[] result = searcher.Search(q, 1000).scoreDocs;
        AssertEquals(expectedMatches, result.Length);
    }

    internal virtual void AssertIdMatches(IndexReader reader, string expectedId, ScoreDoc scoreDoc)
    {
        string actualId = reader.StoredFields().Document(scoreDoc.doc)["id"];
        AssertEquals(expectedId, actualId);
    }

    internal virtual void AssertDocScoreQueryToString(Query query)
    {
        string queryString = query.ToString("ignored");
        // The string should contain matching docIds and their score.
        // Since a forceMerge could occur in this test, we must not assert that a specific doc_id is
        // matched
        // But that instead the string format is expected and that the max score is 1.0
        AssertTrue(queryString.Matches("DocAndScoreQuery\\[\\d+,...]\\[\\d+.\\d+,...],1.0"));
    }

    /// <summary>
    /// A version of {@link AbstractKnnVectorQuery} that throws an error when an exact search is run.
    /// This allows us to check what search strategy is being used.
    /// </summary>
    private class NoLiveDocsDirectoryReader : FilterDirectoryReader
    {
        private NoLiveDocsDirectoryReader(Org.Apache.Lucene.Index.DirectoryReader @in) : base(@in, new AnonymousOrgApacheLuceneIndexFilterDirectoryReaderSubReaderWrapper())
        {
        }

        private sealed class AnonymousOrgApacheLuceneIndexFilterDirectoryReaderSubReaderWrapper : Org.Apache.Lucene.Index.FilterDirectoryReader.SubReaderWrapper
        {
            public override LeafReader Wrap(LeafReader reader)
            {
                return new NoLiveDocsLeafReader(reader);
            }
        }

        protected override Org.Apache.Lucene.Index.DirectoryReader DoWrapDirectoryReader(Org.Apache.Lucene.Index.DirectoryReader @in)
        {
            return new NoLiveDocsDirectoryReader(@in);
        }

        public override CacheHelper GetReaderCacheHelper()
        {
            return @in.GetReaderCacheHelper();
        }
    }

    private class NoLiveDocsLeafReader : FilterLeafReader
    {
        private NoLiveDocsLeafReader(LeafReader @in) : base(@in)
        {
        }

        public override int NumDocs()
        {
            return 0;
        }

        public override Bits GetLiveDocs()
        {
            return new Bits.MatchNoBits(@in.MaxDoc());
        }

        public override CacheHelper GetReaderCacheHelper()
        {
            return @in.GetReaderCacheHelper();
        }

        public override CacheHelper GetCoreCacheHelper()
        {
            return @in.GetCoreCacheHelper();
        }
    }

    internal class ThrowingBitSetQuery : Query
    {
        private readonly FixedBitSet docs;
        internal ThrowingBitSetQuery(FixedBitSet docs)
        {
            this.docs = docs;
        }

        public override Weight CreateWeight(IndexSearcher searcher, ScoreMode scoreMode, float boost)
        {
            return new AnonymousConstantScoreWeight(this, boost, this, scoreMode);
        }

        private sealed class AnonymousBitSetIterator : BitSetIterator
        {
            public override Org.Apache.Lucene.Util.BitSet GetBitSet()
            {
                throw new NotSupportedException("reusing BitSet is not supported");
            }
        }

        private sealed class AnonymousConstantScoreWeight : ConstantScoreWeight
        {
            public override ScorerSupplier ScorerSupplier(LeafReaderContext context)
            {
                BitSetIterator bitSetIterator = new AnonymousBitSetIterator(this.pclass.docs, this.pclass.docs.ApproximateCardinality());
                var scorer = new ConstantScoreScorer(Score(), scoreMode, bitSetIterator);
                return new DefaultScorerSupplier(scorer);
            }

            public override bool IsCacheable(LeafReaderContext ctx)
            {
                return false;
            }

            private readonly Org.Apache.Lucene.Search.Query query;
            private readonly float boost;
            private readonly ThrowingBitSetQuery pclass;
            private readonly ScoreMode scoreMode;
            public AnonymousConstantScoreWeight(Org.Apache.Lucene.Search.Query query, float boost, ThrowingBitSetQuery pclass, ScoreMode scoreMode) : base(query, boost)
            {
                this.boost = boost;
                this.pclass = pclass;
                this.scoreMode = scoreMode;
            }
        }

        public override void Visit(QueryVisitor visitor)
        {
        }

        public override string ToString(string field)
        {
            return "throwingBitSetQuery";
        }

        public override bool Equals(object other)
        {
            return SameClassAs(other) && docs.Equals(((ThrowingBitSetQuery)(other)).docs);
        }

        public override int GetHashCode()
        {
            return 31 * ClassHash() + docs.GetHashCode();
        }
    }

    public virtual void TestSameFieldDifferentFormats()
    {
        using (Org.Apache.Lucene.Store.Directory directory = NewDirectoryForTest())
        {
            MockAnalyzer mockAnalyzer = new MockAnalyzer(Random());
            Org.Apache.Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig(mockAnalyzer);
            KnnVectorsFormat format1 = RandomVectorFormat(VectorEncoding.FLOAT32);
            KnnVectorsFormat format2 = RandomVectorFormat(VectorEncoding.FLOAT32);
            iwc.SetCodec(new AnonymousAssertingCodec());
            using (Org.Apache.Lucene.Index.IndexWriter iwriter = new Org.Apache.Lucene.Index.IndexWriter(directory, iwc))
            {
                Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
                doc.Add(GetKnnVectorField("field1", new float[] { 1, 1, 1 }));
                iwriter.AddDocument(doc);
                doc.Clear();
                doc.Add(GetKnnVectorField("field1", new float[] { 1, 2, 3 }));
                iwriter.AddDocument(doc);
                iwriter.Commit();
            }

            iwc = NewIndexWriterConfig(mockAnalyzer);
            iwc.SetCodec(new AnonymousAssertingCodec1());
            using (Org.Apache.Lucene.Index.IndexWriter iwriter = new Org.Apache.Lucene.Index.IndexWriter(directory, iwc))
            {
                Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
                doc.Clear();
                doc.Add(GetKnnVectorField("field1", new float[] { 1, 1, 2 }));
                iwriter.AddDocument(doc);
                doc.Clear();
                doc.Add(GetKnnVectorField("field1", new float[] { 4, 5, 6 }));
                iwriter.AddDocument(doc);
                iwriter.Commit();
            }

            using (IndexReader ireader = DirectoryReader.Open(directory))
            {
                AbstractKnnVectorQuery vectorQuery = GetKnnVectorQuery("field1", new float[] { 1, 2, 3 }, 10);
                TopDocs hits1 = new IndexSearcher(ireader).Search(vectorQuery, 4);
                AssertEquals(4, hits1.scoreDocs.Length);
            }
        }
    }

    private sealed class AnonymousAssertingCodec : AssertingCodec
    {
        public override KnnVectorsFormat GetKnnVectorsFormatForField(string field)
        {
            return format1;
        }
    }

    private sealed class AnonymousAssertingCodec1 : AssertingCodec
    {
        public override KnnVectorsFormat GetKnnVectorsFormatForField(string field)
        {
            return format2;
        }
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
}