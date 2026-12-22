using static Lucene.Document.Field;
using Lucene.Index;
using static Lucene.Search.BooleanClause;
using Lucene.Search;
using Lucene.Search.Similarities;
using static Lucene.Search.Similarities.Similarity;
using Lucene.Store;
using Lucene.Tests.Index;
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

using static System.MatcherAssert.Matchers;
namespace Lucene.Document;
public class TestFeatureField : LuceneTestCase
{
    /// <summary>
    /// Round a float value the same way that {@link FeatureField} rounds feature values.
    /// </summary>
    private static float Round(float f)
    {
        int bits = FloatUtils.FloatToIntBits(f);
        // clear last 15 bits
        bits &= ~0 << 15;
        return FloatUtils.IntBitsToFloat(bits);
    }

    public virtual void TestBasics()
    {
        Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir, NewIndexWriterConfig().SetMergePolicy(NewLogMergePolicy()));
        writer.w.GetConfig().GetCodec().CompoundFormat().SetShouldUseCompoundFile(Random().NextBoolean());
        Lucene.Document.Document doc = new Lucene.Document.Document();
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
        writer.AddDocument(new Lucene.Document.Document());
        pagerank.SetFeatureValue(1);
        urlLength.SetFeatureValue(1F / 100);
        writer.AddDocument(doc);
        pagerank.SetFeatureValue(42);
        urlLength.SetFeatureValue(1F / 23);
        writer.AddDocument(doc);
        writer.ForceMerge(1);
        Lucene.Index.DirectoryReader reader = writer.GetReader();
        writer.Dispose();
        IndexSearcher searcher = LuceneTestCase.NewSearcher(reader);
        LeafReaderContext context = searcher.GetIndexReader().Leaves()[0];
        var fieldInfo = context.Reader().GetFieldInfos().FieldInfo("features");
        AssertFalse(fieldInfo.HasTermVectors());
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
        Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir, NewIndexWriterConfig().SetMergePolicy(NewLogMergePolicy()));
        writer.w.GetConfig().GetCodec().CompoundFormat().SetShouldUseCompoundFile(Random().NextBoolean());
        Lucene.Document.Document doc = new Lucene.Document.Document();
        FeatureField pagerank = new FeatureField("features", "pagerank", 1);
        doc.Add(pagerank);
        pagerank.SetFeatureValue(10);
        writer.AddDocument(doc);
        pagerank.SetFeatureValue(100);
        writer.AddDocument(doc);
        // gap
        writer.AddDocument(new Lucene.Document.Document());
        pagerank.SetFeatureValue(1);
        writer.AddDocument(doc);
        pagerank.SetFeatureValue(42);
        writer.AddDocument(doc);
        Lucene.Index.DirectoryReader reader = writer.GetReader();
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

    private void DoTestSimScorer(Lucene.Search.Similarities.Similarity.SimScorer s)
    {
        float maxScore = s.Score(float.MaxValue, 1);
        // used to compute max scores
        AssertTrue(float.IsFinite(maxScore));
        // Test that the score doesn't decrease with freq
        for (int freq = 2; freq < 65536; ++freq)
        {
            AssertTrue(s.Score(freq - 1, 1L) <= s.Score(freq, 1L));
        }

        AssertTrue(s.Score(65535, 1L) <= maxScore);
    }

    public virtual void TestComputePivotFeatureValue()
    {
        Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir, NewIndexWriterConfig());
        // Make sure that we create a legal pivot on missing features
        Lucene.Index.DirectoryReader reader = writer.GetReader();
        IndexSearcher searcher = LuceneTestCase.NewSearcher(reader);
        float pivot = FeatureField.ComputePivotFeatureValue(searcher, "features", "pagerank");
        AssertTrue(float.IsFinite(pivot));
        AssertTrue(pivot > 0);
        reader.Dispose();
        Lucene.Document.Document doc = new Lucene.Document.Document();
        FeatureField pagerank = new FeatureField("features", "pagerank", 1);
        doc.Add(pagerank);
        pagerank.SetFeatureValue(10);
        writer.AddDocument(doc);
        pagerank.SetFeatureValue(100);
        writer.AddDocument(doc);
        // gap
        writer.AddDocument(new Lucene.Document.Document());
        pagerank.SetFeatureValue(1);
        writer.AddDocument(doc);
        pagerank.SetFeatureValue(42);
        writer.AddDocument(doc);
        reader = writer.GetReader();
        writer.Dispose();
        searcher = LuceneTestCase.NewSearcher(reader);
        pivot = FeatureField.ComputePivotFeatureValue(searcher, "features", "pagerank");
        // geometric mean
        double expected = Math.Pow(10 * 100 * 1 * 42, 1D / 4.0);
        AssertEquals(expected, pivot, 0.1);
        IOUtils.Dispose(reader, dir);
    }

    public virtual void TestDemo()
    {
        Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir, NewIndexWriterConfig().SetMergePolicy(NewLogMergePolicy()));
        writer.w.GetConfig().GetCodec().CompoundFormat().SetShouldUseCompoundFile(Random().NextBoolean());
        Lucene.Document.Document doc = new Lucene.Document.Document();
        FeatureField pagerank = new FeatureField("features", "pagerank", 1);
        doc.Add(pagerank);
        TextField body = new TextField("body", "", Field.Store.NO);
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
        Lucene.Index.DirectoryReader reader = writer.GetReader();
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
        using (Lucene.Store.Directory dir = NewDirectory())
        {
            Lucene.Index.DirectoryReader reader;
            using (RandomIndexWriter writer = new RandomIndexWriter(Random(), dir, NewIndexWriterConfig().SetMergePolicy(NewLogMergePolicy())))
            {
                writer.w.GetConfig().GetCodec().CompoundFormat().SetShouldUseCompoundFile(Random().NextBoolean());
                Lucene.Document.Document doc = new Lucene.Document.Document();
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
                writer.AddDocument(new Lucene.Document.Document());
                pagerank.SetFeatureValue(1);
                urlLength.SetFeatureValue(1F / 100);
                writer.AddDocument(doc);
                pagerank.SetFeatureValue(42);
                urlLength.SetFeatureValue(1F / 23);
                writer.AddDocument(doc);
                Lucene.Document.Document urlLenDoc = new Lucene.Document.Document();
                urlLenDoc.Add(urlLength);
                writer.AddDocument(urlLenDoc);
                Lucene.Document.Document pageRankDoc = new Lucene.Document.Document();
                pageRankDoc.Add(pagerank);
                writer.AddDocument(pageRankDoc);
                writer.ForceMerge(1);
                reader = writer.GetReader();
            }

            IndexSearcher searcher = LuceneTestCase.NewSearcher(reader);
            LeafReaderContext context = searcher.GetIndexReader().Leaves()[0];
            foreach (Query q in ListUtils.Of(FeatureField.NewLogQuery("features", "pagerank", 3F, 4.5F), FeatureField.NewLinearQuery("features", "pagerank", 2F), FeatureField.NewSaturationQuery("features", "pagerank", 3F, 4.5F), FeatureField.NewSigmoidQuery("features", "pagerank", 3F, 4.5F, 0.6F)))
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

            foreach (Query q in ListUtils.Of(FeatureField.NewLogQuery("features", "urlLen", 3F, 4.5F), FeatureField.NewLinearQuery("features", "urlLen", 2F), FeatureField.NewSaturationQuery("features", "urlLen", 3F, 4.5F), FeatureField.NewSigmoidQuery("features", "urlLen", 3F, 4.5F, 0.6F)))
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

    public virtual void TestStoreTermVectors()
    {
        Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir, NewIndexWriterConfig().SetMergePolicy(NewLogMergePolicy()));
        writer.w.GetConfig().GetCodec().CompoundFormat().SetShouldUseCompoundFile(Random().NextBoolean());
        Lucene.Document.Document doc = new Lucene.Document.Document();
        FeatureField pagerank = new FeatureField("features", "pagerank", 1, true);
        FeatureField urlLength = new FeatureField("features", "urlLen", 1, true);
        doc.Add(pagerank);
        doc.Add(urlLength);
        pagerank.SetFeatureValue(10);
        urlLength.SetFeatureValue(0.5F);
        writer.AddDocument(doc);
        // gap
        writer.AddDocument(new Lucene.Document.Document());
        pagerank.SetFeatureValue(42);
        urlLength.SetFeatureValue(1.5F);
        writer.AddDocument(doc);
        doc.Clear();
        FeatureField invalid = new FeatureField("features", "pagerank", 1, false);
        doc.Add(invalid);
        var exc = ExpectThrows(typeof(Exception), (() => writer.AddDocument(doc)));
        AssertThat(exc.GetMessage(), AnyOf(ContainsString("store term vector"), ContainsString("storeTermVector")));
        writer.ForceMerge(1);
        Lucene.Index.DirectoryReader reader = writer.GetReader();
        writer.Dispose();
        IndexSearcher searcher = LuceneTestCase.NewSearcher(reader);
        LeafReaderContext context = searcher.GetIndexReader().Leaves()[0];
        var fieldInfo = context.Reader().GetFieldInfos().FieldInfo("features");
        AssertTrue(fieldInfo.HasTermVectors());
        var terms = context.Reader().TermVectors().Get(0, "features");
        var termsEnum = terms.GetEnumerator();
        AssertThat(termsEnum.Next(), EqualTo(new BytesRef("pagerank")));
        var postings = termsEnum.Postings(null);
        AssertThat(postings.NextDoc(), EqualTo(0));
        AssertThat(FeatureField.DecodeFeatureValue(postings.Freq()), EqualTo(10F));
        AssertThat(postings.NextDoc(), EqualTo(DocIdSetIterator.NO_MORE_DOCS));
        AssertThat(termsEnum.Next(), EqualTo(new BytesRef("urlLen")));
        postings = termsEnum.Postings(postings);
        AssertThat(postings.NextDoc(), EqualTo(0));
        AssertThat(FeatureField.DecodeFeatureValue(postings.Freq()), EqualTo(0.5F));
        AssertThat(postings.NextDoc(), EqualTo(DocIdSetIterator.NO_MORE_DOCS));
        terms = context.Reader().TermVectors().Get(1, "features");
        AssertNull(terms);
        terms = context.Reader().TermVectors().Get(2, "features");
        termsEnum = terms.GetEnumerator();
        AssertThat(termsEnum.Next(), EqualTo(new BytesRef("pagerank")));
        postings = termsEnum.Postings(postings);
        AssertThat(postings.NextDoc(), EqualTo(0));
        AssertThat(FeatureField.DecodeFeatureValue(postings.Freq()), EqualTo(42F));
        AssertThat(postings.NextDoc(), EqualTo(DocIdSetIterator.NO_MORE_DOCS));
        AssertThat(termsEnum.Next(), EqualTo(new BytesRef("urlLen")));
        postings = termsEnum.Postings(null);
        AssertThat(postings.NextDoc(), EqualTo(0));
        AssertThat(FeatureField.DecodeFeatureValue(postings.Freq()), EqualTo(1.5F));
        AssertThat(postings.NextDoc(), EqualTo(DocIdSetIterator.NO_MORE_DOCS));
        IOUtils.Dispose(reader, dir);
    }

    public virtual void TestLinearBulkScorer()
    {
        FeatureField.LinearFunction func = new FeatureField.LinearFunction();
        // weight = 2
        Lucene.Search.Similarities.Similarity.SimScorer scorer = func.Scorer(2F);
        Similarity.BulkSimScorer bulkScorer = scorer.AsBulkSimScorer();
        DoTestBulkScorer(scorer, bulkScorer);
    }

    public virtual void TestLogBulkScorer()
    {
        FeatureField.LogFunction func = new FeatureField.LogFunction(4.5F);
        // weight = 3
        Lucene.Search.Similarities.Similarity.SimScorer scorer = func.Scorer(3F);
        Similarity.BulkSimScorer bulkScorer = scorer.AsBulkSimScorer();
        DoTestBulkScorer(scorer, bulkScorer);
    }

    public virtual void TestSaturationBulkScorer()
    {
        FeatureField.SaturationFunction func = new FeatureField.SaturationFunction("foo", "bar", 4.5F);
        Lucene.Search.Similarities.Similarity.SimScorer scorer = func.Scorer(3F);
        Similarity.BulkSimScorer bulkScorer = scorer.AsBulkSimScorer();
        DoTestBulkScorer(scorer, bulkScorer);
    }

    public virtual void TestSigmoidBulkScorer()
    {
        FeatureField.SigmoidFunction func = new FeatureField.SigmoidFunction(4.5F, 0.6F);
        Lucene.Search.Similarities.Similarity.SimScorer scorer = func.Scorer(3F);
        Similarity.BulkSimScorer bulkScorer = scorer.AsBulkSimScorer();
        DoTestBulkScorer(scorer, bulkScorer);
    }

    private void DoTestBulkScorer(Lucene.Search.Similarities.Similarity.SimScorer scorer, Similarity.BulkSimScorer bulkScorer)
    {
        Random random = Random();
        int iters = AtLeast(3);
        float[] freqs = new float[0];
        long[] norms = new long[0];
        float[] scores = new float[0];
        for (int iter = 0; iter < iters; ++iter)
        {
            int size = TestUtil.NextInt(random, 0, 200);
            if (size > freqs.Length)
            {
                freqs = new float[ArrayUtil.Oversize(size, sizeof(float))];
                norms = new long[freqs.Length];
                scores = new float[freqs.Length];
            }

            for (int i = 0; i < size; ++i)
            {
                // freq values
                freqs[i] = TestUtil.NextInt(random, 1, 1000);
                // norms in byte range
                norms[i] = TestUtil.NextLong(random, 1, 255);
            }

            float[] expected = new float[size];
            for (int i = 0; i < size; ++i)
            {
                expected[i] = scorer.Score(freqs[i], norms[i]);
            }

            bulkScorer.Score(size, freqs, norms, scores);
            AssertArrayEquals(ArrayUtil.CopyOfSubArray(expected, 0, size), ArrayUtil.CopyOfSubArray(scores, 0, size), 0F);
        }
    }
}