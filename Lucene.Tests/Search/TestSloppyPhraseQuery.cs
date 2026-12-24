using Lucene.Documents;
using Lucene.Index;
using Lucene.Store;
using Lucene.Tests.Analysis;
using Lucene.Tests.Index;
using Lucene.Tests.Search;
using Lucene.Tests.Store;
using Lucene.Tests.Util;

namespace Lucene.Search;

public class TestSloppyPhraseQuery : LuceneTestCase
{
    private static readonly string S_1 = "A A A";
    private static readonly string S_2 = "A 1 2 3 A 4 5 6 A";
    private static readonly Lucene.Documents.Document DOC_1 = MakeDocument("X " + S_1 + " Y");
    private static readonly Lucene.Documents.Document DOC_2 = MakeDocument("X " + S_2 + " Y");
    private static readonly Lucene.Documents.Document DOC_3 = MakeDocument("X " + S_1 + " A Y");
    private static readonly Lucene.Documents.Document DOC_1_B = MakeDocument("X " + S_1 + " Y N N N N " + S_1 + " Z");
    private static readonly Lucene.Documents.Document DOC_2_B = MakeDocument("X " + S_2 + " Y N N N N " + S_2 + " Z");
    private static readonly Lucene.Documents.Document DOC_3_B = MakeDocument("X " + S_1 + " A Y N N N N " + S_1 + " A Y");
    private static readonly Lucene.Documents.Document DOC_4 = MakeDocument("A A X A X B A X B B A A X B A A");
    private static readonly Lucene.Documents.Document DOC_5_3 = MakeDocument("H H H X X X H H H X X X H H H");
    private static readonly Lucene.Documents.Document DOC_5_4 = MakeDocument("H H H H");
    private static readonly PhraseQuery QUERY_1 = MakePhraseQuery(S_1);
    private static readonly PhraseQuery QUERY_2 = MakePhraseQuery(S_2);
    private static readonly PhraseQuery QUERY_4 = MakePhraseQuery("X A A");
    private static readonly PhraseQuery QUERY_5_4 = MakePhraseQuery("H H H H");
    /// <summary>
    /// Test DOC_4 and QUERY_4. QUERY_4 has a fuzzy (len=1) match to DOC_4, so all slop values &gt; 0
    /// should succeed. But only the 3rd sequence of A's in DOC_4 will do.
    /// </summary>
    public virtual void TestDoc4_Query4_All_Slops_Should_match()
    {
        for (int slop = 0; slop < 30; slop++)
        {
            int numResultsExpected = slop < 1 ? 0 : 1;
            CheckPhraseQuery(DOC_4, QUERY_4, slop, numResultsExpected);
        }
    }

    /// <summary>
    /// Test DOC_1 and QUERY_1. QUERY_1 has an exact match to DOC_1, so all slop values should succeed.
    /// Before LUCENE-1310, a slop value of 1 did not succeed.
    /// </summary>
    public virtual void TestDoc1_Query1_All_Slops_Should_match()
    {
        for (int slop = 0; slop < 30; slop++)
        {
            float freq1 = CheckPhraseQuery(DOC_1, QUERY_1, slop, 1);
            float freq2 = CheckPhraseQuery(DOC_1_B, QUERY_1, slop, 1);
            AssertTrue("slop=" + slop + " freq2=" + freq2 + " should be greater than score1 " + freq1, freq2 > freq1);
        }
    }

    /// <summary>
    /// Test DOC_2 and QUERY_1. 6 should be the minimum slop to make QUERY_1 match DOC_2. Before
    /// LUCENE-1310, 7 was the minimum.
    /// </summary>
    public virtual void TestDoc2_Query1_Slop_6_or_more_Should_match()
    {
        for (int slop = 0; slop < 30; slop++)
        {
            int numResultsExpected = slop < 6 ? 0 : 1;
            float freq1 = CheckPhraseQuery(DOC_2, QUERY_1, slop, numResultsExpected);
            if (numResultsExpected > 0)
            {
                float freq2 = CheckPhraseQuery(DOC_2_B, QUERY_1, slop, 1);
                AssertTrue("slop=" + slop + " freq2=" + freq2 + " should be greater than freq1 " + freq1, freq2 > freq1);
            }
        }
    }

    /// <summary>
    /// Test DOC_2 and QUERY_2. QUERY_2 has an exact match to DOC_2, so all slop values should succeed.
    /// Before LUCENE-1310, 0 succeeds, 1 through 7 fail, and 8 or greater succeeds.
    /// </summary>
    public virtual void TestDoc2_Query2_All_Slops_Should_match()
    {
        for (int slop = 0; slop < 30; slop++)
        {
            float freq1 = CheckPhraseQuery(DOC_2, QUERY_2, slop, 1);
            float freq2 = CheckPhraseQuery(DOC_2_B, QUERY_2, slop, 1);
            AssertTrue("slop=" + slop + " freq2=" + freq2 + " should be greater than freq1 " + freq1, freq2 > freq1);
        }
    }

    /// <summary>
    /// Test DOC_3 and QUERY_1. QUERY_1 has an exact match to DOC_3, so all slop values should succeed.
    /// </summary>
    public virtual void TestDoc3_Query1_All_Slops_Should_match()
    {
        for (int slop = 0; slop < 30; slop++)
        {
            float freq1 = CheckPhraseQuery(DOC_3, QUERY_1, slop, 1);
            float freq2 = CheckPhraseQuery(DOC_3_B, QUERY_1, slop, 1);
            AssertTrue("slop=" + slop + " freq2=" + freq2 + " should be greater than freq1 " + freq1, freq2 > freq1);
        }
    }

    /// <summary>
    /// LUCENE-3412
    /// </summary>
    public virtual void TestDoc5_Query5_Any_Slop_Should_be_consistent()
    {
        int nRepeats = 5;
        for (int slop = 0; slop < 3; slop++)
        {
            for (int trial = 0; trial < nRepeats; trial++)
            {
                // should steadily always find this one
                CheckPhraseQuery(DOC_5_4, QUERY_5_4, slop, 1);
            }

            for (int trial = 0; trial < nRepeats; trial++)
            {
                // should steadily never find this one
                CheckPhraseQuery(DOC_5_3, QUERY_5_4, slop, 0);
            }
        }
    }

    private float CheckPhraseQuery(Lucene.Documents.Document doc, PhraseQuery query, int slop, int expectedNumResults)
    {
        PhraseQuery.Builder builder = new PhraseQuery.Builder();
        Term[] terms = query.GetTerms();
        int[] positions = query.GetPositions();
        for (int i = 0; i < terms.Length; ++i)
        {
            builder.Add(terms[i], positions[i]);
        }

        builder.SetSlop(slop);
        query = builder.Build();
        MockDirectoryWrapper ramDir = new MockDirectoryWrapper(Random(), new ByteBuffersDirectory());
        RandomIndexWriter writer = new RandomIndexWriter(Random(), ramDir, new MockAnalyzer(Random(), MockTokenizer.WHITESPACE, false));
        writer.AddDocument(doc);
        IndexReader reader = writer.GetReader();
        // Disable assertions as the collector expects a PhraseScorer, not an asserting wrapper.
        IndexSearcher searcher = NewSearcher(reader, Random().NextBoolean(), false);
        Result result = searcher.Search(query, new MaxFreqCollectorManager());
        AssertEquals("slop: " + slop + "  query: " + query + "  doc: " + doc + "  Wrong number of hits", expectedNumResults, result.totalHits);
        // QueryUtils.check(query,searcher);
        writer.Dispose();
        reader.Dispose();
        ramDir.Dispose();
        // returns the max Scorer.freq() found, because even though norms are omitted, many index stats
        // are different
        // with these different tokens/distributions/lengths.. otherwise this test is very fragile.
        return result.max;
    }

    private static Lucene.Documents.Document MakeDocument(string docText)
    {
        Lucene.Documents.Document doc = new Lucene.Documents.Document();
        FieldType customType = new FieldType(TextField.TYPE_NOT_STORED);
        customType.SetOmitNorms(true);
        Lucene.Documents.Field f = new Lucene.Documents.Field("f", docText, customType);
        doc.Add(f);
        return doc;
    }

    private static PhraseQuery MakePhraseQuery(string terms)
    {
        string[] t = terms.SplitRegex(" +");
        return new PhraseQuery("f", t);
    }

    internal class Result
    {
        internal float max;
        internal int totalHits;
    }

    internal class MaxFreqCollectorManager : CollectorManager<MaxFreqCollector, Result>
    {
        public virtual MaxFreqCollector NewCollector()
        {
            return new MaxFreqCollector();
        }

        public virtual Result Reduce(ICollection<MaxFreqCollector> collectors)
        {
            Result result = new Result();
            foreach (MaxFreqCollector collector in collectors)
            {
                result.max = Math.Max(result.max, collector.max);
                result.totalHits += collector.totalHits;
            }

            return result;
        }
    }

    internal class MaxFreqCollector : SimpleCollector
    {
        internal float max;
        internal int totalHits;
        internal Scorer scorer;
        public override void SetScorer(Scorable scorer)
        {
            this.scorer = (Scorer)(scorer);
        }

        public override void Collect(int doc)
        {
            totalHits++;
            PhraseScorer ps = (PhraseScorer)(scorer);
            float freq = ps.matcher.SloppyWeight();
            while (ps.matcher.NextMatch())
            {
                freq += ps.matcher.SloppyWeight();
            }

            max = Math.Max(max, freq);
        }

        public override ScoreMode ScoreMode()
        {
            return Lucene.Search.ScoreMode.COMPLETE;
        }
    }

    /// <summary>
    /// checks that no scores are infinite
    /// </summary>
    private void AssertSaneScoring(PhraseQuery pq, IndexSearcher searcher)
    {
        searcher.Search(pq, new AnonymousCollectorManager());
        QueryUtils.Check(Random(), pq, searcher);
    }

    private sealed class AnonymousSimpleCollector : SimpleCollector
    {
        internal Scorer scorer;
        public override void SetScorer(Scorable scorer)
        {
            this.scorer = (Scorer)(scorer);
        }

        public override void Collect(int doc)
        {
            AssertFalse(float.IsInfinity(scorer.Score()));
        }

        public override ScoreMode ScoreMode()
        {
            return Lucene.Search.ScoreMode.COMPLETE;
        }
    }

    private sealed class AnonymousCollectorManager : CollectorManager<SimpleCollector, JavaVoid>
    {
        public SimpleCollector NewCollector()
        {
            return new AnonymousSimpleCollector();
        }

        public JavaVoid Reduce(ICollection<SimpleCollector> collectors)
        {
            return null;
        }
    }

    // LUCENE-3215
    public virtual void TestSlopWithHoles()
    {
        Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter iw = new RandomIndexWriter(Random(), dir);
        FieldType customType = new FieldType(TextField.TYPE_NOT_STORED);
        customType.SetOmitNorms(true);
        Lucene.Documents.Field f = new Lucene.Documents.Field("lyrics", "", customType);
        Lucene.Documents.Document doc = new Lucene.Documents.Document();
        doc.Add(f);
        f.SetStringValue("drug drug");
        iw.AddDocument(doc);
        f.SetStringValue("drug druggy drug");
        iw.AddDocument(doc);
        f.SetStringValue("drug druggy druggy drug");
        iw.AddDocument(doc);
        f.SetStringValue("drug druggy drug druggy drug");
        iw.AddDocument(doc);
        IndexReader ir = iw.GetReader();
        iw.Dispose();
        IndexSearcher @is = NewSearcher(ir);
        PhraseQuery.Builder builder = new PhraseQuery.Builder();
        builder.Add(new Term("lyrics", "drug"), 1);
        builder.Add(new Term("lyrics", "drug"), 4);
        PhraseQuery pq = builder.Build();
        // "drug the drug"~1
        AssertEquals(1, @is.Search(pq, 4).totalHits.value);
        builder.SetSlop(1);
        pq = builder.Build();
        AssertEquals(3, @is.Search(pq, 4).totalHits.value);
        builder.SetSlop(2);
        pq = builder.Build();
        AssertEquals(4, @is.Search(pq, 4).totalHits.value);
        ir.Dispose();
        dir.Dispose();
    }

    // LUCENE-3215
    public virtual void TestInfiniteFreq1()
    {
        string document = "drug druggy drug drug drug";
        Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter iw = new RandomIndexWriter(Random(), dir);
        Lucene.Documents.Document doc = new Lucene.Documents.Document();
        doc.Add(NewField("lyrics", document, new FieldType(TextField.TYPE_NOT_STORED)));
        iw.AddDocument(doc);
        IndexReader ir = iw.GetReader();
        iw.Dispose();
        // Disable assertions as the collector expects a PhraseScorer, not an asserting wrapper.
        IndexSearcher @is = NewSearcher(ir, Random().NextBoolean(), false);
        PhraseQuery.Builder builder = new PhraseQuery.Builder();
        builder.Add(new Term("lyrics", "drug"), 1);
        builder.Add(new Term("lyrics", "drug"), 3);
        builder.SetSlop(1);
        PhraseQuery pq = builder.Build();
        // "drug the drug"~1
        AssertSaneScoring(pq, @is);
        ir.Dispose();
        dir.Dispose();
    }

    // LUCENE-3215
    public virtual void TestInfiniteFreq2()
    {
        string document = "So much fun to be had in my head " + "No more sunshine " + "So much fun just lying in my bed " + "No more sunshine " + "I can't face the sunlight and the dirt outside " + "Wanna stay in 666 where this darkness don't lie " + "Drug drug druggy " + "Got a feeling sweet like honey " + "Drug drug druggy " + "Need sensation like my baby " + "Show me your scars you're so aware " + "I'm not barbaric I just care " + "Drug drug drug " + "I need a reflection to prove I exist " + "No more sunshine " + "I am a victim of designer blitz " + "No more sunshine " + "Dance like a robot when you're chained at the knee " + "The C.I.A say you're all they'll ever need " + "Drug drug druggy " + "Got a feeling sweet like honey " + "Drug drug druggy " + "Need sensation like my baby " + "Snort your lines you're so aware " + "I'm not barbaric I just care " + "Drug drug druggy " + "Got a feeling sweet like honey " + "Drug drug druggy " + "Need sensation like my baby";
        Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter iw = new RandomIndexWriter(Random(), dir);
        Lucene.Documents.Document doc = new Lucene.Documents.Document();
        doc.Add(NewField("lyrics", document, new FieldType(TextField.TYPE_NOT_STORED)));
        iw.AddDocument(doc);
        IndexReader ir = iw.GetReader();
        iw.Dispose();
        // Disable assertions as the collector expects a PhraseScorer, not an asserting wrapper.
        IndexSearcher @is = NewSearcher(ir, Random().NextBoolean(), false);
        PhraseQuery.Builder builder = new PhraseQuery.Builder();
        builder.Add(new Term("lyrics", "drug"), 1);
        builder.Add(new Term("lyrics", "drug"), 4);
        builder.SetSlop(5);
        PhraseQuery pq = builder.Build();
        // "drug the drug"~5
        AssertSaneScoring(pq, @is);
        ir.Dispose();
        dir.Dispose();
    }

    // Ahead of Java: #13520
    /// <summary>
    /// With several repeated terms, one match counted twice and another one not at all
    /// </summary>
    public virtual void TestSeveralRepeatedTerms()
    {
        PhraseQuery query = MakePhraseQuery("a b c a b c");
        // the match begins at the second a, and one word is one place off
        AssertEquals(1F / 2, CheckPhraseQuery(MakeDocument("c b a a x b c a b c b x"), query, 1, 1), 0F);
        // one match with either a at the beginning, both with two places off
        AssertEquals(2F / 3, CheckPhraseQuery(MakeDocument("c c b x c a a b c b a c a"), query, 2, 1), 1e-6F);
    }
}
