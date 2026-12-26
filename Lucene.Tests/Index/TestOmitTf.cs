using System.Text;
using Lucene.Analysis;
using Lucene.Documents;
using Lucene.Search;
using Lucene.Search.Similarities;
using Lucene.Tests.Analysis;
using Lucene.Tests.Index;
using Lucene.Tests.Util;
using Lucene.Util;

namespace Lucene.Index;

public class TestOmitTf : LuceneTestCase
{
    public class SimpleSimilarity : TFIDFSimilarity
    {
        public override float LengthNorm(int length)
        {
            return 1;
        }

        public override float Tf(float freq)
        {
            return freq;
        }

        public override float Idf(long docFreq, long docCount)
        {
            return 1.0F;
        }

        public override Explanation IdfExplain(FieldStats fieldStats, TermStats[] termStats)
        {
            return Explanation.Match(1.0F, "Inexplicable");
        }
    }

    private static readonly FieldType omitType = new FieldType(TextField.TypeNotStored);
    private static readonly FieldType normalType = new FieldType(TextField.TypeNotStored);
    static TestOmitTf()
    {
        omitType.IndexOptions = IndexOptions.Docs;
    }

    // Make sure first adding docs that do not omitTermFreqAndPositions for
    // field X, then adding docs that do omitTermFreqAndPositions for that same
    // field,
    public virtual void TestMixedRAM()
    {
        Directory ram = NewDirectory();
        Analyzer analyzer = new MockAnalyzer(Random());
        IndexWriterConfig iwc = NewIndexWriterConfig(analyzer);
        iwc.MaxBufferedDocs = 10;
        iwc.MergePolicy = NewLogMergePolicy(2);
        IndexWriter writer = new IndexWriter(ram, iwc);
        Document d = new Document();
        // this field will have Tf
        Field f1 = NewField("f1", "This field has term freqs", normalType);
        d.Add(f1);
        // this field will NOT have Tf
        Field f2 = NewField("f2", "This field has NO Tf in all docs", omitType);
        d.Add(f2);
        for (int i = 0; i < 5; i++)
            writer.AddDocument(d);
        for (int i = 0; i < 20; i++)
            writer.AddDocument(d);
        // force merge
        writer.ForceMerge(1);
        // flush
        writer.Dispose();
        LeafReader reader = GetOnlyLeafReader(DirectoryReader.Open(ram));
        FieldInfos fi = reader.FieldInfos;
        AssertEquals("OmitTermFreqAndPositions field bit should not be set.", IndexOptions.DocsAndFreqsAndPositions, fi.GetFieldInfo("f1").IndexOptions);
        AssertEquals("OmitTermFreqAndPositions field bit should be set.", IndexOptions.Docs, fi.GetFieldInfo("f2").IndexOptions);
        reader.Dispose();
        ram.Dispose();
    }

    private void AssertNoPrx(Directory dir)
    {
        string[] files = dir.ListAll();
        for (int i = 0; i < files.Length; i++)
        {
            AssertFalse(files[i].EndsWith(".prx"));
            AssertFalse(files[i].EndsWith(".pos"));
        }
    }

    // Verifies no *.prx exists when all fields omit term freq:
    public virtual void TestNoPrxFile()
    {
        Directory ram = NewDirectory();
        Analyzer analyzer = new MockAnalyzer(Random());
        IndexWriterConfig iwc = NewIndexWriterConfig(analyzer);
        iwc.MaxBufferedDocs = 3;
        iwc.MergePolicy = NewLogMergePolicy();
        IndexWriter writer = new IndexWriter(ram, iwc);
        LogMergePolicy lmp = (LogMergePolicy)writer.Config.MergePolicy;
        lmp.MergeFactor = 2;
        Document d = new Document();
        writer.Config.Codec.CompoundFormat.ShouldUseCompoundFile = false;
        Field f1 = NewField("f1", "This field has term freqs", omitType);
        d.Add(f1);
        for (int i = 0; i < 30; i++)
            writer.AddDocument(d);
        writer.Commit();
        AssertNoPrx(ram);
        writer.Dispose();
        ram.Dispose();
    }

    // Test scores with one field with Term Freqs and one without, otherwise with equal content
    public virtual void TestBasic()
    {
        Directory dir = NewDirectory();
        Analyzer analyzer = new MockAnalyzer(Random());
        IndexWriterConfig iwc = NewIndexWriterConfig(analyzer);
        iwc.MaxBufferedDocs = 2;
        iwc.Similarity = new SimpleSimilarity();
        iwc.MergePolicy = NewLogMergePolicy(2);
        IndexWriter writer = new IndexWriter(dir, iwc);
        StringBuilder sb = new StringBuilder(265);
        string term = "term";
        for (int i = 0; i < 30; i++)
        {
            Document subd = new Document();
            sb.Append(term).Append(" ");
            string content = sb.ToString();
            Field noTf = NewField("noTf", content + (i % 2 == 0 ? "" : " notf"), omitType);
            subd.Add(noTf);
            Field tf = NewField("tf", content + (i % 2 == 0 ? " tf" : ""), normalType);
            subd.Add(tf);
            writer.AddDocument(subd);
        }

        writer.ForceMerge(1);
        // flush
        writer.Dispose();
        /*
         * Verify the index
         */
        IndexReader reader = DirectoryReader.Open(dir);
        IndexSearcher searcher = NewSearcher(reader);
        searcher.Similarity = new SimpleSimilarity();
        Term a = new Term("noTf", term);
        Term b = new Term("tf", term);
        Term c = new Term("noTf", "notf");
        Term d = new Term("tf", "tf");
        TermQuery q1 = new TermQuery(a);
        TermQuery q2 = new TermQuery(b);
        TermQuery q3 = new TermQuery(c);
        TermQuery q4 = new TermQuery(d);
        PhraseQuery pq = new PhraseQuery(a.Field, a.Bytes, c.Bytes);
        Exception expected = ExpectThrows<Exception>(typeof(Exception), () =>
        {
            searcher.Search(pq, 10);
        });
        Exception cause = expected;
        // If the searcher uses an executor service, the IAE is wrapped into other exceptions
        while (cause.GetCause() != null)
        {
            cause = cause.GetCause();
        }

        AssertTrue("Expected an IAE, got " + cause, cause is InvalidOperationException);
        searcher.Search(q1, new AnonymousCollectorManager());
        searcher.Search(q2, new AnonymousCollectorManager1());
        searcher.Search(q3, new AnonymousCollectorManager2());
        searcher.Search(q4, new AnonymousCollectorManager3());
        BooleanQuery.Builder bq = new BooleanQuery.Builder();
        bq.Add(q1, Occur.Must);
        bq.Add(q4, Occur.Must);
        int count = searcher.Count(bq.Build());
        AssertEquals(15, count);
        reader.Dispose();
        dir.Dispose();
    }

    private sealed class AnonymousScoreAssertingCollector : ScoreAssertingCollector
    {
        public override void Collect(int doc)
        {
            // System.out.println("Q1: Doc=" + doc + " score=" + score);
            float score = scorer.Score();
            AssertTrue("got score=" + score, score == 1.0F);
        }
    }

    private sealed class AnonymousCollectorManager : ICollectorManager<SimpleCollector, JavaVoid>
    {
        public SimpleCollector NewCollector()
        {
            return new AnonymousScoreAssertingCollector();
        }

        public JavaVoid Reduce(ICollection<SimpleCollector> collectors)
        {
            return null;
        }
    }

    private sealed class AnonymousScoreAssertingCollector1 : ScoreAssertingCollector
    {
        public override void Collect(int doc)
        {
            // System.out.println("Q2: Doc=" + doc + " score=" + score);
            float score = scorer.Score();
            AssertEquals(1.0F + doc, score, 0.00001F);
        }
    }

    private sealed class AnonymousCollectorManager1 : ICollectorManager<SimpleCollector, JavaVoid>
    {
        public SimpleCollector NewCollector()
        {
            return new AnonymousScoreAssertingCollector1();
        }

        public JavaVoid Reduce(ICollection<SimpleCollector> collectors)
        {
            return null;
        }
    }

    private sealed class AnonymousScoreAssertingCollector2 : ScoreAssertingCollector
    {
        public override void Collect(int doc)
        {
            // System.out.println("Q1: Doc=" + doc + " score=" + score);
            float score = scorer.Score();
            AssertTrue(score == 1.0F);
            AssertFalse(doc % 2 == 0);
        }
    }

    private sealed class AnonymousCollectorManager2 : ICollectorManager<SimpleCollector, JavaVoid>
    {
        public SimpleCollector NewCollector()
        {
            return new AnonymousScoreAssertingCollector2();
        }

        public JavaVoid Reduce(ICollection<SimpleCollector> collectors)
        {
            return null;
        }
    }

    private sealed class AnonymousScoreAssertingCollector3 : ScoreAssertingCollector
    {
        public override void Collect(int doc)
        {
            float score = scorer.Score();
            // System.out.println("Q1: Doc=" + doc + " score=" + score);
            AssertTrue(score == 1.0F);
            AssertTrue(doc % 2 == 0);
        }
    }

    private sealed class AnonymousCollectorManager3 : ICollectorManager<SimpleCollector, JavaVoid>
    {
        public SimpleCollector NewCollector()
        {
            return new AnonymousScoreAssertingCollector3();
        }

        public JavaVoid Reduce(ICollection<SimpleCollector> collectors)
        {
            return null;
        }
    }

    /// <summary>
    /// test that when freqs are omitted, that totalTermFreq and sumTotalTermFreq are docFreq, and
    /// sumDocFreq
    /// </summary>
    public virtual void TestStats()
    {
        Directory dir = NewDirectory();
        RandomIndexWriter iw = new RandomIndexWriter(Random(), dir, NewIndexWriterConfig(new MockAnalyzer(Random())));
        Document doc = new Document();
        FieldType ft = new FieldType(TextField.TypeNotStored);
        ft.IndexOptions = IndexOptions.Docs;
        ft.Freeze();
        Field f = NewField("foo", "bar", ft);
        doc.Add(f);
        iw.AddDocument(doc);
        IndexReader ir = iw.GetReader();
        iw.Dispose();
        AssertEquals(ir.GetDocFreq(new Term("foo", new BytesRef("bar"))), ir.GetTotalTermFreq(new Term("foo", new BytesRef("bar"))));
        AssertEquals(ir.GetSumDocFreq("foo"), ir.GetSumTotalTermFreq("foo"));
        ir.Dispose();
        dir.Dispose();
    }

    private abstract class ScoreAssertingCollector : SimpleCollector
    {
        internal Scorable scorer;
        public override ScoreMode ScoreMode => Lucene.Search.ScoreMode.Complete;

        public override void SetScorer(Scorable scorer)
        {
            this.scorer = scorer;
        }
    }
}
