using static Org.Apache.Lucene.Document.Field;
using Org.Apache.Lucene.Index;
using static Org.Apache.Lucene.Search.BooleanClause;
using Org.Apache.Lucene.Search;
using Org.Apache.Lucene.Search.Similarities;
using static Org.Apache.Lucene.Search.Similarities.Similarity;
using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Tests.Index;
using Org.Apache.Lucene.Tests.Search;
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

namespace Org.Apache.Lucene.Document;
public class TestFeatureField : LuceneTestCase
{
    /// <summary>
    /// Round a float value the same way that {@link FeatureField} rounds feature values.
    /// </summary>
    private static float Round(float f)
    {
        int bits = Float.FloatToIntBits(f);
        // clear last 15 bits
        bits &= ~0 << 15;
        return Float.IntBitsToFloat(bits);
    }

    public virtual void TestBasics()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir, NewIndexWriterConfig().SetMergePolicy(NewLogMergePolicy(Random().NextBoolean())));
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        FeatureField pagerank = new FeatureField("features", "pagerank", 1);
        FeatureField urlLength = new FeatureField("features", "urlLen", 1);
        doc.Add(pagerank);
        doc.Add(urlLength);
        pagerank.SetFeatureValue(10);
        urlLength.SetFeatureValue(1F / 24);
        writer.AddDocument(doc);
        pagerank.SetFeatureValue(100);
        urlLength.SetFeatureValue(1F / 20);
        writer.AddDocument(doc);
        // gap
        writer.AddDocument(new Org.Apache.Lucene.Document.Document());
        pagerank.SetFeatureValue(1);
        urlLength.SetFeatureValue(1F / 100);
        writer.AddDocument(doc);
        pagerank.SetFeatureValue(42);
        urlLength.SetFeatureValue(1F / 23);
        writer.AddDocument(doc);
        writer.ForceMerge(1);
        Org.Apache.Lucene.Index.DirectoryReader reader = writer.GetReader();
        writer.Dispose();
        IndexSearcher searcher = LuceneTestCase.NewSearcher(reader);
        LeafReaderContext context = searcher.GetIndexReader().Leaves()[0];
        Query q = FeatureField.NewLogQuery("features", "pagerank", 3F, 4.5F);
        Weight w = q.CreateWeight(searcher, ScoreMode.TOP_SCORES, 2);
        Scorer s = w.Scorer(context);
        AssertEquals(0, s.GetEnumerator().NextDoc());
        AssertEquals((float)((6.0 * Math.Log(4.5F + 10))), s.Score(), 0F);
        AssertEquals(1, s.GetEnumerator().NextDoc());
        AssertEquals((float)((6.0 * Math.Log(4.5F + 100))), s.Score(), 0F);
        AssertEquals(3, s.GetEnumerator().NextDoc());
        AssertEquals((float)((6.0 * Math.Log(4.5F + 1))), s.Score(), 0F);
        AssertEquals(4, s.GetEnumerator().NextDoc());
        AssertEquals((float)((6.0 * Math.Log(4.5F + 42))), s.Score(), 0F);
        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, s.GetEnumerator().NextDoc());
        q = FeatureField.NewLinearQuery("features", "pagerank", 3F);
        w = q.CreateWeight(searcher, ScoreMode.TOP_SCORES, 2);
        s = w.Scorer(context);
        AssertEquals(0, s.GetEnumerator().NextDoc());
        AssertEquals((float)((6.0 * 10)), s.Score(), 0F);
        AssertEquals(1, s.GetEnumerator().NextDoc());
        AssertEquals((float)((6.0 * 100)), s.Score(), 0F);
        AssertEquals(3, s.GetEnumerator().NextDoc());
        AssertEquals((float)((6.0 * 1)), s.Score(), 0F);
        AssertEquals(4, s.GetEnumerator().NextDoc());
        AssertEquals((float)((6.0 * 42)), s.Score(), 0F);
        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, s.GetEnumerator().NextDoc());
        q = FeatureField.NewSaturationQuery("features", "pagerank", 3F, 4.5F);
        w = q.CreateWeight(searcher, ScoreMode.TOP_SCORES, 2);
        s = w.Scorer(context);
        AssertEquals(0, s.GetEnumerator().NextDoc());
        AssertEquals(6F * (1 - 4.5F / (4.5F + 10)), s.Score(), 0F);
        AssertEquals(1, s.GetEnumerator().NextDoc());
        AssertEquals(6F * (1 - 4.5F / (4.5F + 100)), s.Score(), 0F);
        AssertEquals(3, s.GetEnumerator().NextDoc());
        AssertEquals(6F * (1 - 4.5F / (4.5F + 1)), s.Score(), 0F);
        AssertEquals(4, s.GetEnumerator().NextDoc());
        AssertEquals(6F * (1 - 4.5F / (4.5F + 42)), s.Score(), 0F);
        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, s.GetEnumerator().NextDoc());
        q = FeatureField.NewSigmoidQuery("features", "pagerank", 3F, 4.5F, 0.6F);
        w = q.CreateWeight(searcher, ScoreMode.TOP_SCORES, 2);
        s = w.Scorer(context);
        double kPa = Math.Pow(4.5F, 0.6F);
        AssertEquals(0, s.GetEnumerator().NextDoc());
        AssertEquals((float)((6 * (1 - kPa / (kPa + Math.Pow(10, 0.6F))))), s.Score(), 0F);
        AssertEquals(1, s.GetEnumerator().NextDoc());
        AssertEquals((float)((6 * (1 - kPa / (kPa + Math.Pow(100, 0.6F))))), s.Score(), 0F);
        AssertEquals(3, s.GetEnumerator().NextDoc());
        AssertEquals((float)((6 * (1 - kPa / (kPa + Math.Pow(1, 0.6F))))), s.Score(), 0F);
        AssertEquals(4, s.GetEnumerator().NextDoc());
        AssertEquals((float)((6 * (1 - kPa / (kPa + Math.Pow(42, 0.6F))))), s.Score(), 0F);
        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, s.GetEnumerator().NextDoc());
        q = FeatureField.NewSaturationQuery("features", "urlLen", 3F, 1F / 24);
        w = q.CreateWeight(searcher, ScoreMode.TOP_SCORES, 2);
        s = w.Scorer(context);
        AssertEquals(0, s.GetEnumerator().NextDoc());
        AssertEquals(6F * (1 - (1F / 24) / (1F / 24 + Round(1F / 24))), s.Score(), 0F);
        AssertEquals(1, s.GetEnumerator().NextDoc());
        AssertEquals(6F * (1 - 1F / 24 / (1F / 24 + Round(1F / 20))), s.Score(), 0F);
        AssertEquals(3, s.GetEnumerator().NextDoc());
        AssertEquals(6F * (1 - 1F / 24 / (1F / 24 + Round(1F / 100))), s.Score(), 0F);
        AssertEquals(4, s.GetEnumerator().NextDoc());
        AssertEquals(6F * (1 - 1F / 24 / (1F / 24 + Round(1F / 23))), s.Score(), 0F);
        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, s.GetEnumerator().NextDoc());
        IOUtils.Dispose(reader, dir);
    }

    public virtual void TestExplanations()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir, NewIndexWriterConfig().SetMergePolicy(NewLogMergePolicy(Random().NextBoolean())));
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        FeatureField pagerank = new FeatureField("features", "pagerank", 1);
        doc.Add(pagerank);
        pagerank.SetFeatureValue(10);
        writer.AddDocument(doc);
        pagerank.SetFeatureValue(100);
        writer.AddDocument(doc);
        // gap
        writer.AddDocument(new Org.Apache.Lucene.Document.Document());
        pagerank.SetFeatureValue(1);
        writer.AddDocument(doc);
        pagerank.SetFeatureValue(42);
        writer.AddDocument(doc);
        Org.Apache.Lucene.Index.DirectoryReader reader = writer.GetReader();
        writer.Dispose();
        IndexSearcher searcher = LuceneTestCase.NewSearcher(reader);
        QueryUtils.Check(Random(), FeatureField.NewLogQuery("features", "pagerank", 1F, 4.5F), searcher);
        QueryUtils.Check(Random(), FeatureField.NewLinearQuery("features", "pagerank", 1F), searcher);
        QueryUtils.Check(Random(), FeatureField.NewSaturationQuery("features", "pagerank", 1F, 12F), searcher);
        QueryUtils.Check(Random(), FeatureField.NewSigmoidQuery("features", "pagerank", 1F, 12F, 0.6F), searcher);
        // Test boosts that are > 1
        QueryUtils.Check(Random(), FeatureField.NewLogQuery("features", "pagerank", 3F, 4.5F), searcher);
        QueryUtils.Check(Random(), FeatureField.NewLinearQuery("features", "pagerank", 3F), searcher);
        QueryUtils.Check(Random(), FeatureField.NewSaturationQuery("features", "pagerank", 3F, 12F), searcher);
        QueryUtils.Check(Random(), FeatureField.NewSigmoidQuery("features", "pagerank", 3F, 12F, 0.6F), searcher);
        // Test boosts that are < 1
        QueryUtils.Check(Random(), FeatureField.NewLogQuery("features", "pagerank", .2F, 4.5F), searcher);
        QueryUtils.Check(Random(), FeatureField.NewLinearQuery("features", "pagerank", .2F), searcher);
        QueryUtils.Check(Random(), FeatureField.NewSaturationQuery("features", "pagerank", .2F, 12F), searcher);
        QueryUtils.Check(Random(), FeatureField.NewSigmoidQuery("features", "pagerank", .2F, 12F, 0.6F), searcher);
        IOUtils.Dispose(reader, dir);
    }

    public virtual void TestLogSimScorer()
    {
        DoTestSimScorer(new FeatureField.LogFunction(4.5F).Scorer(3F));
    }

    public virtual void TestLinearSimScorer()
    {
        DoTestSimScorer(new FeatureField.LinearFunction().Scorer(1F));
    }

    public virtual void TestSatuSimScorer()
    {
        DoTestSimScorer(new FeatureField.SaturationFunction("foo", "bar", 20F).Scorer(3F));
    }

    public virtual void TestSigmSimScorer()
    {
        DoTestSimScorer(new FeatureField.SigmoidFunction(20F, 0.6F).Scorer(3F));
    }

    private void DoTestSimScorer(Org.Apache.Lucene.Search.Similarities.Similarity.SimScorer s)
    {
        float maxScore = s.Score(float.MaxValue, 1);
        // used to compute max scores
        AssertTrue(Float.IsFinite(maxScore));
        // Test that the score doesn't decrease with freq
        for (int freq = 2; freq < 65536; ++freq)
        {
            AssertTrue(s.Score(freq - 1, 1L) <= s.Score(freq, 1L));
        }

        AssertTrue(s.Score(65535, 1L) <= maxScore);
    }

    public virtual void TestComputePivotFeatureValue()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir, NewIndexWriterConfig());
        // Make sure that we create a legal pivot on missing features
        Org.Apache.Lucene.Index.DirectoryReader reader = writer.GetReader();
        IndexSearcher searcher = LuceneTestCase.NewSearcher(reader);
        float pivot = FeatureField.ComputePivotFeatureValue(searcher, "features", "pagerank");
        AssertTrue(Float.IsFinite(pivot));
        AssertTrue(pivot > 0);
        reader.Dispose();
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        FeatureField pagerank = new FeatureField("features", "pagerank", 1);
        doc.Add(pagerank);
        pagerank.SetFeatureValue(10);
        writer.AddDocument(doc);
        pagerank.SetFeatureValue(100);
        writer.AddDocument(doc);
        // gap
        writer.AddDocument(new Org.Apache.Lucene.Document.Document());
        pagerank.SetFeatureValue(1);
        writer.AddDocument(doc);
        pagerank.SetFeatureValue(42);
        writer.AddDocument(doc);
        reader = writer.GetReader();
        writer.Dispose();
        searcher = LuceneTestCase.NewSearcher(reader);
        pivot = FeatureField.ComputePivotFeatureValue(searcher, "features", "pagerank");
        // geometric mean
        double expected = Math.Pow(10 * 100 * 1 * 42, 1 / 4.);
        AssertEquals(expected, pivot, 0.1);
        IOUtils.Dispose(reader, dir);
    }

    public virtual void TestDemo()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir, NewIndexWriterConfig().SetMergePolicy(NewLogMergePolicy(Random().NextBoolean())));
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        FeatureField pagerank = new FeatureField("features", "pagerank", 1);
        doc.Add(pagerank);
        TextField body = new TextField("body", "", Store.NO);
        doc.Add(body);
        pagerank.SetFeatureValue(10);
        body.SetStringValue("Apache Lucene");
        writer.AddDocument(doc);
        pagerank.SetFeatureValue(1000);
        body.SetStringValue("Apache Web HTTP server");
        writer.AddDocument(doc);
        pagerank.SetFeatureValue(1);
        body.SetStringValue("Lucene is a search engine");
        writer.AddDocument(doc);
        pagerank.SetFeatureValue(42);
        body.SetStringValue("Lucene in the sky with diamonds");
        writer.AddDocument(doc);
        Org.Apache.Lucene.Index.DirectoryReader reader = writer.GetReader();
        writer.Dispose();
        IndexSearcher searcher = LuceneTestCase.NewSearcher(reader);
        searcher.SetSimilarity(new BM25Similarity());
        Query query = new BooleanQuery.Builder().Add(new TermQuery(new Term("body", "apache")), Occur.SHOULD).Add(new TermQuery(new Term("body", "lucene")), Occur.SHOULD).Build();
        Query boost = FeatureField.NewSaturationQuery("features", "pagerank");
        Query boostedQuery = new BooleanQuery.Builder().Add(query, Occur.MUST).Add(boost, Occur.SHOULD).Build();
        TopDocs topDocs = searcher.Search(boostedQuery, 10);
        AssertEquals(4, topDocs.scoreDocs.Length);
        AssertEquals(1, topDocs.scoreDocs[0].doc);
        AssertEquals(0, topDocs.scoreDocs[1].doc);
        AssertEquals(3, topDocs.scoreDocs[2].doc);
        AssertEquals(2, topDocs.scoreDocs[3].doc);
        IOUtils.Dispose(reader, dir);
    }

    public virtual void TestBasicsNonScoringCase()
    {
        using (Org.Apache.Lucene.Store.Directory dir = NewDirectory())
        {
            Org.Apache.Lucene.Index.DirectoryReader reader;
            using (RandomIndexWriter writer = new RandomIndexWriter(Random(), dir, NewIndexWriterConfig().SetMergePolicy(NewLogMergePolicy(Random().NextBoolean()))))
            {
                Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
                FeatureField pagerank = new FeatureField("features", "pagerank", 1);
                FeatureField urlLength = new FeatureField("features", "urlLen", 1);
                doc.Add(pagerank);
                doc.Add(urlLength);
                pagerank.SetFeatureValue(10);
                urlLength.SetFeatureValue(1F / 24);
                writer.AddDocument(doc);
                pagerank.SetFeatureValue(100);
                urlLength.SetFeatureValue(1F / 20);
                writer.AddDocument(doc);
                // gap
                writer.AddDocument(new Org.Apache.Lucene.Document.Document());
                pagerank.SetFeatureValue(1);
                urlLength.SetFeatureValue(1F / 100);
                writer.AddDocument(doc);
                pagerank.SetFeatureValue(42);
                urlLength.SetFeatureValue(1F / 23);
                writer.AddDocument(doc);
                Org.Apache.Lucene.Document.Document urlLenDoc = new Org.Apache.Lucene.Document.Document();
                urlLenDoc.Add(urlLength);
                writer.AddDocument(urlLenDoc);
                Org.Apache.Lucene.Document.Document pageRankDoc = new Org.Apache.Lucene.Document.Document();
                pageRankDoc.Add(pagerank);
                writer.AddDocument(pageRankDoc);
                writer.ForceMerge(1);
                reader = writer.GetReader();
            }

            IndexSearcher searcher = LuceneTestCase.NewSearcher(reader);
            LeafReaderContext context = searcher.GetIndexReader().Leaves()[0];
            foreach (Query q in List.Of(FeatureField.NewLogQuery("features", "pagerank", 3F, 4.5F), FeatureField.NewLinearQuery("features", "pagerank", 2F), FeatureField.NewSaturationQuery("features", "pagerank", 3F, 4.5F), FeatureField.NewSigmoidQuery("features", "pagerank", 3F, 4.5F, 0.6F)))
            {
                Weight w = q.CreateWeight(searcher, ScoreMode.COMPLETE_NO_SCORES, 1);
                Scorer s = w.Scorer(context);
                AssertEquals(q.ToString(), 0, s.GetEnumerator().NextDoc());
                AssertEquals(q.ToString(), 1, s.GetEnumerator().NextDoc());
                AssertEquals(q.ToString(), 3, s.GetEnumerator().NextDoc());
                AssertEquals(q.ToString(), 4, s.GetEnumerator().NextDoc());
                AssertEquals(q.ToString(), 6, s.GetEnumerator().NextDoc());
                AssertEquals(q.ToString(), DocIdSetIterator.NO_MORE_DOCS, s.GetEnumerator().NextDoc());
            }

            foreach (Query q in List.Of(FeatureField.NewLogQuery("features", "urlLen", 3F, 4.5F), FeatureField.NewLinearQuery("features", "urlLen", 2F), FeatureField.NewSaturationQuery("features", "urlLen", 3F, 4.5F), FeatureField.NewSigmoidQuery("features", "urlLen", 3F, 4.5F, 0.6F)))
            {
                Weight w = q.CreateWeight(searcher, ScoreMode.COMPLETE_NO_SCORES, 1);
                Scorer s = w.Scorer(context);
                AssertEquals(q.ToString(), 0, s.GetEnumerator().NextDoc());
                AssertEquals(q.ToString(), 1, s.GetEnumerator().NextDoc());
                AssertEquals(q.ToString(), 3, s.GetEnumerator().NextDoc());
                AssertEquals(q.ToString(), 4, s.GetEnumerator().NextDoc());
                AssertEquals(q.ToString(), 5, s.GetEnumerator().NextDoc());
                AssertEquals(q.ToString(), DocIdSetIterator.NO_MORE_DOCS, s.GetEnumerator().NextDoc());
            }

            reader.Dispose();
        }
    }
}