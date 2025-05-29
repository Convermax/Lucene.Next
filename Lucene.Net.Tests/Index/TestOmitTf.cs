using Org.Apache.Lucene.Analysis;
using Org.Apache.Lucene.Document;
using static Org.Apache.Lucene.Search.BooleanClause;
using Org.Apache.Lucene.Search;
using Org.Apache.Lucene.Search.Similarities;
using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Tests.Analysis;
using Org.Apache.Lucene.Tests.Index;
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

namespace Org.Apache.Lucene.Index;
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

        public override Explanation IdfExplain(CollectionStatistics collectionStats, TermStatistics[] termStats)
        {
            return Explanation.Match(1.0F, "Inexplicable");
        }
    }

    private static readonly FieldType omitType = new FieldType(TextField.TYPE_NOT_STORED);
    private static readonly FieldType normalType = new FieldType(TextField.TYPE_NOT_STORED);
    static TestOmitTf()
    {
        omitType.SetIndexOptions(IndexOptions.DOCS);
    }

    // Make sure first adding docs that do not omitTermFreqAndPositions for
    // field X, then adding docs that do omitTermFreqAndPositions for that same
    // field,
    public virtual void TestMixedRAM()
    {
        Org.Apache.Lucene.Store.Directory ram = NewDirectory();
        Analyzer analyzer = new MockAnalyzer(Random());
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(ram, NewIndexWriterConfig(analyzer).SetMaxBufferedDocs(10).SetMergePolicy(NewLogMergePolicy(2)));
        Org.Apache.Lucene.Document.Document d = new Org.Apache.Lucene.Document.Document();
        // this field will have Tf
        Org.Apache.Lucene.Document.Field f1 = NewField("f1", "This field has term freqs", normalType);
        d.Add(f1);
        // this field will NOT have Tf
        Org.Apache.Lucene.Document.Field f2 = NewField("f2", "This field has NO Tf in all docs", omitType);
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
        FieldInfos fi = reader.GetFieldInfos();
        AssertEquals("OmitTermFreqAndPositions field bit should not be set.", IndexOptions.DOCS_AND_FREQS_AND_POSITIONS, fi.FieldInfo("f1").GetIndexOptions());
        AssertEquals("OmitTermFreqAndPositions field bit should be set.", IndexOptions.DOCS, fi.FieldInfo("f2").GetIndexOptions());
        reader.Dispose();
        ram.Dispose();
    }

    private void AssertNoPrx(Org.Apache.Lucene.Store.Directory dir)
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
        Org.Apache.Lucene.Store.Directory ram = NewDirectory();
        Analyzer analyzer = new MockAnalyzer(Random());
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(ram, NewIndexWriterConfig(analyzer).SetMaxBufferedDocs(3).SetMergePolicy(NewLogMergePolicy()));
        LogMergePolicy lmp = (LogMergePolicy)(writer.GetConfig().GetMergePolicy());
        lmp.SetMergeFactor(2);
        lmp.SetNoCFSRatio(0.0);
        Org.Apache.Lucene.Document.Document d = new Org.Apache.Lucene.Document.Document();
        Org.Apache.Lucene.Document.Field f1 = NewField("f1", "This field has term freqs", omitType);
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
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Analyzer analyzer = new MockAnalyzer(Random());
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(analyzer).SetMaxBufferedDocs(2).SetSimilarity(new SimpleSimilarity()).SetMergePolicy(NewLogMergePolicy(2)));
        StringBuilder sb = new StringBuilder(265);
        string term = "term";
        for (int i = 0; i < 30; i++)
        {
            Org.Apache.Lucene.Document.Document d = new Org.Apache.Lucene.Document.Document();
            sb.Append(term).Append(" ");
            string content = sb.ToString();
            Org.Apache.Lucene.Document.Field noTf = NewField("noTf", content + (i % 2 == 0 ? "" : " notf"), omitType);
            d.Add(noTf);
            Org.Apache.Lucene.Document.Field tf = NewField("tf", content + (i % 2 == 0 ? " tf" : ""), normalType);
            d.Add(tf);
            writer.AddDocument(d); // System.out.println(d);
        }

        writer.ForceMerge(1);
        // flush
        writer.Dispose();
        /*
         * Verify the index
         */
        IndexReader reader = DirectoryReader.Open(dir);
        IndexSearcher searcher = NewSearcher(reader);
        searcher.SetSimilarity(new SimpleSimilarity());
        Term a = new Term("noTf", term);
        Term b = new Term("tf", term);
        Term c = new Term("noTf", "notf");
        Term d = new Term("tf", "tf");
        TermQuery q1 = new TermQuery(a);
        TermQuery q2 = new TermQuery(b);
        TermQuery q3 = new TermQuery(c);
        TermQuery q4 = new TermQuery(d);
        PhraseQuery pq = new PhraseQuery(a.Field(), a.Bytes(), c.Bytes());
        Exception expected = ExpectThrows(typeof(Exception), (() =>
        {
            searcher.Search(pq, 10);
        }));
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
        bq.Add(q1, Occur.MUST);
        bq.Add(q4, Occur.MUST);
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

    private sealed class AnonymousCollectorManager : CollectorManager<SimpleCollector, DummyVoid>
    {
        public SimpleCollector NewCollector()
        {
            return new AnonymousScoreAssertingCollector();
        }

        public DummyVoid Reduce(Collection<SimpleCollector> collectors)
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

    private sealed class AnonymousCollectorManager1 : CollectorManager<SimpleCollector, DummyVoid>
    {
        public SimpleCollector NewCollector()
        {
            return new AnonymousScoreAssertingCollector1();
        }

        public DummyVoid Reduce(Collection<SimpleCollector> collectors)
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

    private sealed class AnonymousCollectorManager2 : CollectorManager<SimpleCollector, DummyVoid>
    {
        public SimpleCollector NewCollector()
        {
            return new AnonymousScoreAssertingCollector2();
        }

        public DummyVoid Reduce(Collection<SimpleCollector> collectors)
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

    private sealed class AnonymousCollectorManager3 : CollectorManager<SimpleCollector, DummyVoid>
    {
        public SimpleCollector NewCollector()
        {
            return new AnonymousScoreAssertingCollector3();
        }

        public DummyVoid Reduce(Collection<SimpleCollector> collectors)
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
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter iw = new RandomIndexWriter(Random(), dir, NewIndexWriterConfig(new MockAnalyzer(Random())));
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        FieldType ft = new FieldType(TextField.TYPE_NOT_STORED);
        ft.SetIndexOptions(IndexOptions.DOCS);
        ft.Freeze();
        Org.Apache.Lucene.Document.Field f = NewField("foo", "bar", ft);
        doc.Add(f);
        iw.AddDocument(doc);
        IndexReader ir = iw.GetReader();
        iw.Dispose();
        AssertEquals(ir.DocFreq(new Term("foo", new BytesRef("bar"))), ir.TotalTermFreq(new Term("foo", new BytesRef("bar"))));
        AssertEquals(ir.GetSumDocFreq("foo"), ir.GetSumTotalTermFreq("foo"));
        ir.Dispose();
        dir.Dispose();
    }

    private abstract class ScoreAssertingCollector : SimpleCollector
    {
        internal Scorable scorer;
        public override ScoreMode ScoreMode()
        {
            return ScoreMode.COMPLETE;
        }

        public override void SetScorer(Scorable scorer)
        {
            this.scorer = scorer;
        }
    }
}