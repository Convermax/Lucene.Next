using Lucene.Analysis;
using Lucene.Analysis.TokenAttributes;
using Lucene.Documents;
using Lucene.Index;
using Lucene.Tests.Index;
using Lucene.Tests.Search;
using Lucene.Tests.Util;

namespace Lucene.Search;

public class TestReqOptSumScorer : LuceneTestCase
{
    public virtual void TestBasicsMust()
    {
        DoTestBasics(Occur.Must);
    }

    public virtual void TestBasicsFilter()
    {
        DoTestBasics(Occur.Filter);
    }

    private void DoTestBasics(Occur reqOccur)
    {
        Directory dir = NewDirectory();
        IndexWriterConfig iwc = NewIndexWriterConfig();
        iwc.MergePolicy = NewLogMergePolicy();
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir, iwc);
        w.w.Config.Codec.CompoundFormat.ShouldUseCompoundFile = Random().NextBoolean();
        Document doc = new Document();
        doc.Add(new StringField("f", "foo", Field.Store.No));
        w.AddDocument(doc);
        doc = new Document();
        doc.Add(new StringField("f", "foo", Field.Store.No));
        doc.Add(new StringField("f", "bar", Field.Store.No));
        w.AddDocument(doc);
        doc = new Document();
        doc.Add(new StringField("f", "foo", Field.Store.No));
        w.AddDocument(doc);
        doc = new Document();
        doc.Add(new StringField("f", "bar", Field.Store.No));
        w.AddDocument(doc);
        doc = new Document();
        doc.Add(new StringField("f", "foo", Field.Store.No));
        doc.Add(new StringField("f", "bar", Field.Store.No));
        w.AddDocument(doc);
        w.ForceMerge(1);
        IndexReader reader = w.GetReader();
        w.Dispose();
        IndexSearcher searcher = NewSearcher(reader);
        Query query = new BooleanQuery.Builder().Add(new ConstantScoreQuery(new TermQuery(new Term("f", "foo"))), reqOccur).Add(new ConstantScoreQuery(new TermQuery(new Term("f", "bar"))), Occur.Should).Build();
        Weight weight = searcher.CreateWeight(searcher.Rewrite(query), ScoreMode.TopScores, 1);
        LeafReaderContext context = searcher.IndexReader.Leaves[0];
        Scorer scorer = weight.GetScorer(context);
        AssertEquals(0, scorer.GetIterator().NextDoc());
        AssertEquals(1, scorer.GetIterator().NextDoc());
        AssertEquals(2, scorer.GetIterator().NextDoc());
        AssertEquals(4, scorer.GetIterator().NextDoc());
        AssertEquals(DocIdSetIterator.NoMoreDocs, scorer.GetIterator().NextDoc());
        ScorerSupplier ss = weight.GetScorerSupplier(context);
        ss.SetTopLevelScoringClause();
        scorer = ss[long.MaxValue];
        scorer.SetMinCompetitiveScore(MathUtils.NextDown(1F));
        if (reqOccur == Occur.Must)
        {
            AssertEquals(0, scorer.GetIterator().NextDoc());
        }

        AssertEquals(1, scorer.GetIterator().NextDoc());
        if (reqOccur == Occur.Must)
        {
            AssertEquals(2, scorer.GetIterator().NextDoc());
        }

        AssertEquals(4, scorer.GetIterator().NextDoc());
        AssertEquals(DocIdSetIterator.NoMoreDocs, scorer.GetIterator().NextDoc());
        ss = weight.GetScorerSupplier(context);
        ss.SetTopLevelScoringClause();
        scorer = ss[long.MaxValue];
        scorer.SetMinCompetitiveScore(MathUtils.NextUp(1F));
        if (reqOccur == Occur.Must)
        {
            AssertEquals(1, scorer.GetIterator().NextDoc());
            AssertEquals(4, scorer.GetIterator().NextDoc());
        }

        AssertEquals(DocIdSetIterator.NoMoreDocs, scorer.GetIterator().NextDoc());
        ss = weight.GetScorerSupplier(context);
        ss.SetTopLevelScoringClause();
        scorer = ss[long.MaxValue];
        AssertEquals(0, scorer.GetIterator().NextDoc());
        scorer.SetMinCompetitiveScore(MathUtils.NextUp(1F));
        if (reqOccur == Occur.Must)
        {
            AssertEquals(1, scorer.GetIterator().NextDoc());
            AssertEquals(4, scorer.GetIterator().NextDoc());
        }

        AssertEquals(DocIdSetIterator.NoMoreDocs, scorer.GetIterator().NextDoc());
        reader.Dispose();
        dir.Dispose();
    }

    public virtual void TestMaxBlock()
    {
        Directory dir = NewDirectory();
        IndexWriterConfig iwc = NewIndexWriterConfig();
        iwc.MergePolicy = NewLogMergePolicy();
        IndexWriter w = new IndexWriter(dir, iwc);
        FieldType ft = new FieldType();
        ft.IndexOptions = IndexOptions.DocsAndFreqs;
        ft.IsTokenized = true;
        ft.Freeze();
        for (int i = 0; i < 1024; i++)
        {
            // create documents with an increasing number of As and one B
            Document doc = new Document();
            doc.Add(new Field("foo", new TermFreqTokenStream("a", i + 1), ft));
            if (Random().NextFloat() < 0.5F)
            {
                doc.Add(new Field("foo", new TermFreqTokenStream("b", 1), ft));
            }

            w.AddDocument(doc);
        }

        w.ForceMerge(1);
        w.Dispose();
        IndexReader reader = DirectoryReader.Open(dir);
        IndexSearcher searcher = NewSearcher(reader);
        searcher.Similarity = new TestSimilarity.SimpleSimilarity();
        // freq == score
        // searcher.setSimilarity(new TestSimilarity.SimpleSimilarity());
        Query reqQ = new TermQuery(new Term("foo", "a"));
        Query optQ = new TermQuery(new Term("foo", "b"));
        Query boolQ = new BooleanQuery.Builder().Add(reqQ, Occur.Must).Add(optQ, Occur.Should).Build();
        Scorer actual = ReqOptScorer(searcher, reqQ, optQ, true);
        Scorer expected = searcher.CreateWeight(boolQ, ScoreMode.Complete, 1).GetScorer(searcher.IndexReader.Leaves[0]);
        actual.SetMinCompetitiveScore(MathUtils.NextUp(1));
        // Checks that all blocks are fully visited
        for (int i = 0; i < 1024; i++)
        {
            AssertEquals(i, actual.GetIterator().NextDoc());
            AssertEquals(i, expected.GetIterator().NextDoc());
            AssertEquals(actual.Score(), expected.Score(), 0);
        }

        reader.Dispose();
        dir.Dispose();
    }

    public virtual void TestMaxScoreSegment()
    {
        Directory dir = NewDirectory();
        IndexWriterConfig iwc = NewIndexWriterConfig();
        iwc.MergePolicy = NewLogMergePolicy();
        IndexWriter w = new IndexWriter(dir, iwc);
        foreach (string[] values in Arrays.AsList(new string[] { "A" }, new string[] { "A" }, new string[] { }, new string[] { "A", "B" }, new string[] { "A" }, new string[] { "B" }, new string[] { "A", "B" }, new string[] { "B" }))
        {
            Document doc = new Document();
            foreach (string value in values)
            {
                doc.Add(new StringField("foo", value, Field.Store.No));
            }

            w.AddDocument(doc);
        }

        w.ForceMerge(1);
        w.Dispose();
        IndexReader reader = DirectoryReader.Open(dir);
        IndexSearcher searcher = NewSearcher(reader);
        Query reqQ = new ConstantScoreQuery(new TermQuery(new Term("foo", "A")));
        Query optQ = new ConstantScoreQuery(new TermQuery(new Term("foo", "B")));
        Scorer scorer = ReqOptScorer(searcher, reqQ, optQ, false);
        AssertEquals(0, scorer.GetIterator().NextDoc());
        AssertEquals(1, scorer.Score(), 0);
        AssertEquals(1, scorer.GetIterator().NextDoc());
        AssertEquals(1, scorer.Score(), 0);
        AssertEquals(3, scorer.GetIterator().NextDoc());
        AssertEquals(2, scorer.Score(), 0);
        AssertEquals(4, scorer.GetIterator().NextDoc());
        AssertEquals(1, scorer.Score(), 0);
        AssertEquals(6, scorer.GetIterator().NextDoc());
        AssertEquals(2, scorer.Score(), 0);
        AssertEquals(DocIdSetIterator.NoMoreDocs, scorer.GetIterator().NextDoc());
        scorer = ReqOptScorer(searcher, reqQ, optQ, false);
        scorer.SetMinCompetitiveScore(MathUtils.NextDown(1F));
        AssertEquals(0, scorer.GetIterator().NextDoc());
        AssertEquals(1, scorer.Score(), 0);
        AssertEquals(1, scorer.GetIterator().NextDoc());
        AssertEquals(1, scorer.Score(), 0);
        AssertEquals(3, scorer.GetIterator().NextDoc());
        AssertEquals(2, scorer.Score(), 0);
        AssertEquals(4, scorer.GetIterator().NextDoc());
        AssertEquals(1, scorer.Score(), 0);
        AssertEquals(6, scorer.GetIterator().NextDoc());
        AssertEquals(2, scorer.Score(), 0);
        AssertEquals(DocIdSetIterator.NoMoreDocs, scorer.GetIterator().NextDoc());
        scorer = ReqOptScorer(searcher, reqQ, optQ, false);
        scorer.SetMinCompetitiveScore(MathUtils.NextUp(1F));
        AssertEquals(3, scorer.GetIterator().NextDoc());
        AssertEquals(2, scorer.Score(), 0);
        AssertEquals(6, scorer.GetIterator().NextDoc());
        AssertEquals(2, scorer.Score(), 0);
        AssertEquals(DocIdSetIterator.NoMoreDocs, scorer.GetIterator().NextDoc());
        scorer = ReqOptScorer(searcher, reqQ, optQ, true);
        scorer.SetMinCompetitiveScore(MathUtils.NextUp(2F));
        AssertEquals(DocIdSetIterator.NoMoreDocs, scorer.GetIterator().NextDoc());
        reader.Dispose();
        dir.Dispose();
    }

    public virtual void TestMustRandomFrequentOpt()
    {
        DoTestRandom(Occur.Must, 0.5);
    }

    public virtual void TestMustRandomRareOpt()
    {
        DoTestRandom(Occur.Must, 0.05);
    }

    public virtual void TestFilterRandomFrequentOpt()
    {
        DoTestRandom(Occur.Filter, 0.5);
    }

    public virtual void TestFilterRandomRareOpt()
    {
        DoTestRandom(Occur.Filter, 0.05);
    }

    private void DoTestRandom(Occur reqOccur, double optFreq)
    {
        Directory dir = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir, NewIndexWriterConfig());
        int numDocs = AtLeast(1000);
        for (int i = 0; i < numDocs; ++i)
        {
            int numAs = Random().NextBoolean() ? 0 : 1 + Random().NextInt(5);
            int numBs = Random().NextDouble() < optFreq ? 0 : 1 + Random().NextInt(5);
            Document doc = new Document();
            for (int j = 0; j < numAs; ++j)
            {
                doc.Add(new StringField("f", "A", Field.Store.No));
            }

            for (int j = 0; j < numBs; ++j)
            {
                doc.Add(new StringField("f", "B", Field.Store.No));
            }

            if (Random().NextBoolean())
            {
                doc.Add(new StringField("f", "C", Field.Store.No));
            }

            w.AddDocument(doc);
        }

        IndexReader r = w.GetReader();
        w.Dispose();
        IndexSearcher searcher = NewSearcher(r);
        Query mustTerm = new TermQuery(new Term("f", "A"));
        Query shouldTerm = new TermQuery(new Term("f", "B"));
        Query query = new BooleanQuery.Builder().Add(mustTerm, reqOccur).Add(shouldTerm, Occur.Should).Build();
        TopScoreDocCollectorManager collectorManager = new TopScoreDocCollectorManager(10, int.MaxValue);
        TopDocs topDocs = searcher.Search(query, collectorManager);
        ScoreDoc[] expected = topDocs.ScoreDocs;
        // Also test a filtered query, since it does not compute the score on all
        // matches.
        query = new BooleanQuery.Builder().Add(query, Occur.Must).Add(new TermQuery(new Term("f", "C")), Occur.Filter).Build();
        collectorManager = new TopScoreDocCollectorManager(10, int.MaxValue);
        topDocs = searcher.Search(query, collectorManager);
        ScoreDoc[] expectedFiltered = topDocs.ScoreDocs;
        CheckHits.CheckTopScores(Random(), query, searcher);
        {
            Query q = new BooleanQuery.Builder().Add(new RandomApproximationQuery(mustTerm, Random()), reqOccur).Add(shouldTerm, Occur.Should).Build();
            collectorManager = new TopScoreDocCollectorManager(10, 1);
            topDocs = searcher.Search(q, collectorManager);
            ScoreDoc[] actual = topDocs.ScoreDocs;
            CheckHits.CheckEqual(query, expected, actual);
            q = new BooleanQuery.Builder().Add(mustTerm, reqOccur).Add(new RandomApproximationQuery(shouldTerm, Random()), Occur.Should).Build();
            collectorManager = new TopScoreDocCollectorManager(10, 1);
            topDocs = searcher.Search(q, collectorManager);
            actual = topDocs.ScoreDocs;
            CheckHits.CheckEqual(q, expected, actual);
            q = new BooleanQuery.Builder().Add(new RandomApproximationQuery(mustTerm, Random()), reqOccur).Add(new RandomApproximationQuery(shouldTerm, Random()), Occur.Should).Build();
            collectorManager = new TopScoreDocCollectorManager(10, 1);
            topDocs = searcher.Search(q, collectorManager);
            actual = topDocs.ScoreDocs;
            CheckHits.CheckEqual(q, expected, actual);
        }

        {
            Query nestedQ = new BooleanQuery.Builder().Add(query, Occur.Must).Add(new TermQuery(new Term("f", "C")), Occur.Filter).Build();
            CheckHits.CheckTopScores(Random(), nestedQ, searcher);
            query = new BooleanQuery.Builder().Add(query, Occur.Must).Add(new RandomApproximationQuery(new TermQuery(new Term("f", "C")), Random()), Occur.Filter).Build();
            collectorManager = new TopScoreDocCollectorManager(10, 1);
            topDocs = searcher.Search(nestedQ, collectorManager);
            ScoreDoc[] actualFiltered = topDocs.ScoreDocs;
            CheckHits.CheckEqual(nestedQ, expectedFiltered, actualFiltered);
        }

        {
            query = new BooleanQuery.Builder().Add(query, reqOccur).Add(new TermQuery(new Term("f", "C")), Occur.Should).Build();
            CheckHits.CheckTopScores(Random(), query, searcher);
            query = new BooleanQuery.Builder().Add(new TermQuery(new Term("f", "C")), reqOccur).Add(query, Occur.Should).Build();
            CheckHits.CheckTopScores(Random(), query, searcher);
        }

        r.Dispose();
        dir.Dispose();
    }

    private static Scorer ReqOptScorer(IndexSearcher searcher, Query reqQ, Query optQ, bool withBlockScore)
    {
        Scorer reqScorer = searcher.CreateWeight(reqQ, ScoreMode.TopScores, 1).GetScorer(searcher.IndexReader.Leaves[0]);
        Scorer optScorer = searcher.CreateWeight(optQ, ScoreMode.TopScores, 1).GetScorer(searcher.IndexReader.Leaves[0]);
        if (withBlockScore)
        {
            return new ReqOptSumScorer(reqScorer, optScorer, ScoreMode.TopScores);
        }
        else
        {
            return new AnonymousReqOptSumScorer(reqScorer, optScorer, ScoreMode.TopScores);
        }
    }

    private sealed class AnonymousReqOptSumScorer : ReqOptSumScorer
    {
        public AnonymousReqOptSumScorer(Scorer reqScorer, Scorer optScorer, ScoreMode scoreMode) : base(reqScorer, optScorer, scoreMode)
        {
        }

        public override float GetMaxScore(int upTo)
        {
            return float.PositiveInfinity;
        }
    }

    private class TermFreqTokenStream : TokenStream
    {
        private readonly string term;
        private readonly int termFreq;
        private readonly ICharTermAttribute termAtt;
        private readonly ITermFrequencyAttribute termFreqAtt;
        private bool finish;
        public TermFreqTokenStream(string term, int termFreq)
        {
            this.term = term;
            this.termFreq = termFreq;
            termAtt = AddAttribute<ICharTermAttribute>(typeof(ICharTermAttribute));
            termFreqAtt = AddAttribute<ITermFrequencyAttribute>(typeof(ITermFrequencyAttribute));
        }

        public override bool IncrementToken()
        {
            if (finish)
            {
                return false;
            }

            ClearAttributes();
            termAtt.Append(term);
            termFreqAtt.TermFrequency = termFreq;
            finish = true;
            return true;
        }

        public override void Reset()
        {
            finish = false;
        }
    }
}
