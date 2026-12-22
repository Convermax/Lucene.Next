using Lucene.Document;
using Lucene.Index;
using Lucene.Search.Similarities;
using Lucene.Store;
using Lucene.Tests.Search;
using Lucene.Tests.Util;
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
public class TestLogOddsFusionQuery : LuceneTestCase
{
    private static readonly float BSQ_ALPHA = 0.5F;
    private static readonly float BSQ_BETA = 3.0F;
    /// <summary>
    /// Wraps a query with BayesianScoreQuery for sigmoid calibration to (0,1).
    /// </summary>
    private static Query Bayesian(Query q)
    {
        return new BayesianScoreQuery(q, BSQ_ALPHA, BSQ_BETA);
    }

    private Lucene.Store.Directory dir;
    private IndexReader reader;
    private IndexSearcher searcher;
    public override void SetUp()
    {
        base.SetUp();
        dir = NewDirectory();
        Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(dir, new Lucene.Index.IndexWriterConfig());
        Lucene.Document.Document doc0 = new Lucene.Document.Document();
        doc0.Add(new TextField("body", "alpha beta gamma", Field.Store.YES));
        writer.AddDocument(doc0);
        Lucene.Document.Document doc1 = new Lucene.Document.Document();
        doc1.Add(new TextField("body", "alpha gamma delta", Field.Store.YES));
        writer.AddDocument(doc1);
        Lucene.Document.Document doc2 = new Lucene.Document.Document();
        doc2.Add(new TextField("body", "beta gamma delta", Field.Store.YES));
        writer.AddDocument(doc2);
        Lucene.Document.Document doc3 = new Lucene.Document.Document();
        doc3.Add(new TextField("body", "gamma delta epsilon", Field.Store.YES));
        writer.AddDocument(doc3);
        writer.ForceMerge(1);
        reader = DirectoryReader.Open(writer);
        writer.Dispose();
        searcher = new IndexSearcher(reader);
        searcher.SetSimilarity(new BM25Similarity());
    }

    public override void TearDown()
    {
        reader.Dispose();
        dir.Dispose();
        base.TearDown();
    }

    public virtual void TestBasicFusion()
    {
        Query q1 = Bayesian(new TermQuery(new Term("body", "alpha")));
        Query q2 = Bayesian(new TermQuery(new Term("body", "beta")));
        LogOddsFusionQuery loq = new LogOddsFusionQuery(DummyArrays.AsList(q1, q2), 0.5F);
        QueryUtils.Check(Random(), loq, searcher);
        ScoreDoc[] hits = searcher.Search(loq, 10).scoreDocs;
        AssertTrue("should have at least 1 hit", hits.Length >= 1);
        foreach (ScoreDoc hit in hits)
        {
            AssertTrue("score should be > 0, got " + hit.score, hit.score > 0);
            AssertTrue("score should be < 1, got " + hit.score, hit.score < 1);
        }

        if (hits.Length >= 2)
        {
            AssertTrue("doc matching both terms should score higher than doc matching one", hits[0].score >= hits[1].score);
        }
    }

    public virtual void TestSingleClauseRewrite()
    {
        Query sub = Bayesian(new TermQuery(new Term("body", "alpha")));
        LogOddsFusionQuery loq = new LogOddsFusionQuery(Collections.SingletonList(sub));
        Query rewritten = searcher.Rewrite(loq);
        AssertTrue("single clause should rewrite to BayesianScoreQuery, got " + rewritten.GetType().GetName(), rewritten is BayesianScoreQuery);
    }

    public virtual void TestEmptyClauseRewrite()
    {
        LogOddsFusionQuery loq = new LogOddsFusionQuery(Collections.EmptyList<Query>(), 0.5F);
        Query rewritten = searcher.Rewrite(loq);
        AssertEquals(MatchNoDocsQuery.INSTANCE, rewritten);
    }

    public virtual void TestRewriteAllMatchNoDocs()
    {
        Query q1 = new MatchNoDocsQuery("q1");
        Query q2 = new MatchNoDocsQuery("q2");
        LogOddsFusionQuery loq = new LogOddsFusionQuery(DummyArrays.AsList(q1, q2), 0.5F);
        Query rewritten = searcher.Rewrite(loq);
        AssertEquals(MatchNoDocsQuery.INSTANCE, rewritten);
    }

    public virtual void TestRewriteSingleSurvivor()
    {
        Query q1 = Bayesian(new TermQuery(new Term("body", "alpha")));
        Query q2 = new MatchNoDocsQuery("q2");
        LogOddsFusionQuery loq = new LogOddsFusionQuery(DummyArrays.AsList(q1, q2), 0.5F);
        Query rewritten = searcher.Rewrite(loq);
        AssertEquals(q1, rewritten);
    }

    public virtual void TestRewriteFilterMatchNoDocs()
    {
        Query q1 = Bayesian(new TermQuery(new Term("body", "alpha")));
        Query q2 = Bayesian(new TermQuery(new Term("body", "beta")));
        Query q3 = new MatchNoDocsQuery("q3");
        LogOddsFusionQuery loq = new LogOddsFusionQuery(DummyArrays.AsList(q1, q2, q3), 0.5F);
        Query rewritten = searcher.Rewrite(loq);
        LogOddsFusionQuery expected = new LogOddsFusionQuery(DummyArrays.AsList(q1, q2), 0.5F);
        AssertEquals(expected, rewritten);
    }

    public virtual void TestRewriteFilterMatchNoDocsWithAlpha()
    {
        Query q1 = Bayesian(new TermQuery(new Term("body", "alpha")));
        Query q2 = Bayesian(new TermQuery(new Term("body", "beta")));
        Query q3 = new MatchNoDocsQuery("q3");
        LogOddsFusionQuery loq = new LogOddsFusionQuery(DummyArrays.AsList(q1, q2, q3), 0.3F);
        Query rewritten = searcher.Rewrite(loq);
        LogOddsFusionQuery expected = new LogOddsFusionQuery(DummyArrays.AsList(q1, q2), 0.3F);
        AssertEquals(expected, rewritten);
    }

    public virtual void TestRewriteFilterMatchNoDocsWithWeights()
    {
        Query q1 = Bayesian(new TermQuery(new Term("body", "alpha")));
        Query q2 = Bayesian(new TermQuery(new Term("body", "beta")));
        Query q3 = new MatchNoDocsQuery("q3");
        float[] weights = new[]
        {
            0.4F,
            0.4F,
            0.2F
        };
        LogOddsFusionQuery loq = new LogOddsFusionQuery(DummyArrays.AsList(q1, q2, q3), 0.5F, weights);
        Query rewritten = searcher.Rewrite(loq);
        AssertTrue("should rewrite to LogOddsFusionQuery", rewritten is LogOddsFusionQuery);
        LogOddsFusionQuery result = (LogOddsFusionQuery)(rewritten);
        AssertEquals(2, result.GetClauses().Count);
        float[] resultWeights = result.GetWeights();
        AssertNotNull(resultWeights);
        AssertEquals(2, resultWeights.Length);
        AssertEquals(0.5F, resultWeights[0], 1E-6F);
        AssertEquals(0.5F, resultWeights[1], 1E-6F);
    }

    public virtual void TestRewriteFilterMatchNoDocsWithLogitBounds()
    {
        Query q1 = Bayesian(new TermQuery(new Term("body", "alpha")));
        Query q2 = Bayesian(new TermQuery(new Term("body", "beta")));
        Query q3 = new MatchNoDocsQuery("q3");
        float[] weights = new[]
        {
            0.4F,
            0.4F,
            0.2F
        };
        float[] logitMin = new[]
        {
            -5F,
            -4F,
            -3F
        };
        float[] logitMax = new[]
        {
            5F,
            4F,
            3F
        };
        LogOddsFusionQuery loq = new LogOddsFusionQuery(DummyArrays.AsList(q1, q2, q3), 0.5F, weights, logitMin, logitMax);
        Query rewritten = searcher.Rewrite(loq);
        AssertTrue("should rewrite to LogOddsFusionQuery", rewritten is LogOddsFusionQuery);
        LogOddsFusionQuery result = (LogOddsFusionQuery)(rewritten);
        AssertEquals(2, result.GetClauses().Count);
    }

    public virtual void TestAlphaValues()
    {
        Query q1 = Bayesian(new TermQuery(new Term("body", "alpha")));
        Query q2 = Bayesian(new TermQuery(new Term("body", "beta")));
        foreach (float alpha in new float[]
        {
            0.0F,
            0.5F,
            1.0F
        }

        )
        {
            LogOddsFusionQuery loq = new LogOddsFusionQuery(DummyArrays.AsList(q1, q2), alpha);
            ScoreDoc[] hits = searcher.Search(loq, 10).scoreDocs;
            AssertTrue("alpha=" + alpha + " should have hits", hits.Length > 0);
            foreach (ScoreDoc hit in hits)
            {
                AssertTrue("score should be finite and > 0", Float.IsFinite(hit.score) && hit.score > 0);
                AssertTrue("score should be < 1", hit.score < 1);
            }
        }
    }

    public virtual void TestIllegalAlpha()
    {
        ExpectThrows(typeof(ArgumentException), (() => new LogOddsFusionQuery(Collections.EmptyList<Query>(), -0.1F)));
        ExpectThrows(typeof(ArgumentException), (() => new LogOddsFusionQuery(Collections.EmptyList<Query>(), 1.1F)));
        ExpectThrows(typeof(ArgumentException), (() => new LogOddsFusionQuery(Collections.EmptyList<Query>(), Float.NaN)));
    }

    public virtual void TestNonMatchingSubQueries()
    {
        Query q1 = Bayesian(new TermQuery(new Term("body", "nonexistent1")));
        Query q2 = Bayesian(new TermQuery(new Term("body", "nonexistent2")));
        LogOddsFusionQuery loq = new LogOddsFusionQuery(DummyArrays.AsList(q1, q2), 0.5F);
        AssertEquals("no docs should match", 0, searcher.Search(loq, 10).scoreDocs.Length);
    }

    public virtual void TestExplanation()
    {
        Query q1 = Bayesian(new TermQuery(new Term("body", "alpha")));
        Query q2 = Bayesian(new TermQuery(new Term("body", "beta")));
        LogOddsFusionQuery loq = new LogOddsFusionQuery(DummyArrays.AsList(q1, q2), 0.5F);
        Weight w = searcher.CreateWeight(searcher.Rewrite(loq), ScoreMode.COMPLETE, 1);
        LeafReaderContext context = searcher.GetIndexReader().Leaves()[0];
        Explanation expl = w.Explain(context, 0);
        AssertTrue("doc0 should match", expl.IsMatch());
        AssertTrue("should mention log-odds", expl.GetDescription().Contains("log-odds"));
        Explanation noMatch = w.Explain(context, 3);
        AssertFalse("doc3 should not match", noMatch.IsMatch());
    }

    public virtual void TestEqualsAndHashCode()
    {
        Query q1 = Bayesian(new TermQuery(new Term("body", "alpha")));
        Query q2 = Bayesian(new TermQuery(new Term("body", "beta")));
        LogOddsFusionQuery a = new LogOddsFusionQuery(DummyArrays.AsList(q1, q2), 0.5F);
        LogOddsFusionQuery b = new LogOddsFusionQuery(DummyArrays.AsList(q1, q2), 0.5F);
        LogOddsFusionQuery c = new LogOddsFusionQuery(DummyArrays.AsList(q1, q2), 0.3F);
        LogOddsFusionQuery d = new LogOddsFusionQuery(DummyArrays.AsList(q2, q1), 0.5F);
        AssertEquals(a, b);
        AssertEquals(a.GetHashCode(), b.GetHashCode());
        AssertNotEquals(a, c);
        AssertEquals(a, d);
    }

    public virtual void TestQueryUtils()
    {
        Query q1 = Bayesian(new TermQuery(new Term("body", "alpha")));
        Query q2 = Bayesian(new TermQuery(new Term("body", "beta")));
        LogOddsFusionQuery loq = new LogOddsFusionQuery(DummyArrays.AsList(q1, q2), 0.5F);
        QueryUtils.Check(Random(), loq, searcher);
    }

    public virtual void TestMaxScoreCorrectness()
    {
        Query q1 = Bayesian(new TermQuery(new Term("body", "alpha")));
        Query q2 = Bayesian(new TermQuery(new Term("body", "beta")));
        LogOddsFusionQuery loq = new LogOddsFusionQuery(DummyArrays.AsList(q1, q2), 0.5F);
        CheckHits.CheckTopScores(Random(), loq, searcher);
    }

    public virtual void TestToString()
    {
        Query q1 = new TermQuery(new Term("body", "alpha"));
        Query q2 = new TermQuery(new Term("body", "beta"));
        LogOddsFusionQuery loq = new LogOddsFusionQuery(DummyArrays.AsList(q1, q2), 0.5F);
        string str = loq.ToString("body");
        AssertTrue("should contain LogOdds", str.Contains("LogOdds"));
        AssertTrue("should contain alpha", str.Contains("0.5"));
    }

    public virtual void TestThreeWayCombination()
    {
        Query q1 = Bayesian(new TermQuery(new Term("body", "alpha")));
        Query q2 = Bayesian(new TermQuery(new Term("body", "beta")));
        Query q3 = Bayesian(new TermQuery(new Term("body", "gamma")));
        LogOddsFusionQuery loq = new LogOddsFusionQuery(DummyArrays.AsList(q1, q2, q3), 0.5F);
        QueryUtils.Check(Random(), loq, searcher);
        ScoreDoc[] hits = searcher.Search(loq, 10).scoreDocs;
        AssertTrue("should have hits", hits.Length > 0);
        foreach (ScoreDoc hit in hits)
        {
            AssertTrue("score in (0,1)", hit.score > 0 && hit.score < 1);
        }
    }

    public virtual void TestMultiFieldHybridSearch()
    {
        Lucene.Store.Directory hybridDir = NewDirectory();
        Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(hybridDir, new Lucene.Index.IndexWriterConfig());
        Lucene.Document.Document doc0 = new Lucene.Document.Document();
        doc0.Add(new TextField("title", "lucene search engine", Field.Store.YES));
        doc0.Add(new TextField("body", "lucene is a full-text search library", Field.Store.YES));
        writer.AddDocument(doc0);
        Lucene.Document.Document doc1 = new Lucene.Document.Document();
        doc1.Add(new TextField("title", "lucene search engine", Field.Store.YES));
        doc1.Add(new TextField("body", "this is about information retrieval", Field.Store.YES));
        writer.AddDocument(doc1);
        Lucene.Document.Document doc2 = new Lucene.Document.Document();
        doc2.Add(new TextField("title", "database systems overview", Field.Store.YES));
        doc2.Add(new TextField("body", "relational databases use SQL", Field.Store.YES));
        writer.AddDocument(doc2);
        writer.ForceMerge(1);
        writer.Dispose();
        IndexReader hybridReader = DirectoryReader.Open(hybridDir);
        IndexSearcher hybridSearcher = new IndexSearcher(hybridReader);
        hybridSearcher.SetSimilarity(new BM25Similarity());
        Query titleQuery = Bayesian(new TermQuery(new Term("title", "lucene")));
        Query bodyQuery = Bayesian(new TermQuery(new Term("body", "lucene")));
        LogOddsFusionQuery hybridQuery = new LogOddsFusionQuery(DummyArrays.AsList(titleQuery, bodyQuery), 0.5F);
        ScoreDoc[] hits = hybridSearcher.Search(hybridQuery, 10).scoreDocs;
        AssertEquals("should have 2 hits", 2, hits.Length);
        foreach (ScoreDoc hit in hits)
        {
            AssertTrue("score in (0,1)", hit.score > 0F && hit.score < 1F);
        }

        // doc0 matches both fields, doc1 matches title only
        AssertEquals("doc0 should rank first", 0, hits[0].doc);
        AssertTrue("doc0 (" + hits[0].score + ") > doc1 (" + hits[1].score + ")", hits[0].score > hits[1].score);
        hybridReader.Dispose();
        hybridDir.Dispose();
    }

    public virtual void TestMoreSignalsIncreaseScore()
    {
        Lucene.Store.Directory signalDir = NewDirectory();
        Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(signalDir, new Lucene.Index.IndexWriterConfig());
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(new TextField("f1", "search engine optimization", Field.Store.NO));
        doc.Add(new TextField("f2", "search algorithms and data structures", Field.Store.NO));
        doc.Add(new TextField("f3", "search relevance tuning", Field.Store.NO));
        writer.AddDocument(doc);
        writer.ForceMerge(1);
        writer.Dispose();
        IndexReader signalReader = DirectoryReader.Open(signalDir);
        IndexSearcher signalSearcher = new IndexSearcher(signalReader);
        signalSearcher.SetSimilarity(new BM25Similarity());
        Query q1 = Bayesian(new TermQuery(new Term("f1", "search")));
        Query q2 = Bayesian(new TermQuery(new Term("f2", "search")));
        Query q3 = Bayesian(new TermQuery(new Term("f3", "search")));
        float score1 = signalSearcher.Search(q1, 1).scoreDocs[0].score;
        LogOddsFusionQuery twoSignals = new LogOddsFusionQuery(DummyArrays.AsList(q1, q2), 0.5F);
        float score2 = signalSearcher.Search(twoSignals, 1).scoreDocs[0].score;
        LogOddsFusionQuery threeSignals = new LogOddsFusionQuery(DummyArrays.AsList(q1, q2, q3), 0.5F);
        float score3 = signalSearcher.Search(threeSignals, 1).scoreDocs[0].score;
        // With softplus gating, more matching signals always produce >= score.
        AssertTrue("3 >= 2 signals", score3 >= score2);
        AssertTrue("2 >= 1 signal", score2 >= score1);
        AssertTrue("all in (0,1)", score1 > 0 && score1 < 1 && score2 > 0 && score3 < 1);
        signalReader.Dispose();
        signalDir.Dispose();
    }

    private static readonly int HYBRID_NUM_FILLER = 196;
    private static readonly float[] QUERY_A = Normalize(new float[] { 1.0F, 0.0F, 0.0F });
    private Lucene.Store.Directory hybridDir;
    private IndexReader hybridReader;
    private IndexSearcher hybridSearcher;
    private void BuildHybridIndex()
    {
        hybridDir = NewDirectory();
        Lucene.Index.IndexWriterConfig config = new Lucene.Index.IndexWriterConfig();
        config.SetCodec(TestUtil.GetDefaultCodec());
        Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(hybridDir, config);
        // doc0: text match + vector near queryA
        Lucene.Document.Document doc0 = new Lucene.Document.Document();
        doc0.Add(new TextField("body", "lucene search engine optimization library", Field.Store.NO));
        doc0.Add(new KnnFloatVectorField("embedding", Normalize(new float[] { 0.95F, 0.05F, 0.0F }), VectorSimilarityFunction.COSINE));
        writer.AddDocument(doc0);
        // doc1: text match + vector far from queryA
        Lucene.Document.Document doc1 = new Lucene.Document.Document();
        doc1.Add(new TextField("body", "lucene full text search library index", Field.Store.NO));
        doc1.Add(new KnnFloatVectorField("embedding", Normalize(new float[] { 0.0F, 0.0F, 1.0F }), VectorSimilarityFunction.COSINE));
        writer.AddDocument(doc1);
        // doc2: no text match + vector near queryA
        Lucene.Document.Document doc2 = new Lucene.Document.Document();
        doc2.Add(new TextField("body", "unrelated topic about cooking recipes", Field.Store.NO));
        doc2.Add(new KnnFloatVectorField("embedding", Normalize(new float[] { 0.90F, 0.10F, 0.0F }), VectorSimilarityFunction.COSINE));
        writer.AddDocument(doc2);
        // doc3: neither
        Lucene.Document.Document doc3 = new Lucene.Document.Document();
        doc3.Add(new TextField("body", "gardening tips for spring planting", Field.Store.NO));
        doc3.Add(new KnnFloatVectorField("embedding", Normalize(new float[] { 0.0F, 1.0F, 0.0F }), VectorSimilarityFunction.COSINE));
        writer.AddDocument(doc3);
        // Filler docs with vectors away from queryA
        for (int i = 0; i < HYBRID_NUM_FILLER; i++)
        {
            Lucene.Document.Document filler = new Lucene.Document.Document();
            filler.Add(new TextField("body", "filler document about topic " + i, Field.Store.NO));
            float y = (float)(Math.Sin(i * 0.1));
            float z = (float)(Math.Cos(i * 0.1));
            filler.Add(new KnnFloatVectorField("embedding", Normalize(new float[] { 0.0F, y, z }), VectorSimilarityFunction.COSINE));
            writer.AddDocument(filler);
        }

        writer.ForceMerge(1);
        writer.Dispose();
        hybridReader = DirectoryReader.Open(hybridDir);
        hybridSearcher = new IndexSearcher(hybridReader);
        hybridSearcher.SetSimilarity(new BM25Similarity());
    }

    private void CloseHybridIndex()
    {
        hybridReader.Dispose();
        hybridDir.Dispose();
    }

    public virtual void TestTextAndVectorHybridSearch()
    {
        BuildHybridIndex();
        try
        {
            // Text query wrapped with BayesianScoreQuery -> probability in (0,1)
            Query textQuery = Bayesian(new TermQuery(new Term("body", "lucene")));
            // KNN COSINE already produces (0,1) scores via (1+cos)/2
            Query vectorQuery = new KnnFloatVectorQuery("embedding", QUERY_A, 10);
            LogOddsFusionQuery hybridQuery = new LogOddsFusionQuery(DummyArrays.AsList(textQuery, vectorQuery), 0.5F);
            ScoreDoc[] hits = hybridSearcher.Search(hybridQuery, 10).scoreDocs;
            AssertTrue("should have hits", hits.Length >= 3);
            foreach (ScoreDoc hit in hits)
            {
                AssertTrue("score > 0", hit.score > 0F);
                AssertTrue("score < 1", hit.score < 1F);
            }

            // doc0 matches both text and vector
            AssertEquals("doc0 (text+vector) should rank first", 0, hits[0].doc);
            AssertTrue("doc0 > second", hits[0].score > hits[1].score);
        }
        finally
        {
            CloseHybridIndex();
        }
    }

    public virtual void TestVectorAndTextBothContribute()
    {
        BuildHybridIndex();
        try
        {
            Query textQuery = Bayesian(new TermQuery(new Term("body", "lucene")));
            Query vectorQuery = new KnnFloatVectorQuery("embedding", QUERY_A, 10);
            // Verify KNN returns doc0 and doc2
            ScoreDoc[] knnHits = hybridSearcher.Search(vectorQuery, 10).scoreDocs;
            bool knnFoundDoc0 = false;
            bool knnFoundDoc2 = false;
            foreach (ScoreDoc hit in knnHits)
            {
                if (hit.doc == 0)
                    knnFoundDoc0 = true;
                if (hit.doc == 2)
                    knnFoundDoc2 = true;
            }

            AssertTrue("KNN should return doc0", knnFoundDoc0);
            AssertTrue("KNN should return doc2", knnFoundDoc2);
            LogOddsFusionQuery hybridQuery = new LogOddsFusionQuery(DummyArrays.AsList(textQuery, vectorQuery), 0.5F);
            ScoreDoc[] hits = hybridSearcher.Search(hybridQuery, 20).scoreDocs;
            bool foundTextOnly = false;
            bool foundVectorOnly = false;
            foreach (ScoreDoc hit in hits)
            {
                if (hit.doc == 1)
                    foundTextOnly = true;
                if (hit.doc == 2)
                    foundVectorOnly = true;
            }

            AssertTrue("text-only doc1 should appear", foundTextOnly);
            AssertTrue("vector-only doc2 should appear", foundVectorOnly);
        }
        finally
        {
            CloseHybridIndex();
        }
    }

    public virtual void TestMultipleVectorFields()
    {
        float[] queryA = Normalize(new float[] { 1.0F, 0.0F });
        float[] queryB = Normalize(new float[] { 0.0F, 1.0F });
        Lucene.Store.Directory testDir = NewDirectory();
        Lucene.Index.IndexWriterConfig config = new Lucene.Index.IndexWriterConfig();
        config.SetCodec(TestUtil.GetDefaultCodec());
        Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(testDir, config);
        Lucene.Document.Document doc0 = new Lucene.Document.Document();
        doc0.Add(new KnnFloatVectorField("emb_a", Normalize(new float[] { 0.95F, 0.05F }), VectorSimilarityFunction.COSINE));
        doc0.Add(new KnnFloatVectorField("emb_b", Normalize(new float[] { 0.05F, 0.95F }), VectorSimilarityFunction.COSINE));
        writer.AddDocument(doc0);
        Lucene.Document.Document doc1 = new Lucene.Document.Document();
        doc1.Add(new KnnFloatVectorField("emb_a", Normalize(new float[] { 0.90F, 0.10F }), VectorSimilarityFunction.COSINE));
        doc1.Add(new KnnFloatVectorField("emb_b", Normalize(new float[] { 1.0F, 0.0F }), VectorSimilarityFunction.COSINE));
        writer.AddDocument(doc1);
        Lucene.Document.Document doc2 = new Lucene.Document.Document();
        doc2.Add(new KnnFloatVectorField("emb_a", Normalize(new float[] { 0.0F, 1.0F }), VectorSimilarityFunction.COSINE));
        doc2.Add(new KnnFloatVectorField("emb_b", Normalize(new float[] { 0.10F, 0.90F }), VectorSimilarityFunction.COSINE));
        writer.AddDocument(doc2);
        writer.ForceMerge(1);
        writer.Dispose();
        IndexReader testReader = DirectoryReader.Open(testDir);
        IndexSearcher testSearcher = NewSearcher(testReader);
        Query vecQueryA = new KnnFloatVectorQuery("emb_a", queryA, 3);
        Query vecQueryB = new KnnFloatVectorQuery("emb_b", queryB, 3);
        LogOddsFusionQuery multiVecQuery = new LogOddsFusionQuery(DummyArrays.AsList(vecQueryA, vecQueryB), 0.5F);
        ScoreDoc[] hits = testSearcher.Search(multiVecQuery, 3).scoreDocs;
        AssertEquals("all 3 docs should match", 3, hits.Length);
        AssertEquals("doc0 (close to both) should rank first", 0, hits[0].doc);
        testReader.Dispose();
        testDir.Dispose();
    }

    public virtual void TestBooleanMustWithHybrid()
    {
        BuildHybridIndex();
        try
        {
            Query textQuery = Bayesian(new TermQuery(new Term("body", "lucene")));
            Query vectorQuery = new KnnFloatVectorQuery("embedding", QUERY_A, 10);
            LogOddsFusionQuery hybridQuery = new LogOddsFusionQuery(DummyArrays.AsList(textQuery, vectorQuery), 0.5F);
            BooleanQuery filtered = new BooleanQuery.Builder().Add(new TermQuery(new Term("body", "lucene")), BooleanClause.Occur.FILTER).Add(hybridQuery, BooleanClause.Occur.MUST).Build();
            ScoreDoc[] hits = hybridSearcher.Search(filtered, 10).scoreDocs;
            foreach (ScoreDoc hit in hits)
            {
                AssertTrue("only docs 0 and 1 match text", hit.doc == 0 || hit.doc == 1);
            }

            AssertTrue("should have at least 1 hit", hits.Length >= 1);
        }
        finally
        {
            CloseHybridIndex();
        }
    }

    public virtual void TestBooleanMustNotWithHybrid()
    {
        BuildHybridIndex();
        try
        {
            Query textQuery = Bayesian(new TermQuery(new Term("body", "lucene")));
            Query vectorQuery = new KnnFloatVectorQuery("embedding", QUERY_A, 10);
            LogOddsFusionQuery hybridQuery = new LogOddsFusionQuery(DummyArrays.AsList(textQuery, vectorQuery), 0.5F);
            Query excludeFilter = new TermQuery(new Term("body", "cooking"));
            BooleanQuery excludeQuery = new BooleanQuery.Builder().Add(hybridQuery, BooleanClause.Occur.MUST).Add(excludeFilter, BooleanClause.Occur.MUST_NOT).Build();
            ScoreDoc[] hits = hybridSearcher.Search(excludeQuery, 10).scoreDocs;
            foreach (ScoreDoc hit in hits)
            {
                AssertNotEquals("doc2 (cooking) should be excluded", 2, hit.doc);
            }
        }
        finally
        {
            CloseHybridIndex();
        }
    }

    public virtual void TestBooleanShouldWithHybrid()
    {
        BuildHybridIndex();
        try
        {
            Query textLucene = Bayesian(new TermQuery(new Term("body", "lucene")));
            Query textCooking = Bayesian(new TermQuery(new Term("body", "cooking")));
            Query vecA = new KnnFloatVectorQuery("embedding", QUERY_A, 10);
            LogOddsFusionQuery hybrid1 = new LogOddsFusionQuery(DummyArrays.AsList(textLucene, vecA), 0.5F);
            LogOddsFusionQuery hybrid2 = new LogOddsFusionQuery(DummyArrays.AsList(textCooking, vecA), 0.5F);
            BooleanQuery orQuery = new BooleanQuery.Builder().Add(hybrid1, BooleanClause.Occur.SHOULD).Add(hybrid2, BooleanClause.Occur.SHOULD).Build();
            ScoreDoc[] hits = hybridSearcher.Search(orQuery, 20).scoreDocs;
            AssertTrue("should have hits", hits.Length > 0);
            bool foundDoc0 = false;
            bool foundDoc2 = false;
            foreach (ScoreDoc hit in hits)
            {
                if (hit.doc == 0)
                    foundDoc0 = true;
                if (hit.doc == 2)
                    foundDoc2 = true;
            }

            AssertTrue("doc0 (lucene + near vector) should appear", foundDoc0);
            AssertTrue("doc2 (cooking + near vector) should appear", foundDoc2);
        }
        finally
        {
            CloseHybridIndex();
        }
    }

    public virtual void TestVectorAndVector()
    {
        float[] queryX = Normalize(new float[] { 1.0F, 0.0F });
        float[] queryY = Normalize(new float[] { 0.0F, 1.0F });
        Lucene.Store.Directory testDir = NewDirectory();
        Lucene.Index.IndexWriterConfig config = new Lucene.Index.IndexWriterConfig();
        config.SetCodec(TestUtil.GetDefaultCodec());
        Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(testDir, config);
        Lucene.Document.Document doc0 = new Lucene.Document.Document();
        doc0.Add(new KnnFloatVectorField("emb", Normalize(new float[] { 0.7F, 0.7F }), VectorSimilarityFunction.COSINE));
        writer.AddDocument(doc0);
        Lucene.Document.Document doc1 = new Lucene.Document.Document();
        doc1.Add(new KnnFloatVectorField("emb", Normalize(new float[] { 0.95F, 0.05F }), VectorSimilarityFunction.COSINE));
        writer.AddDocument(doc1);
        Lucene.Document.Document doc2 = new Lucene.Document.Document();
        doc2.Add(new KnnFloatVectorField("emb", Normalize(new float[] { 0.05F, 0.95F }), VectorSimilarityFunction.COSINE));
        writer.AddDocument(doc2);
        writer.ForceMerge(1);
        writer.Dispose();
        IndexReader testReader = DirectoryReader.Open(testDir);
        IndexSearcher testSearcher = NewSearcher(testReader);
        Query vecX = new KnnFloatVectorQuery("emb", queryX, 3);
        Query vecY = new KnnFloatVectorQuery("emb", queryY, 3);
        BooleanQuery vecAnd = new BooleanQuery.Builder().Add(vecX, BooleanClause.Occur.MUST).Add(vecY, BooleanClause.Occur.MUST).Build();
        ScoreDoc[] hits = testSearcher.Search(vecAnd, 3).scoreDocs;
        AssertEquals("all 3 docs should match", 3, hits.Length);
        AssertEquals("doc0 (near both) should rank first", 0, hits[0].doc);
        testReader.Dispose();
        testDir.Dispose();
    }

    public virtual void TestVectorNot()
    {
        BuildHybridIndex();
        try
        {
            Query textQuery = new TermQuery(new Term("body", "lucene"));
            Query vecNear = new KnnFloatVectorQuery("embedding", QUERY_A, 10);
            BooleanQuery textNotVector = new BooleanQuery.Builder().Add(textQuery, BooleanClause.Occur.MUST).Add(vecNear, BooleanClause.Occur.MUST_NOT).Build();
            ScoreDoc[] hits = hybridSearcher.Search(textNotVector, 10).scoreDocs;
            foreach (ScoreDoc hit in hits)
            {
                AssertNotEquals("doc0 should be excluded (near QUERY_A)", 0, hit.doc);
            }
        }
        finally
        {
            CloseHybridIndex();
        }
    }

    public virtual void TestWeightedFusion()
    {
        Query q1 = Bayesian(new TermQuery(new Term("body", "alpha")));
        Query q2 = Bayesian(new TermQuery(new Term("body", "beta")));
        LogOddsFusionQuery loq = new LogOddsFusionQuery(DummyArrays.AsList(q1, q2), 0.5F, new float[] { 0.7F, 0.3F });
        QueryUtils.Check(Random(), loq, searcher);
        ScoreDoc[] hits = searcher.Search(loq, 10).scoreDocs;
        AssertTrue("should have at least 1 hit", hits.Length >= 1);
        foreach (ScoreDoc hit in hits)
        {
            AssertTrue("score should be > 0", hit.score > 0);
            AssertTrue("score should be < 1", hit.score < 1);
        }
    }

    public virtual void TestWeightedFusionAffectsRanking()
    {
        Query qAlpha = Bayesian(new TermQuery(new Term("body", "alpha")));
        Query qBeta = Bayesian(new TermQuery(new Term("body", "beta")));
        // doc0: alpha beta gamma -> matches both
        // doc1: alpha gamma delta -> matches alpha only
        // doc2: beta gamma delta -> matches beta only
        // Heavy weight on alpha: doc1 (alpha-only) should rank above doc2 (beta-only)
        LogOddsFusionQuery alphaHeavy = new LogOddsFusionQuery(DummyArrays.AsList(qAlpha, qBeta), 0.5F, new float[] { 0.9F, 0.1F });
        ScoreDoc[] hitsAlpha = searcher.Search(alphaHeavy, 10).scoreDocs;
        // Heavy weight on beta: doc2 (beta-only) should rank above doc1 (alpha-only)
        LogOddsFusionQuery betaHeavy = new LogOddsFusionQuery(DummyArrays.AsList(qAlpha, qBeta), 0.5F, new float[] { 0.1F, 0.9F });
        ScoreDoc[] hitsBeta = searcher.Search(betaHeavy, 10).scoreDocs;
        // Find scores of doc1 and doc2 in each case
        float doc1AlphaHeavy = 0, doc2AlphaHeavy = 0;
        float doc1BetaHeavy = 0, doc2BetaHeavy = 0;
        foreach (ScoreDoc hit in hitsAlpha)
        {
            if (hit.doc == 1)
                doc1AlphaHeavy = hit.score;
            if (hit.doc == 2)
                doc2AlphaHeavy = hit.score;
        }

        foreach (ScoreDoc hit in hitsBeta)
        {
            if (hit.doc == 1)
                doc1BetaHeavy = hit.score;
            if (hit.doc == 2)
                doc2BetaHeavy = hit.score;
        }

        AssertTrue("alpha-heavy: doc1 (alpha) > doc2 (beta)", doc1AlphaHeavy > doc2AlphaHeavy);
        AssertTrue("beta-heavy: doc2 (beta) > doc1 (alpha)", doc2BetaHeavy > doc1BetaHeavy);
    }

    public virtual void TestWeightedExplanation()
    {
        Query q1 = Bayesian(new TermQuery(new Term("body", "alpha")));
        Query q2 = Bayesian(new TermQuery(new Term("body", "beta")));
        LogOddsFusionQuery loq = new LogOddsFusionQuery(DummyArrays.AsList(q1, q2), 0.5F, new float[] { 0.6F, 0.4F });
        Weight w = searcher.CreateWeight(searcher.Rewrite(loq), ScoreMode.COMPLETE, 1);
        LeafReaderContext context = searcher.GetIndexReader().Leaves()[0];
        Explanation expl = w.Explain(context, 0);
        AssertTrue("doc0 should match", expl.IsMatch());
        AssertTrue("should mention weighted", expl.GetDescription().Contains("weighted"));
    }

    public virtual void TestWeightedEqualsAndHashCode()
    {
        Query q1 = Bayesian(new TermQuery(new Term("body", "alpha")));
        Query q2 = Bayesian(new TermQuery(new Term("body", "beta")));
        LogOddsFusionQuery a = new LogOddsFusionQuery(DummyArrays.AsList(q1, q2), 0.5F, new float[] { 0.7F, 0.3F });
        LogOddsFusionQuery b = new LogOddsFusionQuery(DummyArrays.AsList(q1, q2), 0.5F, new float[] { 0.7F, 0.3F });
        LogOddsFusionQuery c = new LogOddsFusionQuery(DummyArrays.AsList(q1, q2), 0.5F, new float[] { 0.3F, 0.7F });
        LogOddsFusionQuery d = new LogOddsFusionQuery(DummyArrays.AsList(q1, q2), 0.5F);
        AssertEquals(a, b);
        AssertEquals(a.GetHashCode(), b.GetHashCode());
        AssertNotEquals(a, c);
        AssertNotEquals(a, d);
    }

    public virtual void TestWeightedMaxScoreCorrectness()
    {
        Query q1 = Bayesian(new TermQuery(new Term("body", "alpha")));
        Query q2 = Bayesian(new TermQuery(new Term("body", "beta")));
        LogOddsFusionQuery loq = new LogOddsFusionQuery(DummyArrays.AsList(q1, q2), 0.5F, new float[] { 0.7F, 0.3F });
        CheckHits.CheckTopScores(Random(), loq, searcher);
    }

    public virtual void TestWeightedToString()
    {
        Query q1 = new TermQuery(new Term("body", "alpha"));
        Query q2 = new TermQuery(new Term("body", "beta"));
        LogOddsFusionQuery loq = new LogOddsFusionQuery(DummyArrays.AsList(q1, q2), 0.5F, new float[] { 0.7F, 0.3F });
        string str = loq.ToString("body");
        AssertTrue("should contain LogOdds", str.Contains("LogOdds"));
        AssertTrue("should contain w=", str.Contains("w="));
        AssertTrue("should contain 0.7", str.Contains("0.7"));
    }

    public virtual void TestWeightedRewrite()
    {
        Query sub1 = Bayesian(new TermQuery(new Term("body", "alpha")));
        Query sub2 = Bayesian(new TermQuery(new Term("body", "beta")));
        LogOddsFusionQuery loq = new LogOddsFusionQuery(DummyArrays.AsList(sub1, sub2), 0.5F, new float[] { 0.6F, 0.4F });
        Query rewritten = searcher.Rewrite(loq);
        AssertTrue("weighted rewrite should produce LogOddsFusionQuery", rewritten is LogOddsFusionQuery);
        LogOddsFusionQuery rewrittenLoq = (LogOddsFusionQuery)(rewritten);
        AssertNotNull("weights should be preserved", rewrittenLoq.GetWeights());
        AssertEquals(0.6F, rewrittenLoq.GetWeights()[0], 1E-6F);
        AssertEquals(0.4F, rewrittenLoq.GetWeights()[1], 1E-6F);
    }

    public virtual void TestIllegalWeights()
    {
        Query q1 = new TermQuery(new Term("body", "alpha"));
        Query q2 = new TermQuery(new Term("body", "beta"));
        IList<Query> clauses = DummyArrays.AsList(q1, q2);
        // Wrong length
        ExpectThrows(typeof(ArgumentException), (() => new LogOddsFusionQuery(clauses, 0.5F, new float[] { 1.0F })));
        // Negative weight
        ExpectThrows(typeof(ArgumentException), (() => new LogOddsFusionQuery(clauses, 0.5F, new float[] { -0.1F, 1.1F })));
        // NaN weight
        ExpectThrows(typeof(ArgumentException), (() => new LogOddsFusionQuery(clauses, 0.5F, new float[] { Float.NaN, 0.5F })));
        // Sum != 1.0
        ExpectThrows(typeof(ArgumentException), (() => new LogOddsFusionQuery(clauses, 0.5F, new float[] { 0.3F, 0.3F })));
    }

    public virtual void TestWeightedQueryUtils()
    {
        Query q1 = Bayesian(new TermQuery(new Term("body", "alpha")));
        Query q2 = Bayesian(new TermQuery(new Term("body", "beta")));
        LogOddsFusionQuery loq = new LogOddsFusionQuery(DummyArrays.AsList(q1, q2), 0.5F, new float[] { 0.7F, 0.3F });
        QueryUtils.Check(Random(), loq, searcher);
    }

    public virtual void TestWeightedThreeWayCombination()
    {
        Query q1 = Bayesian(new TermQuery(new Term("body", "alpha")));
        Query q2 = Bayesian(new TermQuery(new Term("body", "beta")));
        Query q3 = Bayesian(new TermQuery(new Term("body", "gamma")));
        LogOddsFusionQuery loq = new LogOddsFusionQuery(DummyArrays.AsList(q1, q2, q3), 0.5F, new float[] { 0.5F, 0.3F, 0.2F });
        QueryUtils.Check(Random(), loq, searcher);
        ScoreDoc[] hits = searcher.Search(loq, 10).scoreDocs;
        AssertTrue("should have hits", hits.Length > 0);
        foreach (ScoreDoc hit in hits)
        {
            AssertTrue("score in (0,1)", hit.score > 0 && hit.score < 1);
        }
    }

    public virtual void TestNormalizedFusionProducesValidScores()
    {
        Query q1 = Bayesian(new TermQuery(new Term("body", "alpha")));
        Query q2 = Bayesian(new TermQuery(new Term("body", "beta")));
        // logit bounds: signal 0 range [-3, 3], signal 1 range [-1, 1]
        LogOddsFusionQuery loq = new LogOddsFusionQuery(DummyArrays.AsList(q1, q2), 0.5F, new float[] { 0.6F, 0.4F }, new float[] { -3F, -1F }, new float[] { 3F, 1F });
        ScoreDoc[] hits = searcher.Search(loq, 10).scoreDocs;
        AssertTrue("should have hits", hits.Length > 0);
        foreach (ScoreDoc hit in hits)
        {
            AssertTrue("score in (0,1): " + hit.score, hit.score > 0 && hit.score < 1);
        }
    }

    public virtual void TestNormalizedMaxScoreCorrectness()
    {
        Query q1 = Bayesian(new TermQuery(new Term("body", "alpha")));
        Query q2 = Bayesian(new TermQuery(new Term("body", "beta")));
        LogOddsFusionQuery loq = new LogOddsFusionQuery(DummyArrays.AsList(q1, q2), 0.5F, new float[] { 0.7F, 0.3F }, new float[] { -3F, -1F }, new float[] { 3F, 1F });
        CheckHits.CheckTopScores(Random(), loq, searcher);
    }

    /// <summary>
    /// L2-normalize a float vector.
    /// </summary>
    private static float[] Normalize(float[] v)
    {
        double norm = 0;
        foreach (float x in v)
        {
            norm += x * x;
        }

        norm = Math.Sqrt(norm);
        float[] result = new float[v.Length];
        for (int i = 0; i < v.Length; i++)
        {
            result[i] = (float)((v[i] / norm));
        }

        return result;
    }
}