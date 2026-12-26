using Lucene.Index;
using Lucene.Search;
using Lucene.Search.Similarities;
using Lucene.Tests.Index;
using Lucene.Tests.Search;
using Lucene.Tests.Util;
using Lucene.Util;

using static Lucene.Support.MatcherAssert.Matchers;

namespace Lucene.Documents;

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
        Directory dir = NewDirectory();
        IndexWriterConfig iwc = NewIndexWriterConfig();
        iwc.MergePolicy = NewLogMergePolicy();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir, iwc);
        writer.w.Config.Codec.CompoundFormat.ShouldUseCompoundFile = Random().NextBoolean();
        Document doc = new Document();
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
        writer.AddDocument(new Document());
        pagerank.SetFeatureValue(1);
        urlLength.SetFeatureValue(1F / 100);
        writer.AddDocument(doc);
        pagerank.SetFeatureValue(42);
        urlLength.SetFeatureValue(1F / 23);
        writer.AddDocument(doc);
        writer.ForceMerge(1);
        DirectoryReader reader = writer.GetReader();
        writer.Dispose();
        IndexSearcher searcher = LuceneTestCase.NewSearcher(reader);
        LeafReaderContext context = searcher.IndexReader.Leaves[0];
        var fieldInfo = context.Reader.FieldInfos.GetFieldInfo("features");
        AssertFalse(fieldInfo.HasTermVectors);
        Query q = FeatureField.NewLogQuery("features", "pagerank", 3F, 4.5F);
        Weight w = q.CreateWeight(searcher, ScoreMode.TopScores, 2);
        Scorer s = w.GetScorer(context);
        AssertEquals(0, s.GetIterator().NextDoc());
        AssertEquals((float)(6.0 * Math.Log(4.5F + 10)), s.Score(), 0F);
        AssertEquals(1, s.GetIterator().NextDoc());
        AssertEquals((float)(6.0 * Math.Log(4.5F + 100)), s.Score(), 0F);
        AssertEquals(3, s.GetIterator().NextDoc());
        AssertEquals((float)(6.0 * Math.Log(4.5F + 1)), s.Score(), 0F);
        AssertEquals(4, s.GetIterator().NextDoc());
        AssertEquals((float)(6.0 * Math.Log(4.5F + 42)), s.Score(), 0F);
        AssertEquals(DocIdSetIterator.NoMoreDocs, s.GetIterator().NextDoc());
        q = FeatureField.NewLinearQuery("features", "pagerank", 3F);
        w = q.CreateWeight(searcher, ScoreMode.TopScores, 2);
        s = w.GetScorer(context);
        AssertEquals(0, s.GetIterator().NextDoc());
        AssertEquals((float)(6.0 * 10), s.Score(), 0F);
        AssertEquals(1, s.GetIterator().NextDoc());
        AssertEquals((float)(6.0 * 100), s.Score(), 0F);
        AssertEquals(3, s.GetIterator().NextDoc());
        AssertEquals((float)(6.0 * 1), s.Score(), 0F);
        AssertEquals(4, s.GetIterator().NextDoc());
        AssertEquals((float)(6.0 * 42), s.Score(), 0F);
        AssertEquals(DocIdSetIterator.NoMoreDocs, s.GetIterator().NextDoc());
        q = FeatureField.NewSaturationQuery("features", "pagerank", 3F, 4.5F);
        w = q.CreateWeight(searcher, ScoreMode.TopScores, 2);
        s = w.GetScorer(context);
        AssertEquals(0, s.GetIterator().NextDoc());
        AssertEquals(6F * (1 - 4.5F / (4.5F + 10)), s.Score(), 0F);
        AssertEquals(1, s.GetIterator().NextDoc());
        AssertEquals(6F * (1 - 4.5F / (4.5F + 100)), s.Score(), 0F);
        AssertEquals(3, s.GetIterator().NextDoc());
        AssertEquals(6F * (1 - 4.5F / (4.5F + 1)), s.Score(), 0F);
        AssertEquals(4, s.GetIterator().NextDoc());
        AssertEquals(6F * (1 - 4.5F / (4.5F + 42)), s.Score(), 0F);
        AssertEquals(DocIdSetIterator.NoMoreDocs, s.GetIterator().NextDoc());
        q = FeatureField.NewSigmoidQuery("features", "pagerank", 3F, 4.5F, 0.6F);
        w = q.CreateWeight(searcher, ScoreMode.TopScores, 2);
        s = w.GetScorer(context);
        double kPa = Math.Pow(4.5F, 0.6F);
        AssertEquals(0, s.GetIterator().NextDoc());
        AssertEquals((float)(6 * (1 - kPa / (kPa + Math.Pow(10, 0.6F)))), s.Score(), 0F);
        AssertEquals(1, s.GetIterator().NextDoc());
        AssertEquals((float)(6 * (1 - kPa / (kPa + Math.Pow(100, 0.6F)))), s.Score(), 0F);
        AssertEquals(3, s.GetIterator().NextDoc());
        AssertEquals((float)(6 * (1 - kPa / (kPa + Math.Pow(1, 0.6F)))), s.Score(), 0F);
        AssertEquals(4, s.GetIterator().NextDoc());
        AssertEquals((float)(6 * (1 - kPa / (kPa + Math.Pow(42, 0.6F)))), s.Score(), 0F);
        AssertEquals(DocIdSetIterator.NoMoreDocs, s.GetIterator().NextDoc());
        q = FeatureField.NewSaturationQuery("features", "urlLen", 3F, 1F / 24);
        w = q.CreateWeight(searcher, ScoreMode.TopScores, 2);
        s = w.GetScorer(context);
        AssertEquals(0, s.GetIterator().NextDoc());
        AssertEquals(6F * (1 - (1F / 24) / (1F / 24 + Round(1F / 24))), s.Score(), 0F);
        AssertEquals(1, s.GetIterator().NextDoc());
        AssertEquals(6F * (1 - 1F / 24 / (1F / 24 + Round(1F / 20))), s.Score(), 0F);
        AssertEquals(3, s.GetIterator().NextDoc());
        AssertEquals(6F * (1 - 1F / 24 / (1F / 24 + Round(1F / 100))), s.Score(), 0F);
        AssertEquals(4, s.GetIterator().NextDoc());
        AssertEquals(6F * (1 - 1F / 24 / (1F / 24 + Round(1F / 23))), s.Score(), 0F);
        AssertEquals(DocIdSetIterator.NoMoreDocs, s.GetIterator().NextDoc());
        IOUtils.Dispose(reader, dir);
    }

    public virtual void TestExplanations()
    {
        Directory dir = NewDirectory();
        IndexWriterConfig iwc = NewIndexWriterConfig();
        iwc.MergePolicy = NewLogMergePolicy();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir, iwc);
        writer.w.Config.Codec.CompoundFormat.ShouldUseCompoundFile = Random().NextBoolean();
        Document doc = new Document();
        FeatureField pagerank = new FeatureField("features", "pagerank", 1);
        doc.Add(pagerank);
        pagerank.SetFeatureValue(10);
        writer.AddDocument(doc);
        pagerank.SetFeatureValue(100);
        writer.AddDocument(doc);
        // gap
        writer.AddDocument(new Document());
        pagerank.SetFeatureValue(1);
        writer.AddDocument(doc);
        pagerank.SetFeatureValue(42);
        writer.AddDocument(doc);
        DirectoryReader reader = writer.GetReader();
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
        DoTestSimScorer(new FeatureField.LogFunction(4.5F).GetScorer(3F));
    }

    public virtual void TestLinearSimScorer()
    {
        DoTestSimScorer(new FeatureField.LinearFunction().GetScorer(1F));
    }

    public virtual void TestSatuSimScorer()
    {
        DoTestSimScorer(new FeatureField.SaturationFunction("foo", "bar", 20F).GetScorer(3F));
    }

    public virtual void TestSigmSimScorer()
    {
        DoTestSimScorer(new FeatureField.SigmoidFunction(20F, 0.6F).GetScorer(3F));
    }

    private void DoTestSimScorer(Similarity.SimScorer s)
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
        Directory dir = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir, NewIndexWriterConfig());
        // Make sure that we create a legal pivot on missing features
        DirectoryReader reader = writer.GetReader();
        IndexSearcher searcher = LuceneTestCase.NewSearcher(reader);
        float pivot = FeatureField.ComputePivotFeatureValue(searcher, "features", "pagerank");
        AssertTrue(float.IsFinite(pivot));
        AssertTrue(pivot > 0);
        reader.Dispose();
        Document doc = new Document();
        FeatureField pagerank = new FeatureField("features", "pagerank", 1);
        doc.Add(pagerank);
        pagerank.SetFeatureValue(10);
        writer.AddDocument(doc);
        pagerank.SetFeatureValue(100);
        writer.AddDocument(doc);
        // gap
        writer.AddDocument(new Document());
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
        Directory dir = NewDirectory();
        IndexWriterConfig iwc = NewIndexWriterConfig();
        iwc.MergePolicy = NewLogMergePolicy();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir, iwc);
        writer.w.Config.Codec.CompoundFormat.ShouldUseCompoundFile = Random().NextBoolean();
        Document doc = new Document();
        FeatureField pagerank = new FeatureField("features", "pagerank", 1);
        doc.Add(pagerank);
        TextField body = new TextField("body", "", Field.Store.No);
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
        DirectoryReader reader = writer.GetReader();
        writer.Dispose();
        IndexSearcher searcher = LuceneTestCase.NewSearcher(reader);
        searcher.Similarity = new BM25Similarity();
        Query query = new BooleanQuery.Builder().Add(new TermQuery(new Term("body", "apache")), Occur.Should).Add(new TermQuery(new Term("body", "lucene")), Occur.Should).Build();
        Query boost = FeatureField.NewSaturationQuery("features", "pagerank");
        Query boostedQuery = new BooleanQuery.Builder().Add(query, Occur.Must).Add(boost, Occur.Should).Build();
        TopDocs topDocs = searcher.Search(boostedQuery, 10);
        AssertEquals(4, topDocs.ScoreDocs.Length);
        AssertEquals(1, topDocs.ScoreDocs[0].Doc);
        AssertEquals(0, topDocs.ScoreDocs[1].Doc);
        AssertEquals(3, topDocs.ScoreDocs[2].Doc);
        AssertEquals(2, topDocs.ScoreDocs[3].Doc);
        IOUtils.Dispose(reader, dir);
    }

    public virtual void TestBasicsNonScoringCase()
    {
        using (Directory dir = NewDirectory())
        {
            DirectoryReader reader;
            IndexWriterConfig iwc = NewIndexWriterConfig();
            iwc.MergePolicy = NewLogMergePolicy();
            using (RandomIndexWriter writer = new RandomIndexWriter(Random(), dir, iwc))
            {
                writer.w.Config.Codec.CompoundFormat.ShouldUseCompoundFile = Random().NextBoolean();
                Document doc = new Document();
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
                writer.AddDocument(new Document());
                pagerank.SetFeatureValue(1);
                urlLength.SetFeatureValue(1F / 100);
                writer.AddDocument(doc);
                pagerank.SetFeatureValue(42);
                urlLength.SetFeatureValue(1F / 23);
                writer.AddDocument(doc);
                Document urlLenDoc = new Document();
                urlLenDoc.Add(urlLength);
                writer.AddDocument(urlLenDoc);
                Document pageRankDoc = new Document();
                pageRankDoc.Add(pagerank);
                writer.AddDocument(pageRankDoc);
                writer.ForceMerge(1);
                reader = writer.GetReader();
            }

            IndexSearcher searcher = LuceneTestCase.NewSearcher(reader);
            LeafReaderContext context = searcher.IndexReader.Leaves[0];
            foreach (Query q in ListUtils.Of(FeatureField.NewLogQuery("features", "pagerank", 3F, 4.5F), FeatureField.NewLinearQuery("features", "pagerank", 2F), FeatureField.NewSaturationQuery("features", "pagerank", 3F, 4.5F), FeatureField.NewSigmoidQuery("features", "pagerank", 3F, 4.5F, 0.6F)))
            {
                Weight w = q.CreateWeight(searcher, ScoreMode.CompleteNoScores, 1);
                Scorer s = w.GetScorer(context);
                AssertEquals(q.ToString(), 0, s.GetIterator().NextDoc());
                AssertEquals(q.ToString(), 1, s.GetIterator().NextDoc());
                AssertEquals(q.ToString(), 3, s.GetIterator().NextDoc());
                AssertEquals(q.ToString(), 4, s.GetIterator().NextDoc());
                AssertEquals(q.ToString(), 6, s.GetIterator().NextDoc());
                AssertEquals(q.ToString(), DocIdSetIterator.NoMoreDocs, s.GetIterator().NextDoc());
            }

            foreach (Query q in ListUtils.Of(FeatureField.NewLogQuery("features", "urlLen", 3F, 4.5F), FeatureField.NewLinearQuery("features", "urlLen", 2F), FeatureField.NewSaturationQuery("features", "urlLen", 3F, 4.5F), FeatureField.NewSigmoidQuery("features", "urlLen", 3F, 4.5F, 0.6F)))
            {
                Weight w = q.CreateWeight(searcher, ScoreMode.CompleteNoScores, 1);
                Scorer s = w.GetScorer(context);
                AssertEquals(q.ToString(), 0, s.GetIterator().NextDoc());
                AssertEquals(q.ToString(), 1, s.GetIterator().NextDoc());
                AssertEquals(q.ToString(), 3, s.GetIterator().NextDoc());
                AssertEquals(q.ToString(), 4, s.GetIterator().NextDoc());
                AssertEquals(q.ToString(), 5, s.GetIterator().NextDoc());
                AssertEquals(q.ToString(), DocIdSetIterator.NoMoreDocs, s.GetIterator().NextDoc());
            }

            reader.Dispose();
        }
    }

    public virtual void TestStoreTermVectors()
    {
        Directory dir = NewDirectory();
        IndexWriterConfig iwc = NewIndexWriterConfig();
        iwc.MergePolicy = NewLogMergePolicy();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir, iwc);
        writer.w.Config.Codec.CompoundFormat.ShouldUseCompoundFile = Random().NextBoolean();
        Document doc = new Document();
        FeatureField pagerank = new FeatureField("features", "pagerank", 1, true);
        FeatureField urlLength = new FeatureField("features", "urlLen", 1, true);
        doc.Add(pagerank);
        doc.Add(urlLength);
        pagerank.SetFeatureValue(10);
        urlLength.SetFeatureValue(0.5F);
        writer.AddDocument(doc);
        // gap
        writer.AddDocument(new Document());
        pagerank.SetFeatureValue(42);
        urlLength.SetFeatureValue(1.5F);
        writer.AddDocument(doc);
        doc.Clear();
        FeatureField invalid = new FeatureField("features", "pagerank", 1, false);
        doc.Add(invalid);
        var exc = ExpectThrows(typeof(Exception), () => writer.AddDocument(doc));
        AssertThat(exc.GetMessage(), AnyOf(ContainsString("store term vector"), ContainsString("storeTermVector")));
        writer.ForceMerge(1);
        DirectoryReader reader = writer.GetReader();
        writer.Dispose();
        IndexSearcher searcher = LuceneTestCase.NewSearcher(reader);
        LeafReaderContext context = searcher.IndexReader.Leaves[0];
        var fieldInfo = context.Reader.FieldInfos.GetFieldInfo("features");
        AssertTrue(fieldInfo.HasTermVectors);
        var terms = context.Reader.GetTermVectors().Get(0, "features");
        var termsEnum = terms.GetIterator();
        AssertThat(termsEnum.Next(), EqualTo(new BytesRef("pagerank")));
        var postings = termsEnum.GetPostings(null);
        AssertThat(postings.NextDoc(), EqualTo(0));
        AssertThat(FeatureField.DecodeFeatureValue(postings.Freq), EqualTo(10F));
        AssertThat(postings.NextDoc(), EqualTo(DocIdSetIterator.NoMoreDocs));
        AssertThat(termsEnum.Next(), EqualTo(new BytesRef("urlLen")));
        postings = termsEnum.GetPostings(postings);
        AssertThat(postings.NextDoc(), EqualTo(0));
        AssertThat(FeatureField.DecodeFeatureValue(postings.Freq), EqualTo(0.5F));
        AssertThat(postings.NextDoc(), EqualTo(DocIdSetIterator.NoMoreDocs));
        terms = context.Reader.GetTermVectors().Get(1, "features");
        AssertNull(terms);
        terms = context.Reader.GetTermVectors().Get(2, "features");
        termsEnum = terms.GetIterator();
        AssertThat(termsEnum.Next(), EqualTo(new BytesRef("pagerank")));
        postings = termsEnum.GetPostings(postings);
        AssertThat(postings.NextDoc(), EqualTo(0));
        AssertThat(FeatureField.DecodeFeatureValue(postings.Freq), EqualTo(42F));
        AssertThat(postings.NextDoc(), EqualTo(DocIdSetIterator.NoMoreDocs));
        AssertThat(termsEnum.Next(), EqualTo(new BytesRef("urlLen")));
        postings = termsEnum.GetPostings(null);
        AssertThat(postings.NextDoc(), EqualTo(0));
        AssertThat(FeatureField.DecodeFeatureValue(postings.Freq), EqualTo(1.5F));
        AssertThat(postings.NextDoc(), EqualTo(DocIdSetIterator.NoMoreDocs));
        IOUtils.Dispose(reader, dir);
    }

    public virtual void TestLinearBulkScorer()
    {
        FeatureField.LinearFunction func = new FeatureField.LinearFunction();
        // weight = 2
        Similarity.SimScorer scorer = func.GetScorer(2F);
        Similarity.IBulkSimScorer bulkScorer = scorer.AsBulkSimScorer();
        DoTestBulkScorer(scorer, bulkScorer);
    }

    public virtual void TestLogBulkScorer()
    {
        FeatureField.LogFunction func = new FeatureField.LogFunction(4.5F);
        // weight = 3
        Similarity.SimScorer scorer = func.GetScorer(3F);
        Similarity.IBulkSimScorer bulkScorer = scorer.AsBulkSimScorer();
        DoTestBulkScorer(scorer, bulkScorer);
    }

    public virtual void TestSaturationBulkScorer()
    {
        FeatureField.SaturationFunction func = new FeatureField.SaturationFunction("foo", "bar", 4.5F);
        Similarity.SimScorer scorer = func.GetScorer(3F);
        Similarity.IBulkSimScorer bulkScorer = scorer.AsBulkSimScorer();
        DoTestBulkScorer(scorer, bulkScorer);
    }

    public virtual void TestSigmoidBulkScorer()
    {
        FeatureField.SigmoidFunction func = new FeatureField.SigmoidFunction(4.5F, 0.6F);
        Similarity.SimScorer scorer = func.GetScorer(3F);
        Similarity.IBulkSimScorer bulkScorer = scorer.AsBulkSimScorer();
        DoTestBulkScorer(scorer, bulkScorer);
    }

    private void DoTestBulkScorer(Similarity.SimScorer scorer, Similarity.IBulkSimScorer bulkScorer)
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
