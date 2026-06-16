using Lucene.Document;
using Lucene.Index;
using Lucene.Search.Similarities;
using Lucene.Store;
using Lucene.Tests.Search;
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
public class TestBayesianScoreQuery : LuceneTestCase
{
    private Lucene.Store.Directory dir;
    private IndexReader reader;
    private IndexSearcher searcher;
    public override void SetUp()
    {
        base.SetUp();
        dir = NewDirectory();
        Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(dir, new Lucene.Index.IndexWriterConfig());
        // doc0: high tf for "alpha"
        Lucene.Document.Document doc0 = new Lucene.Document.Document();
        doc0.Add(new TextField("body", "alpha alpha alpha alpha alpha beta", Field.Store.NO));
        writer.AddDocument(doc0);
        // doc1: low tf for "alpha"
        Lucene.Document.Document doc1 = new Lucene.Document.Document();
        doc1.Add(new TextField("body", "alpha gamma delta epsilon", Field.Store.NO));
        writer.AddDocument(doc1);
        // doc2: no "alpha"
        Lucene.Document.Document doc2 = new Lucene.Document.Document();
        doc2.Add(new TextField("body", "beta gamma delta epsilon zeta", Field.Store.NO));
        writer.AddDocument(doc2);
        // Filler docs for meaningful IDF
        for (int i = 0; i < 50; i++)
        {
            Lucene.Document.Document filler = new Lucene.Document.Document();
            filler.Add(new TextField("body", "filler content number " + i, Field.Store.NO));
            writer.AddDocument(filler);
        }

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

    public virtual void TestScoresInProbabilityRange()
    {
        Query inner = new TermQuery(new Term("body", "alpha"));
        BayesianScoreQuery bsq = new BayesianScoreQuery(inner, 0.5F, 5.0F);
        ScoreDoc[] hits = searcher.Search(bsq, 10).scoreDocs;
        AssertTrue("should have hits", hits.Length > 0);
        foreach (ScoreDoc hit in hits)
        {
            AssertTrue("score should be > 0, got " + hit.score, hit.score > 0F);
            AssertTrue("score should be < 1, got " + hit.score, hit.score < 1F);
        }
    }

    public virtual void TestRankingPreserved()
    {
        // BM25 ranking for "alpha": doc0 (high tf) > doc1 (low tf)
        Query bm25Query = new TermQuery(new Term("body", "alpha"));
        ScoreDoc[] bm25Hits = searcher.Search(bm25Query, 10).scoreDocs;
        AssertEquals("doc0 should rank first in BM25", 0, bm25Hits[0].doc);
        AssertEquals("doc1 should rank second in BM25", 1, bm25Hits[1].doc);
        // BayesianScoreQuery should preserve this ranking (sigmoid is monotone)
        BayesianScoreQuery bsq = new BayesianScoreQuery(bm25Query, 0.5F, 5.0F);
        ScoreDoc[] bsqHits = searcher.Search(bsq, 10).scoreDocs;
        AssertEquals("doc0 should still rank first", 0, bsqHits[0].doc);
        AssertEquals("doc1 should still rank second", 1, bsqHits[1].doc);
        AssertTrue("doc0 (" + bsqHits[0].score + ") > doc1 (" + bsqHits[1].score + ")", bsqHits[0].score > bsqHits[1].score);
    }

    public virtual void TestMultiTermQueryRankingPreserved()
    {
        // Multi-term BooleanQuery
        BooleanQuery bm25Query = new BooleanQuery.Builder().Add(new TermQuery(new Term("body", "alpha")), BooleanClause.Occur.SHOULD).Add(new TermQuery(new Term("body", "beta")), BooleanClause.Occur.SHOULD).Build();
        ScoreDoc[] bm25Hits = searcher.Search(bm25Query, 10).scoreDocs;
        // Wrap with BayesianScoreQuery
        BayesianScoreQuery bsq = new BayesianScoreQuery(bm25Query, 0.3F, 8.0F);
        ScoreDoc[] bsqHits = searcher.Search(bsq, 10).scoreDocs;
        // Same number of hits
        AssertEquals("same number of hits", bm25Hits.Length, bsqHits.Length);
        // Same document ordering (sigmoid preserves ranking)
        for (int i = 0; i < bm25Hits.Length; i++)
        {
            AssertEquals("ranking should be preserved at position " + i, bm25Hits[i].doc, bsqHits[i].doc);
        }

        // All BayesianScore outputs in (0, 1)
        foreach (ScoreDoc hit in bsqHits)
        {
            AssertTrue("score should be > 0", hit.score > 0F);
            AssertTrue("score should be < 1", hit.score < 1F);
        }
    }

    public virtual void TestSigmoidProperties()
    {
        // sigmoid(0) = 0.5
        AssertEquals(0.5F, BayesianScoreQuery.Sigmoid(0F), 1E-6F);
        // sigmoid is monotone
        float prev = BayesianScoreQuery.Sigmoid(-50F);
        for (float x = -49F; x <= 50F; x += 1F)
        {
            float curr = BayesianScoreQuery.Sigmoid(x);
            AssertTrue("sigmoid should be monotone", curr >= prev);
            prev = curr;
        }

        // sigmoid is numerically stable at extremes
        float large = BayesianScoreQuery.Sigmoid(100F);
        AssertTrue("sigmoid(100) near 1", large > 0.99F && large <= 1.0F);
        float small = BayesianScoreQuery.Sigmoid(-100F);
        AssertTrue("sigmoid(-100) near 0", small >= 0F && small < 0.01F);
    }

    public virtual void TestIllegalParameters()
    {
        Query q = new TermQuery(new Term("body", "alpha"));
        ExpectThrows(typeof(ArgumentException), (() => new BayesianScoreQuery(q, -1F, 5F)));
        ExpectThrows(typeof(ArgumentException), (() => new BayesianScoreQuery(q, 0F, 5F)));
        ExpectThrows(typeof(ArgumentException), (() => new BayesianScoreQuery(q, Float.POSITIVE_INFINITY, 5F)));
        ExpectThrows(typeof(ArgumentException), (() => new BayesianScoreQuery(q, 1F, Float.NaN)));
    }

    public virtual void TestRewrite()
    {
        Query inner = new TermQuery(new Term("body", "alpha"));
        BayesianScoreQuery bsq = new BayesianScoreQuery(inner, 0.5F, 5.0F);
        Query rewritten = searcher.Rewrite(bsq);
        // Should rewrite to a BayesianScoreQuery wrapping the rewritten inner query
        AssertTrue("should rewrite to BayesianScoreQuery, got " + rewritten.GetType().GetName(), rewritten is BayesianScoreQuery);
    }

    public virtual void TestEqualsAndHashCode()
    {
        Query q1 = new TermQuery(new Term("body", "alpha"));
        Query q2 = new TermQuery(new Term("body", "beta"));
        BayesianScoreQuery a = new BayesianScoreQuery(q1, 0.5F, 5.0F);
        BayesianScoreQuery b = new BayesianScoreQuery(q1, 0.5F, 5.0F);
        BayesianScoreQuery c = new BayesianScoreQuery(q1, 0.3F, 5.0F);
        BayesianScoreQuery d = new BayesianScoreQuery(q2, 0.5F, 5.0F);
        AssertEquals(a, b);
        AssertEquals(a.GetHashCode(), b.GetHashCode());
        AssertNotEquals(a, c);
        AssertNotEquals(a, d);
    }

    public virtual void TestExplanation()
    {
        Query inner = new TermQuery(new Term("body", "alpha"));
        BayesianScoreQuery bsq = new BayesianScoreQuery(inner, 0.5F, 5.0F);
        Weight w = searcher.CreateWeight(searcher.Rewrite(bsq), ScoreMode.COMPLETE, 1);
        LeafReaderContext context = searcher.GetIndexReader().Leaves()[0];
        // doc0 matches
        Explanation expl = w.Explain(context, 0);
        AssertTrue("should match", expl.IsMatch());
        AssertTrue("should mention sigmoid", expl.GetDescription().Contains("sigmoid"));
        float score = expl.GetValue().FloatValue();
        AssertTrue("score in (0,1)", score > 0F && score < 1F);
        // doc2 does not match "alpha"
        Explanation noMatch = w.Explain(context, 2);
        AssertFalse("should not match", noMatch.IsMatch());
    }

    public virtual void TestQueryUtils()
    {
        Query inner = new TermQuery(new Term("body", "alpha"));
        BayesianScoreQuery bsq = new BayesianScoreQuery(inner, 0.5F, 5.0F);
        QueryUtils.Check(Random(), bsq, searcher);
    }

    public virtual void TestMaxScoreCorrectness()
    {
        Query inner = new TermQuery(new Term("body", "alpha"));
        BayesianScoreQuery bsq = new BayesianScoreQuery(inner, 0.5F, 5.0F);
        CheckHits.CheckTopScores(Random(), bsq, searcher);
    }

    public virtual void TestToString()
    {
        Query inner = new TermQuery(new Term("body", "alpha"));
        BayesianScoreQuery bsq = new BayesianScoreQuery(inner, 0.5F, 5.0F);
        string s = bsq.ToString("body");
        AssertTrue("should contain BayesianScore", s.Contains("BayesianScore"));
        AssertTrue("should contain alpha", s.Contains("alpha"));
    }

    public virtual void TestCountDelegatesToInner()
    {
        Query inner = new TermQuery(new Term("body", "alpha"));
        BayesianScoreQuery bsq = new BayesianScoreQuery(inner, 0.5F, 5.0F);
        Weight w = searcher.CreateWeight(searcher.Rewrite(bsq), ScoreMode.COMPLETE, 1);
        LeafReaderContext context = searcher.GetIndexReader().Leaves()[0];
        // BayesianScoreQuery only transforms scores; matching docs are unchanged.
        // count() should delegate to the inner weight.
        int count = w.Count(context);
        AssertEquals(2, count);
        // Verify it matches the inner query's count
        Weight innerW = searcher.CreateWeight(inner, ScoreMode.COMPLETE, 1);
        AssertEquals(innerW.Count(context), count);
    }

    public virtual void TestCountWithNoScoring()
    {
        // When scoreMode.needsScores() == false, createWeight returns innerWeight directly
        Query inner = new TermQuery(new Term("body", "alpha"));
        BayesianScoreQuery bsq = new BayesianScoreQuery(inner, 0.5F, 5.0F);
        Weight w = searcher.CreateWeight(searcher.Rewrite(bsq), ScoreMode.COMPLETE_NO_SCORES, 1);
        LeafReaderContext context = searcher.GetIndexReader().Leaves()[0];
        // Should delegate to inner weight's count
        int count = w.Count(context);
        AssertEquals(2, count);
    }

    public virtual void TestDifferentAlphaBeta()
    {
        Query inner = new TermQuery(new Term("body", "alpha"));
        // Gentle calibration: scores close to 0.5
        BayesianScoreQuery gentle = new BayesianScoreQuery(inner, 0.1F, 5.0F);
        ScoreDoc[] gentleHits = searcher.Search(gentle, 10).scoreDocs;
        // Steep calibration: scores pushed toward 0 or 1
        BayesianScoreQuery steep = new BayesianScoreQuery(inner, 2.0F, 5.0F);
        ScoreDoc[] steepHits = searcher.Search(steep, 10).scoreDocs;
        // Both should produce valid probabilities
        foreach (ScoreDoc hit in gentleHits)
        {
            AssertTrue("gentle score in (0,1)", hit.score > 0F && hit.score < 1F);
        }

        foreach (ScoreDoc hit in steepHits)
        {
            AssertTrue("steep score in (0,1)", hit.score > 0F && hit.score < 1F);
        }

        // Same ranking order (sigmoid is monotone regardless of alpha/beta)
        AssertEquals("same top doc", gentleHits[0].doc, steepHits[0].doc);
    }

    public virtual void TestBaseRateLowersScores()
    {
        Query inner = new TermQuery(new Term("body", "alpha"));
        BayesianScoreQuery noBaseRate = new BayesianScoreQuery(inner, 0.5F, 3.0F);
        BayesianScoreQuery withBaseRate = new BayesianScoreQuery(inner, 0.5F, 3.0F, 0.01F);
        ScoreDoc[] hitsNo = searcher.Search(noBaseRate, 10).scoreDocs;
        ScoreDoc[] hitsBR = searcher.Search(withBaseRate, 10).scoreDocs;
        AssertTrue("both should have hits", hitsNo.Length > 0 && hitsBR.Length > 0);
        // Same ranking order (baseRate is a constant shift in log-odds, preserves monotonicity)
        AssertEquals("same top doc", hitsNo[0].doc, hitsBR[0].doc);
        // Base rate < 0.5 adds negative logit, so scores should be lower
        for (int i = 0; i < Math.Min(hitsNo.Length, hitsBR.Length); i++)
        {
            if (hitsNo[i].doc == hitsBR[i].doc)
            {
                AssertTrue("base rate 0.01 should lower score: " + hitsBR[i].score + " < " + hitsNo[i].score, hitsBR[i].score < hitsNo[i].score);
            }
        }
    }

    public virtual void TestBaseRateScoresInRange()
    {
        Query inner = new TermQuery(new Term("body", "alpha"));
        BayesianScoreQuery bsq = new BayesianScoreQuery(inner, 0.5F, 3.0F, 0.001F);
        ScoreDoc[] hits = searcher.Search(bsq, 10).scoreDocs;
        foreach (ScoreDoc hit in hits)
        {
            AssertTrue("score in (0,1): " + hit.score, hit.score > 0 && hit.score < 1);
        }
    }

    public virtual void TestBaseRateMaxScoreCorrectness()
    {
        Query inner = new TermQuery(new Term("body", "alpha"));
        BayesianScoreQuery bsq = new BayesianScoreQuery(inner, 0.5F, 3.0F, 0.01F);
        CheckHits.CheckTopScores(Random(), bsq, searcher);
    }

    public virtual void TestBaseRateExplanation()
    {
        Query inner = new TermQuery(new Term("body", "alpha"));
        BayesianScoreQuery bsq = new BayesianScoreQuery(inner, 0.5F, 3.0F, 0.05F);
        Weight w = searcher.CreateWeight(searcher.Rewrite(bsq), ScoreMode.COMPLETE, 1);
        LeafReaderContext ctx = searcher.GetIndexReader().Leaves()[0];
        Explanation expl = w.Explain(ctx, 0);
        AssertTrue("should match", expl.IsMatch());
        AssertTrue("should mention base rate", expl.GetDescription().Contains("base rate"));
    }

    public virtual void TestBaseRateQueryUtils()
    {
        Query inner = new TermQuery(new Term("body", "alpha"));
        BayesianScoreQuery bsq = new BayesianScoreQuery(inner, 0.5F, 3.0F, 0.01F);
        QueryUtils.Check(Random(), bsq, searcher);
    }

    public virtual void TestBaseRateEqualsAndHashCode()
    {
        Query inner = new TermQuery(new Term("body", "alpha"));
        BayesianScoreQuery a = new BayesianScoreQuery(inner, 0.5F, 3.0F, 0.01F);
        BayesianScoreQuery b = new BayesianScoreQuery(inner, 0.5F, 3.0F, 0.01F);
        BayesianScoreQuery c = new BayesianScoreQuery(inner, 0.5F, 3.0F, 0.05F);
        BayesianScoreQuery d = new BayesianScoreQuery(inner, 0.5F, 3.0F);
        AssertEquals(a, b);
        AssertEquals(a.GetHashCode(), b.GetHashCode());
        AssertNotEquals(a, c);
        AssertNotEquals(a, d);
    }

    public virtual void TestIllegalBaseRate()
    {
        Query inner = new TermQuery(new Term("body", "alpha"));
        ExpectThrows(typeof(ArgumentException), (() => new BayesianScoreQuery(inner, 0.5F, 3.0F, -0.1F)));
        ExpectThrows(typeof(ArgumentException), (() => new BayesianScoreQuery(inner, 0.5F, 3.0F, 1.0F)));
    }

    public virtual void TestEstimatorReturnsFiniteValues()
    {
        BayesianScoreEstimator.Parameters @params = BayesianScoreEstimator.Estimate(searcher, "body");
        AssertTrue("alpha should be positive and finite", @params.Alpha() > 0 && Float.IsFinite(@params.Alpha()));
        AssertTrue("beta should be finite", Float.IsFinite(@params.Beta()));
        AssertTrue("beta should reflect matching indexed terms", @params.Beta() > 0F);
        AssertTrue("baseRate in (0, 0.5]", @params.BaseRate() > 0 && @params.BaseRate() <= 0.5F);
    }

    public virtual void TestEstimatorSamplesIndexedVocabularyFromUnstoredField()
    {
        Lucene.Store.Directory prefixDir = NewDirectory();
        Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(prefixDir, new Lucene.Index.IndexWriterConfig());
        for (int i = 0; i < 20; i++)
        {
            Lucene.Document.Document doc = new Lucene.Document.Document();
            doc.Add(new TextField("body", "license header boilerplate sharedprefix topic" + i, Field.Store.NO));
            writer.AddDocument(doc);
        }

        writer.ForceMerge(1);
        IndexReader prefixReader = DirectoryReader.Open(writer);
        writer.Dispose();
        try
        {
            IList<BytesRef> sampledTerms = BayesianScoreEstimator.SampleVocabularyTerms(prefixReader, "body", 100, new Random(7));
            AssertTrue("sample should include indexed suffix term topic0", ContainsTerm(sampledTerms, "topic0"));
            AssertTrue("sample should include indexed suffix term topic19", ContainsTerm(sampledTerms, "topic19"));
            IndexSearcher prefixSearcher = new IndexSearcher(prefixReader);
            prefixSearcher.SetSimilarity(new BM25Similarity());
            BayesianScoreEstimator.Parameters @params = BayesianScoreEstimator.Estimate(prefixSearcher, "body", 4, 3, 7);
            AssertTrue("estimation should use indexed terms from non-stored fields", @params.Beta() > 0F);
        }
        finally
        {
            prefixReader.Dispose();
            prefixDir.Dispose();
        }
    }

    public virtual void TestEstimatedParametersProduceValidScores()
    {
        BayesianScoreEstimator.Parameters @params = BayesianScoreEstimator.Estimate(searcher, "body");
        Query inner = new TermQuery(new Term("body", "alpha"));
        BayesianScoreQuery bsq = new BayesianScoreQuery(inner, @params.Alpha(), @params.Beta(), @params.BaseRate());
        ScoreDoc[] hits = searcher.Search(bsq, 10).scoreDocs;
        AssertTrue("should have hits", hits.Length > 0);
        foreach (ScoreDoc hit in hits)
        {
            AssertTrue("score in (0,1): " + hit.score, hit.score > 0 && hit.score < 1);
        }
    }

    public virtual void TestEstimatedMaxScoreCorrectness()
    {
        BayesianScoreEstimator.Parameters @params = BayesianScoreEstimator.Estimate(searcher, "body");
        Query inner = new TermQuery(new Term("body", "alpha"));
        BayesianScoreQuery bsq = new BayesianScoreQuery(inner, @params.Alpha(), @params.Beta(), @params.BaseRate());
        CheckHits.CheckTopScores(Random(), bsq, searcher);
    }

    public virtual void TestEstimatorReproducibleWithSeed()
    {
        BayesianScoreEstimator.Parameters p1 = BayesianScoreEstimator.Estimate(searcher, "body", 20, 3, 123);
        BayesianScoreEstimator.Parameters p2 = BayesianScoreEstimator.Estimate(searcher, "body", 20, 3, 123);
        AssertEquals("same seed should produce same alpha", p1.Alpha(), p2.Alpha(), 0F);
        AssertEquals("same seed should produce same beta", p1.Beta(), p2.Beta(), 0F);
        AssertEquals("same seed should produce same baseRate", p1.BaseRate(), p2.BaseRate(), 0F);
    }

    private static bool ContainsTerm(IList<BytesRef> terms, string expected)
    {
        foreach (BytesRef term in terms)
        {
            if (expected.Equals(term.Utf8ToString()))
            {
                return true;
            }
        }

        return false;
    }
}