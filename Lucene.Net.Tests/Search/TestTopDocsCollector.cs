using Org.Apache.Lucene.Document;
using static Org.Apache.Lucene.Document.Field;
using Org.Apache.Lucene.Index;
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

namespace Org.Apache.Lucene.Search;
public class TestTopDocsCollector : LuceneTestCase
{
    private sealed class MyTopDocsCollectorMananger : CollectorManager<MyTopDocsCollector, MyTopDocsCollector>
    {
        private readonly int numHits;
        internal MyTopDocsCollectorMananger(int numHits)
        {
            this.numHits = numHits;
        }

        public MyTopDocsCollector NewCollector()
        {
            return new MyTopDocsCollector(numHits);
        }

        public MyTopDocsCollector Reduce(Collection<MyTopDocsCollector> collectors)
        {
            int totalHits = 0;
            MyTopDocsCollector myTopDocsCollector = new MyTopDocsCollector(numHits);
            foreach (MyTopDocsCollector collector in collectors)
            {
                totalHits += collector.totalHits;
                foreach (ScoreDoc scoreDoc in collector.pq)
                {
                    myTopDocsCollector.pq.InsertWithOverflow(scoreDoc);
                }
            }

            myTopDocsCollector.totalHits = totalHits;
            return myTopDocsCollector;
        }
    }

    private sealed class MyTopDocsCollector : TopDocsCollector<ScoreDoc>
    {
        public MyTopDocsCollector(int size) : base(new HitQueue(size, false))
        {
        }

        protected override TopDocs NewTopDocs(ScoreDoc[] results, int start)
        {
            if (results == null)
            {
                return EMPTY_TOPDOCS;
            }

            return new TopDocs(new TotalHits(totalHits, totalHitsRelation), results);
        }

        public override LeafCollector GetLeafCollector(LeafReaderContext context)
        {
            int @base = context.docBase;
            return new AnonymousLeafCollector(this, @base, context);
        }

        private sealed class AnonymousLeafCollector : LeafCollector
        {
            public void Collect(int doc)
            {
                ++this.pclass.pclass.totalHits;
                this.pclass.pclass.pq.InsertWithOverflow(new ScoreDoc(doc + @base, scores[context.docBase + doc]));
            }

            public void SetScorer(Scorable scorer)
            {
            }

            private readonly MyTopDocsCollector pclass;
            private readonly int @base;
            private readonly LeafReaderContext context;
            public AnonymousLeafCollector(MyTopDocsCollector pclass, int @base, LeafReaderContext context)
            {
                this.pclass = pclass;
                this.@base = @base;
                this.context = context;
            }
        }

        public override ScoreMode ScoreMode()
        {
            return ScoreMode.COMPLETE_NO_SCORES;
        }

        private readonly TestTopDocsCollector pclass;
    }

    // Scores array to be used by MyTopDocsCollector. If it is changed, MAX_SCORE
    // must also change.
    private static readonly float[] scores = new float[]
    {
        0.7767749F,
        1.7839992F,
        8.9925785F,
        7.9608946F,
        0.07948637F,
        2.6356435F,
        7.4950366F,
        7.1490803F,
        8.108544F,
        4.961808F,
        2.2423935F,
        7.285586F,
        4.6699767F,
        2.9655676F,
        6.953706F,
        5.383931F,
        6.9916306F,
        8.365894F,
        7.888485F,
        8.723962F,
        3.1796896F,
        0.39971232F,
        1.3077754F,
        6.8489285F,
        9.17561F,
        5.060466F,
        7.9793315F,
        8.601509F,
        4.1858315F,
        0.28146625F
    };
    private static readonly float MAX_SCORE = 9.17561F;
    private Org.Apache.Lucene.Store.Directory dir;
    private IndexReader reader;
    private TopDocsCollector<ScoreDoc> DoSearch(int numResults)
    {
        Query q = new MatchAllDocsQuery();
        IndexSearcher searcher = NewSearcher(reader);
        return searcher.Search(q, new MyTopDocsCollectorMananger(numResults));
    }

    private TopDocs DoSearchWithThreshold(int numResults, int thresHold, Query q, IndexReader indexReader)
    {
        IndexSearcher searcher = NewSearcher(indexReader, true, true, false);
        TopScoreDocCollectorManager collectorManager = new TopScoreDocCollectorManager(numResults, null, thresHold, searcher.GetSlices().Length > 1);
        return searcher.Search(q, collectorManager);
    }

    private static TopDocs DoConcurrentSearchWithThreshold(int numResults, int threshold, Query q, IndexReader indexReader)
    {
        IndexSearcher searcher = NewSearcher(indexReader, true, true, true);
        TopScoreDocCollectorManager collectorManager = new TopScoreDocCollectorManager(numResults, null, threshold, searcher.GetSlices().Length > 1);
        return searcher.Search(q, collectorManager);
    }

    public override void SetUp()
    {
        base.SetUp();
        // populate an index with 30 documents, this should be enough for the test.
        // The documents have no content - the test uses MatchAllDocsQuery().
        dir = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir);
        for (int i = 0; i < 30; i++)
        {
            writer.AddDocument(new Org.Apache.Lucene.Document.Document());
        }

        reader = writer.GetReader();
        writer.Dispose();
    }

    public override void TearDown()
    {
        reader.Dispose();
        dir.Dispose();
        dir = null;
        base.TearDown();
    }

    public virtual void TestInvalidArguments()
    {
        int numResults = 5;
        TopDocsCollector<ScoreDoc> tdc = DoSearch(numResults);
        // start < 0
        ArgumentException exception = ExpectThrows(typeof(ArgumentException), (() =>
        {
            tdc.TopDocs(-1);
        }));
        AssertEquals("Expected value of starting position is between 0 and 5, got -1", exception.GetMessage());
        // start == pq.size()
        AssertEquals(0, tdc.TopDocs(numResults).scoreDocs.Length);
        // howMany < 0
        exception = ExpectThrows(typeof(ArgumentException), (() =>
        {
            tdc.TopDocs(0, -1);
        }));
        AssertEquals("Number of hits requested must be greater than 0 but value was -1", exception.GetMessage());
    }

    public virtual void TestZeroResults()
    {
        TopDocsCollector<ScoreDoc> tdc = new MyTopDocsCollector(5);
        AssertEquals(0, tdc.TopDocs(0, 1).scoreDocs.Length);
    }

    public virtual void TestFirstResultsPage()
    {
        TopDocsCollector<ScoreDoc> tdc = DoSearch(15);
        AssertEquals(10, tdc.TopDocs(0, 10).scoreDocs.Length);
    }

    public virtual void TestSecondResultsPages()
    {
        TopDocsCollector<ScoreDoc> tdc = DoSearch(15);
        // ask for more results than are available
        AssertEquals(5, tdc.TopDocs(10, 10).scoreDocs.Length);
        // ask for 5 results (exactly what there should be
        tdc = DoSearch(15);
        AssertEquals(5, tdc.TopDocs(10, 5).scoreDocs.Length);
        // ask for less results than there are
        tdc = DoSearch(15);
        AssertEquals(4, tdc.TopDocs(10, 4).scoreDocs.Length);
    }

    public virtual void TestGetAllResults()
    {
        TopDocsCollector<ScoreDoc> tdc = DoSearch(15);
        AssertEquals(15, tdc.TopDocs().scoreDocs.Length);
    }

    public virtual void TestGetResultsFromStart()
    {
        TopDocsCollector<ScoreDoc> tdc = DoSearch(15);
        // should bring all results
        AssertEquals(15, tdc.TopDocs(0).scoreDocs.Length);
        tdc = DoSearch(15);
        // get the last 5 only.
        AssertEquals(5, tdc.TopDocs(10).scoreDocs.Length);
    }

    public virtual void TestIllegalArguments()
    {
        TopDocsCollector<ScoreDoc> tdc = DoSearch(15);
        ArgumentException expected = ExpectThrows(typeof(ArgumentException), (() =>
        {
            tdc.TopDocs(-1);
        }));
        AssertEquals("Expected value of starting position is between 0 and 15, got -1", expected.GetMessage());
        expected = ExpectThrows(typeof(ArgumentException), (() =>
        {
            tdc.TopDocs(9, -1);
        }));
        AssertEquals("Number of hits requested must be greater than 0 but value was -1", expected.GetMessage());
    }

    // This does not test the PQ's correctness, but whether topDocs()
    // implementations return the results in decreasing score order.
    public virtual void TestResultsOrder()
    {
        TopDocsCollector<ScoreDoc> tdc = DoSearch(15);
        ScoreDoc[] sd = tdc.TopDocs().scoreDocs;
        AssertEquals(MAX_SCORE, sd[0].score, 0F);
        for (int i = 1; i < sd.Length; i++)
        {
            AssertTrue(sd[i - 1].score >= sd[i].score);
        }
    }

    private class Score : Scorable
    {
        internal float score;
        internal float minCompetitiveScore = null;
        public override void SetMinCompetitiveScore(float score)
        {
            if (!(minCompetitiveScore == null || score >= minCompetitiveScore))
                Debug.Fail("minCompetitiveScore==null||score>=minCompetitiveScore");
            this.minCompetitiveScore = score;
        }

        public override float Score()
        {
            return score;
        }
    }

    public virtual void TestSetMinCompetitiveScore()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig().SetMergePolicy(NoMergePolicy.INSTANCE));
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        w.AddDocuments(Arrays.AsList(doc, doc, doc, doc));
        w.Flush();
        w.AddDocuments(Arrays.AsList(doc, doc));
        w.Flush();
        IndexReader reader = DirectoryReader.Open(w);
        AssertEquals(2, reader.Leaves().Count);
        w.Dispose();
        TopScoreDocCollectorManager collectorManager = new TopScoreDocCollectorManager(2, 2);
        TopScoreDocCollector collector = collectorManager.NewCollector();
        Score scorer = new Score();
        LeafCollector leafCollector = collector.GetLeafCollector(reader.Leaves()[0]);
        leafCollector.SetScorer(scorer);
        AssertNull(scorer.minCompetitiveScore);
        scorer.score = 1;
        leafCollector.Collect(0);
        AssertNull(scorer.minCompetitiveScore);
        scorer.score = 2;
        leafCollector.Collect(1);
        AssertNull(scorer.minCompetitiveScore);
        scorer.score = 3;
        leafCollector.Collect(2);
        AssertEquals(Math.NextUp(2F), scorer.minCompetitiveScore, 0F);
        scorer.score = 0.5F;
        // Make sure we do not call setMinCompetitiveScore for non-competitive hits
        scorer.minCompetitiveScore = null;
        leafCollector.Collect(3);
        AssertNull(scorer.minCompetitiveScore);
        scorer.score = 4;
        leafCollector.Collect(4);
        AssertEquals(Math.NextUp(3F), scorer.minCompetitiveScore, 0F);
        // Make sure the min score is set on scorers on new segments
        scorer = new Score();
        leafCollector = collector.GetLeafCollector(reader.Leaves()[1]);
        leafCollector.SetScorer(scorer);
        AssertEquals(Math.NextUp(3F), scorer.minCompetitiveScore, 0F);
        scorer.score = 1;
        leafCollector.Collect(0);
        AssertEquals(Math.NextUp(3F), scorer.minCompetitiveScore, 0F);
        scorer.score = 4;
        leafCollector.Collect(1);
        AssertEquals(Math.NextUp(4F), scorer.minCompetitiveScore, 0F);
        reader.Dispose();
        dir.Dispose();
    }

    public virtual void TestSharedCountCollectorManager()
    {
        Query q = new MatchAllDocsQuery();
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig().SetMergePolicy(NoMergePolicy.INSTANCE));
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        w.AddDocuments(Arrays.AsList(doc, doc, doc, doc));
        w.Flush();
        w.AddDocuments(Arrays.AsList(doc, doc));
        w.Flush();
        IndexReader reader = DirectoryReader.Open(w);
        AssertEquals(2, reader.Leaves().Count);
        w.Dispose();
        TopDocs tdc = DoConcurrentSearchWithThreshold(5, 10, q, reader);
        TopDocs tdc2 = DoSearchWithThreshold(5, 10, q, reader);
        CheckHits.CheckEqual(q, tdc.scoreDocs, tdc2.scoreDocs);
        reader.Dispose();
        dir.Dispose();
    }

    public virtual void TestTotalHits()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig().SetMergePolicy(NoMergePolicy.INSTANCE));
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        w.AddDocuments(Arrays.AsList(doc, doc, doc, doc));
        w.Flush();
        w.AddDocuments(Arrays.AsList(doc, doc, doc, doc, doc, doc));
        w.Flush();
        IndexReader reader = DirectoryReader.Open(w);
        AssertEquals(2, reader.Leaves().Count);
        w.Dispose();
        for (int totalHitsThreshold = 0; totalHitsThreshold < 20; ++totalHitsThreshold)
        {
            TopScoreDocCollectorManager collectorManager = new TopScoreDocCollectorManager(2, totalHitsThreshold);
            TopScoreDocCollector collector = collectorManager.NewCollector();
            Score scorer = new Score();
            LeafCollector leafCollector = collector.GetLeafCollector(reader.Leaves()[0]);
            leafCollector.SetScorer(scorer);
            scorer.score = 3;
            leafCollector.Collect(0);
            scorer.score = 3;
            leafCollector.Collect(1);
            leafCollector = collector.GetLeafCollector(reader.Leaves()[1]);
            leafCollector.SetScorer(scorer);
            scorer.score = 3;
            leafCollector.Collect(1);
            scorer.score = 4;
            leafCollector.Collect(1);
            TopDocs topDocs = collector.TopDocs();
            AssertEquals(4, topDocs.totalHits.Value());
            AssertEquals(totalHitsThreshold < 4, scorer.minCompetitiveScore != null);
            AssertEquals(new TotalHits(4, totalHitsThreshold < 4 ? TotalHits.Relation.GREATER_THAN_OR_EQUAL_TO : TotalHits.Relation.EQUAL_TO), topDocs.totalHits);
        }

        reader.Dispose();
        dir.Dispose();
    }

    public virtual void TestRelationVsTopDocsCount()
    {
        using (Org.Apache.Lucene.Store.Directory dir = NewDirectory())
        using (Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig().SetMergePolicy(NoMergePolicy.INSTANCE)))
        {
            Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
            doc.Add(new TextField("f", "foo bar", Store.NO));
            w.AddDocuments(Arrays.AsList(doc, doc, doc, doc, doc));
            w.Flush();
            w.AddDocuments(Arrays.AsList(doc, doc, doc, doc, doc));
            w.Flush();
            using (IndexReader reader = DirectoryReader.Open(w))
            {
                IndexSearcher searcher = new IndexSearcher(reader);
                TopScoreDocCollectorManager collectorManager = new TopScoreDocCollectorManager(2, 10);
                TopDocs topDocs = searcher.Search(new TermQuery(new Term("f", "foo")), collectorManager);
                AssertEquals(10, topDocs.totalHits.Value());
                AssertEquals(TotalHits.Relation.EQUAL_TO, topDocs.totalHits.Relation());
                collectorManager = new TopScoreDocCollectorManager(2, 2);
                topDocs = searcher.Search(new TermQuery(new Term("f", "foo")), collectorManager);
                AssertTrue(10 >= topDocs.totalHits.Value());
                AssertEquals(TotalHits.Relation.GREATER_THAN_OR_EQUAL_TO, topDocs.totalHits.Relation());
                collectorManager = new TopScoreDocCollectorManager(10, 2);
                topDocs = searcher.Search(new TermQuery(new Term("f", "foo")), collectorManager);
                AssertEquals(10, topDocs.totalHits.Value());
                AssertEquals(TotalHits.Relation.EQUAL_TO, topDocs.totalHits.Relation());
            }
        }
    }

    public virtual void TestConcurrentMinScore()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig().SetMergePolicy(NoMergePolicy.INSTANCE));
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        w.AddDocuments(Arrays.AsList(doc, doc, doc, doc, doc));
        w.Flush();
        w.AddDocuments(Arrays.AsList(doc, doc, doc, doc, doc, doc));
        w.Flush();
        w.AddDocuments(Arrays.AsList(doc, doc));
        w.Flush();
        IndexReader reader = DirectoryReader.Open(w);
        AssertEquals(3, reader.Leaves().Count);
        w.Dispose();
        CollectorManager<TopScoreDocCollector, TopDocs> manager = new TopScoreDocCollectorManager(2, 0);
        TopScoreDocCollector collector = manager.NewCollector();
        TopScoreDocCollector collector2 = manager.NewCollector();
        AssertTrue(collector.minScoreAcc == collector2.minScoreAcc);
        MaxScoreAccumulator minValueChecker = collector.minScoreAcc;
        // force the check of the global minimum score on every round
        minValueChecker.modInterval = 0;
        Score scorer = new Score();
        Score scorer2 = new Score();
        LeafCollector leafCollector = collector.GetLeafCollector(reader.Leaves()[0]);
        leafCollector.SetScorer(scorer);
        LeafCollector leafCollector2 = collector2.GetLeafCollector(reader.Leaves()[1]);
        leafCollector2.SetScorer(scorer2);
        scorer.score = 3;
        leafCollector.Collect(0);
        AssertNull(minValueChecker.Get());
        AssertNull(scorer.minCompetitiveScore);
        scorer2.score = 6;
        leafCollector2.Collect(0);
        AssertNull(minValueChecker.Get());
        AssertNull(scorer2.minCompetitiveScore);
        scorer.score = 2;
        leafCollector.Collect(1);
        AssertEquals(2F, minValueChecker.Get().Score(), 0F);
        AssertEquals(Math.NextUp(2F), scorer.minCompetitiveScore, 0F);
        AssertNull(scorer2.minCompetitiveScore);
        scorer2.score = 9;
        leafCollector2.Collect(1);
        AssertEquals(6F, minValueChecker.Get().Score(), 0F);
        AssertEquals(Math.NextUp(2F), scorer.minCompetitiveScore, 0F);
        AssertEquals(Math.NextUp(6F), scorer2.minCompetitiveScore, 0F);
        scorer2.score = 7;
        leafCollector2.Collect(2);
        AssertEquals(minValueChecker.Get().Score(), 7F, 0F);
        AssertEquals(Math.NextUp(2F), scorer.minCompetitiveScore, 0F);
        AssertEquals(Math.NextUp(7F), scorer2.minCompetitiveScore, 0F);
        scorer2.score = 1;
        leafCollector2.Collect(3);
        AssertEquals(minValueChecker.Get().Score(), 7F, 0F);
        AssertEquals(Math.NextUp(2F), scorer.minCompetitiveScore, 0F);
        AssertEquals(Math.NextUp(7F), scorer2.minCompetitiveScore, 0F);
        scorer.score = 10;
        leafCollector.Collect(2);
        AssertEquals(minValueChecker.Get().Score(), 7F, 0F);
        AssertEquals(7F, scorer.minCompetitiveScore, 0F);
        AssertEquals(Math.NextUp(7F), scorer2.minCompetitiveScore, 0F);
        scorer.score = 11;
        leafCollector.Collect(3);
        AssertEquals(minValueChecker.Get().Score(), 10, 0F);
        AssertEquals(Math.NextUp(10F), scorer.minCompetitiveScore, 0F);
        AssertEquals(Math.NextUp(7F), scorer2.minCompetitiveScore, 0F);
        TopScoreDocCollector collector3 = manager.NewCollector();
        LeafCollector leafCollector3 = collector3.GetLeafCollector(reader.Leaves()[2]);
        Score scorer3 = new Score();
        leafCollector3.SetScorer(scorer3);
        AssertEquals(Math.NextUp(10F), scorer3.minCompetitiveScore, 0F);
        scorer3.score = 1F;
        leafCollector3.Collect(0);
        AssertEquals(10F, minValueChecker.Get().Score(), 0F);
        AssertEquals(Math.NextUp(10F), scorer3.minCompetitiveScore, 0F);
        scorer.score = 11;
        leafCollector.Collect(4);
        AssertEquals(11F, minValueChecker.Get().Score(), 0F);
        AssertEquals(Math.NextUp(11F), scorer.minCompetitiveScore, 0F);
        AssertEquals(Math.NextUp(7F), scorer2.minCompetitiveScore, 0F);
        AssertEquals(Math.NextUp(10F), scorer3.minCompetitiveScore, 0F);
        scorer3.score = 2F;
        leafCollector3.Collect(1);
        AssertEquals(minValueChecker.Get().Score(), 11F, 0F);
        AssertEquals(Math.NextUp(11F), scorer.minCompetitiveScore, 0F);
        AssertEquals(Math.NextUp(7F), scorer2.minCompetitiveScore, 0F);
        AssertEquals(Math.NextUp(11F), scorer3.minCompetitiveScore, 0F);
        TopDocs topDocs = manager.Reduce(Arrays.AsList(collector, collector2, collector3));
        AssertEquals(11, topDocs.totalHits.Value());
        AssertEquals(new TotalHits(11, TotalHits.Relation.GREATER_THAN_OR_EQUAL_TO), topDocs.totalHits);
        leafCollector.SetScorer(scorer);
        leafCollector2.SetScorer(scorer2);
        leafCollector3.SetScorer(scorer3);
        reader.Dispose();
        dir.Dispose();
    }

    public virtual void TestRandomMinCompetitiveScore()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir, NewIndexWriterConfig());
        int numDocs = AtLeast(1000);
        for (int i = 0; i < numDocs; ++i)
        {
            int numAs = 1 + Random().NextInt(5);
            int numBs = Random().NextFloat() < 0.5F ? 0 : 1 + Random().NextInt(5);
            int numCs = Random().NextFloat() < 0.1F ? 0 : 1 + Random().NextInt(5);
            Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
            for (int j = 0; j < numAs; ++j)
            {
                doc.Add(new StringField("f", "A", Field.Store.NO));
            }

            for (int j = 0; j < numBs; ++j)
            {
                doc.Add(new StringField("f", "B", Field.Store.NO));
            }

            for (int j = 0; j < numCs; ++j)
            {
                doc.Add(new StringField("f", "C", Field.Store.NO));
            }

            w.AddDocument(doc);
        }

        IndexReader indexReader = w.GetReader();
        w.Dispose();
        Query[] queries = new Query[]
        {
            new TermQuery(new Term("f", "A")),
            new TermQuery(new Term("f", "B")),
            new TermQuery(new Term("f", "C")),
            new BooleanQuery.Builder().Add(new TermQuery(new Term("f", "A")), BooleanClause.Occur.MUST).Add(new TermQuery(new Term("f", "B")), BooleanClause.Occur.SHOULD).Build()
        };
        foreach (Query query in queries)
        {
            TopDocs tdc = DoConcurrentSearchWithThreshold(5, 0, query, indexReader);
            TopDocs tdc2 = DoSearchWithThreshold(5, 0, query, indexReader);
            AssertTrue(tdc.totalHits.Value() > 0);
            AssertTrue(tdc2.totalHits.Value() > 0);
            CheckHits.CheckEqual(query, tdc.scoreDocs, tdc2.scoreDocs);
        }

        indexReader.Dispose();
        dir.Dispose();
    }

    public virtual void TestRealisticConcurrentMinimumScore()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir);
        using (LineFileDocs docs = new LineFileDocs(Random()))
        {
            int numDocs = AtLeast(100);
            for (int i = 0; i < numDocs; i++)
            {
                writer.AddDocument(docs.NextDoc());
            }
        }

        IndexReader reader = writer.GetReader();
        writer.Dispose();
        Terms terms = MultiTerms.GetTerms(reader, "body");
        int termCount = 0;
        Org.Apache.Lucene.Index.TermsEnum termsEnum = terms.GetEnumerator();
        while (termsEnum.Next() != null)
        {
            termCount++;
        }

        AssertTrue(termCount > 0);
        // Target ~10 terms to search:
        double chance = 10.0 / termCount;
        termsEnum = terms.GetEnumerator();
        while (termsEnum.Next() != null)
        {
            if (Random().NextDouble() <= chance)
            {
                BytesRef term = BytesRef.DeepCopyOf(termsEnum.Term());
                Query query = new TermQuery(new Term("body", term));
                TopDocs tdc = DoConcurrentSearchWithThreshold(5, 0, query, reader);
                TopDocs tdc2 = DoSearchWithThreshold(5, 0, query, reader);
                CheckHits.CheckEqual(query, tdc.scoreDocs, tdc2.scoreDocs);
            }
        }

        reader.Dispose();
        dir.Dispose();
    }
}