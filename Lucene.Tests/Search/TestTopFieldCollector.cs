using static Lucene.Search.SortField;
using Lucene.Document;
using static Lucene.Document.Field;
using Lucene.Index;
using static Lucene.Search.BooleanClause;
//using Lucene.Search.FieldValueHitQueue;
using Lucene.Store;
using Lucene.Tests.Index;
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
using static Lucene.Tests.Index.PointsStackTracker;

using static System.MatcherAssert.Matchers;
namespace Lucene.Search;
public class TestTopFieldCollector : LuceneTestCase
{
    private IndexSearcher @is;
    private IndexReader ir;
    private Lucene.Store.Directory dir;
    public override void SetUp()
    {
        base.SetUp();
        dir = NewDirectory();
        RandomIndexWriter iw = new RandomIndexWriter(Random(), dir);
        int numDocs = AtLeast(100);
        for (int i = 0; i < numDocs; i++)
        {
            Lucene.Document.Document doc = new Lucene.Document.Document();
            iw.AddDocument(doc);
        }

        ir = iw.GetReader();
        iw.Dispose();
        // cannot use threads with this IndexSearcher since some tests rely on no threads
        @is = NewSearcher(ir, true, true, false);
    }

    public override void Dispose()
    {
        ir.Dispose();
        dir.Dispose();
        base.Dispose();
    }

    private static TopDocs DoSearchWithThreshold(int numResults, int thresHold, Query q, Sort sort, IndexReader indexReader)
    {
        IndexSearcher searcher = NewSearcher(indexReader);
        TopFieldCollectorManager manager = new TopFieldCollectorManager(sort, numResults, null, thresHold);
        return searcher.Search(q, manager);
    }

    private static TopDocs DoConcurrentSearchWithThreshold(int numResults, int threshold, Query q, Sort sort, IndexReader indexReader)
    {
        IndexSearcher searcher = NewSearcher(indexReader, true, true, true);
        TopFieldCollectorManager collectorManager = new TopFieldCollectorManager(sort, numResults, null, threshold);
        TopDocs topDoc = searcher.Search(q, collectorManager);
        return topDoc;
    }

    public virtual void TestSortWithoutFillFields()
    {
        // There was previously a bug in TopFieldCollector when fillFields was set
        // to false - the same doc and score was set in ScoreDoc[] array. This test
        // asserts that if fillFields is false, the documents are set properly. It
        // does not use Searcher's default search methods (with Sort) since all set
        // fillFields to true.
        Sort[] sort = new Sort[]
        {
            new Sort(SortField.FIELD_DOC),
            new Sort()
        };
        for (int i = 0; i < sort.Length; i++)
        {
            Query q = MatchAllDocsQuery.INSTANCE;
            TopFieldCollectorManager collectorManager = new TopFieldCollectorManager(sort[i], 10, int.MaxValue);
            ScoreDoc[] sd = @is.Search(q, collectorManager).scoreDocs;
            for (int j = 1; j < sd.Length; j++)
            {
                AssertTrue(sd[j].doc != sd[j - 1].doc);
            }
        }
    }

    public virtual void TestSort()
    {
        // Two Sort criteria to instantiate the multi/single comparators.
        Sort[] sort = new Sort[]
        {
            new Sort(SortField.FIELD_DOC),
            new Sort()
        };
        for (int i = 0; i < sort.Length; i++)
        {
            Query q = MatchAllDocsQuery.INSTANCE;
            TopFieldCollectorManager tdc = new TopFieldCollectorManager(sort[i], 10, null, int.MaxValue);
            TopDocs td = @is.Search(q, tdc);
            ScoreDoc[] sd = td.scoreDocs;
            for (int j = 0; j < sd.Length; j++)
            {
                AssertTrue(float.IsNaN(sd[j].score));
            }
        }
    }

    public virtual void TestSharedHitcountCollector()
    {
        IndexSearcher concurrentSearcher = NewSearcher(ir, true, true, true);
        IndexSearcher singleThreadedSearcher = NewSearcher(ir, true, true, false);
        // Two Sort criteria to instantiate the multi/single comparators.
        Sort[] sort = new Sort[]
        {
            new Sort(SortField.FIELD_DOC),
            new Sort()
        };
        for (int i = 0; i < sort.Length; i++)
        {
            Query q = MatchAllDocsQuery.INSTANCE;
            TopFieldCollectorManager tdc = new TopFieldCollectorManager(sort[i], 10, int.MaxValue);
            TopDocs td = singleThreadedSearcher.Search(q, tdc);
            TopFieldCollectorManager tsdc = new TopFieldCollectorManager(sort[i], 10, int.MaxValue);
            TopDocs td2 = concurrentSearcher.Search(q, tsdc);
            ScoreDoc[] sd = td.scoreDocs;
            for (int j = 0; j < sd.Length; j++)
            {
                AssertTrue(float.IsNaN(sd[j].score));
            }

            CheckHits.CheckEqual(q, td.scoreDocs, td2.scoreDocs);
        }
    }

    public virtual void TestSortWithoutTotalHitTracking()
    {
        Sort sort = new Sort(SortField.FIELD_DOC);
        for (int i = 0; i < 2; i++)
        {
            Query q = MatchAllDocsQuery.INSTANCE;
            // check that setting trackTotalHits to false does not throw an NPE because
            // the index is not sorted
            TopFieldCollectorManager manager;
            if (i % 2 == 0)
            {
                manager = new TopFieldCollectorManager(sort, 10, 1);
            }
            else
            {
                FieldDoc fieldDoc = new FieldDoc(1, float.NaN, new object[] { 1 });
                manager = new TopFieldCollectorManager(sort, 10, fieldDoc, 1);
            }

            TopDocs td = @is.Search(q, manager);
            ScoreDoc[] sd = td.scoreDocs;
            for (int j = 0; j < sd.Length; j++)
            {
                AssertTrue(float.IsNaN(sd[j].score));
            }
        }
    }

    public virtual void TestTotalHits()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Sort sort = new Sort(new SortField("foo", SortField.Type.LONG));
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig().SetMergePolicy(NoMergePolicy.INSTANCE).SetIndexSort(sort).SetMaxBufferedDocs(7).SetRAMBufferSizeMB(IndexWriterConfig.DISABLE_AUTO_FLUSH));
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(new NumericDocValuesField("foo", 3));
        foreach (Lucene.Document.Document d in DummyArrays.AsList(doc, doc, doc, doc))
        {
            w.AddDocument(d);
        }

        w.Flush();
        foreach (Lucene.Document.Document d in DummyArrays.AsList(doc, doc, doc, doc, doc, doc))
        {
            w.AddDocument(d);
        }

        w.Flush();
        IndexReader reader = DirectoryReader.Open(w);
        AssertEquals(2, reader.Leaves().Count);
        w.Dispose();
        for (int totalHitsThreshold = 0; totalHitsThreshold < 20; ++totalHitsThreshold)
        {
            foreach (FieldDoc after in new FieldDoc[]
            {
                null,
                new FieldDoc(4, float.NaN, new object[] { 2L })
            }

            )
            {
                TopFieldCollector collector = new TopFieldCollectorManager(sort, 2, after, totalHitsThreshold).NewCollector();
                ScoreClass scorer = new ScoreClass();
                LeafCollector leafCollector1 = collector.GetLeafCollector(reader.Leaves()[0]);
                leafCollector1.SetScorer(scorer);
                scorer.score = 3;
                leafCollector1.Collect(0);
                scorer.score = 3;
                leafCollector1.Collect(1);
                LeafCollector leafCollector2 = collector.GetLeafCollector(reader.Leaves()[1]);
                leafCollector2.SetScorer(scorer);
                scorer.score = 3;
                if (totalHitsThreshold < 3)
                {
                    ExpectThrows(typeof(CollectionTerminatedException), (() => leafCollector2.Collect(0)));
                    TopDocs subTopDocs = collector.TopDocs();
                    AssertEquals(new TotalHits(3, TotalHits.Relation.GREATER_THAN_OR_EQUAL_TO), subTopDocs.totalHits);
                    continue;
                }
                else
                {
                    leafCollector2.Collect(0);
                }

                scorer.score = 4;
                if (totalHitsThreshold == 3)
                {
                    ExpectThrows<CollectionTerminatedException>(typeof(CollectionTerminatedException), (() => leafCollector2.Collect(1)));
                    TopDocs subtopDocs = collector.TopDocs();
                    AssertEquals(new TotalHits(4, TotalHits.Relation.GREATER_THAN_OR_EQUAL_TO), subtopDocs.totalHits);
                    continue;
                }
                else
                {
                    leafCollector2.Collect(1);
                }

                TopDocs topDocs = collector.TopDocs();
                AssertEquals(new TotalHits(4, TotalHits.Relation.EQUAL_TO), topDocs.totalHits);
            }
        }

        reader.Dispose();
        dir.Dispose();
    }

    private class ScoreClass : Scorable
    {
        internal float score;
        internal float? minCompetitiveScore = null;
        public override void SetMinCompetitiveScore(float minCompetitiveScore)
        {
            this.minCompetitiveScore = minCompetitiveScore;
        }

        public override float Score()
        {
            return score;
        }
    }

    public virtual void TestSetMinCompetitiveScore()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig().SetMergePolicy(NoMergePolicy.INSTANCE));
        Lucene.Document.Document doc = new Lucene.Document.Document();
        w.AddDocuments(DummyArrays.AsList(doc, doc, doc, doc, doc));
        w.Flush();
        w.AddDocuments(DummyArrays.AsList(doc, doc));
        w.Flush();
        IndexReader reader = DirectoryReader.Open(w);
        AssertEquals(2, reader.Leaves().Count);
        w.Dispose();
        Sort sort = new Sort(FIELD_SCORE, new SortField("foo", SortField.Type.LONG));
        TopFieldCollector collector = new TopFieldCollectorManager(sort, 2, 2).NewCollector();
        ScoreClass scorer = new ScoreClass();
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
        AssertEquals(2F, scorer.minCompetitiveScore, 0F);
        scorer.score = 0.5F;
        // Make sure we do not call setMinCompetitiveScore for non-competitive hits
        scorer.minCompetitiveScore = float.NaN;
        leafCollector.Collect(3);
        AssertTrue(float.IsNaN(scorer.minCompetitiveScore.Value));
        scorer.score = 4;
        leafCollector.Collect(4);
        AssertEquals(3F, scorer.minCompetitiveScore, 0F);
        // Make sure the min score is set on scorers on new segments
        scorer = new ScoreClass();
        leafCollector = collector.GetLeafCollector(reader.Leaves()[1]);
        leafCollector.SetScorer(scorer);
        AssertEquals(3F, scorer.minCompetitiveScore, 0F);
        scorer.score = 1;
        leafCollector.Collect(0);
        AssertEquals(3F, scorer.minCompetitiveScore, 0F);
        scorer.score = 4;
        leafCollector.Collect(1);
        AssertEquals(4F, scorer.minCompetitiveScore, 0F);
        reader.Dispose();
        dir.Dispose();
    }

    public virtual void TestTotalHitsWithScore()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig().SetMergePolicy(NoMergePolicy.INSTANCE));
        Lucene.Document.Document doc = new Lucene.Document.Document();
        w.AddDocuments(DummyArrays.AsList(doc, doc, doc, doc));
        w.Flush();
        w.AddDocuments(DummyArrays.AsList(doc, doc, doc, doc, doc, doc));
        w.Flush();
        IndexReader reader = DirectoryReader.Open(w);
        AssertEquals(2, reader.Leaves().Count);
        w.Dispose();
        for (int totalHitsThreshold = 0; totalHitsThreshold < 20; ++totalHitsThreshold)
        {
            Sort sort = new Sort(FIELD_SCORE, new SortField("foo", SortField.Type.LONG));
            TopFieldCollector collector = new TopFieldCollectorManager(sort, 2, totalHitsThreshold).NewCollector();
            ScoreClass scorer = new ScoreClass();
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
            AssertEquals(totalHitsThreshold < 4, scorer.minCompetitiveScore != null);
            AssertEquals(new TotalHits(4, totalHitsThreshold < 4 ? TotalHits.Relation.GREATER_THAN_OR_EQUAL_TO : TotalHits.Relation.EQUAL_TO), topDocs.totalHits);
        }

        reader.Dispose();
        dir.Dispose();
    }

    public virtual void TestSortNoResults()
    {
        // Two Sort criteria to instantiate the multi/single comparators.
        Sort[] sort = new Sort[]
        {
            new Sort(SortField.FIELD_DOC),
            new Sort()
        };
        for (int i = 0; i < sort.Length; i++)
        {
            TopDocsCollector<FieldValueHitQueue.Entry> tdc = new TopFieldCollectorManager(sort[i], 10, null, int.MaxValue).NewCollector();
            TopDocs td = tdc.TopDocs();
            AssertEquals(0, td.totalHits.value);
        }
    }

    public virtual void TestComputeScoresOnlyOnce()
    {
        Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir);
        Lucene.Document.Document doc = new Lucene.Document.Document();
        StringField text = new StringField("text", "foo", Field.Store.NO);
        doc.Add(text);
        NumericDocValuesField relevance = new NumericDocValuesField("relevance", 1);
        doc.Add(relevance);
        w.AddDocument(doc);
        text.SetStringValue("bar");
        w.AddDocument(doc);
        text.SetStringValue("baz");
        w.AddDocument(doc);
        IndexReader reader = w.GetReader();
        Query foo = new TermQuery(new Term("text", "foo"));
        Query bar = new TermQuery(new Term("text", "bar"));
        foo = new BoostQuery(foo, 2);
        Query baz = new TermQuery(new Term("text", "baz"));
        baz = new BoostQuery(baz, 3);
        Query query = new BooleanQuery.Builder().Add(foo, Occur.SHOULD).Add(bar, Occur.SHOULD).Add(baz, Occur.SHOULD).Build();
        IndexSearcher searcher = NewSearcher(reader);
        foreach (Sort sort in new Sort[]
        {
            new Sort(FIELD_SCORE),
            new Sort(new SortField("f", SortField.Type.SCORE))
        }

        )
        {
            searcher.Search(query, new AnonymousCollectorManager(sort));
        }

        reader.Dispose();
        w.Dispose();
        dir.Dispose();
    }

    private sealed class AnonymousFilterScorable : FilterScorable
    {
        internal int lastComputedDoc = -1;
        public override float Score()
        {
            if (lastComputedDoc == this.aclass.currentDoc)
            {
                throw new InvalidOperationException("Score computed twice on " + this.aclass.currentDoc);
            }

            lastComputedDoc = this.aclass.currentDoc;
            return scorer.Score();
        }

        private readonly Lucene.Search.Scorable scorer;
        private readonly AnonymousFilterLeafCollector aclass;

        public AnonymousFilterScorable(Lucene.Search.Scorable scorer, AnonymousFilterLeafCollector aclass) : base(scorer)
        {
            this.scorer = scorer;
            this.aclass = aclass;
        }
    }

    private sealed class AnonymousFilterLeafCollector : FilterLeafCollector
    {
        internal int currentDoc = -1;

        public AnonymousFilterLeafCollector(LeafCollector @in) : base(@in)
        {
        }

        public override void Collect(int doc)
        {
            currentDoc = doc;
            base.Collect(doc);
        }

        public override void SetScorer(Scorable scorer)
        {
            Scorable s = new AnonymousFilterScorable(scorer, this);
            base.SetScorer(s);
        }
    }

    private sealed class AnonymousCollector : Collector
    {
        private TopFieldCollector topCollector;

        public AnonymousCollector(TopFieldCollector topCollector)
        {
            this.topCollector = topCollector;
        }

        public LeafCollector GetLeafCollector(LeafReaderContext context)
        {
            LeafCollector @in = topCollector.GetLeafCollector(context);
            return new AnonymousFilterLeafCollector(@in);
        }

        public ScoreMode ScoreMode()
        {
            return Lucene.Search.ScoreMode.COMPLETE;
        }
    }

    private sealed class AnonymousCollectorManager : CollectorManager<Collector, DummyVoid>
    {
        internal TopFieldCollectorManager topFieldCollectorManager;
        private Sort sort;

        public AnonymousCollectorManager(Sort sort)
        {
            this.sort = sort;
            topFieldCollectorManager = new TopFieldCollectorManager(sort, TestUtil.NextInt(Random(), 1, 2), int.MaxValue);
        }

        public Collector NewCollector()
        {
            TopFieldCollector topCollector = topFieldCollectorManager.NewCollector();
            return new AnonymousCollector(topCollector);
        }

        public DummyVoid Reduce(ICollection<Collector> collectors)
        {
            return null;
        }
    }

    public virtual void TestPopulateScores()
    {
        Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir);
        Lucene.Document.Document doc = new Lucene.Document.Document();
        TextField field = new TextField("f", "foo bar", Field.Store.NO);
        doc.Add(field);
        NumericDocValuesField sortField = new NumericDocValuesField("sort", 0);
        doc.Add(sortField);
        w.AddDocument(doc);
        field.SetStringValue("");
        sortField.SetLongValue(3);
        w.AddDocument(doc);
        field.SetStringValue("foo foo bar");
        sortField.SetLongValue(2);
        w.AddDocument(doc);
        w.Flush();
        field.SetStringValue("foo");
        sortField.SetLongValue(2);
        w.AddDocument(doc);
        field.SetStringValue("bar bar bar");
        sortField.SetLongValue(0);
        w.AddDocument(doc);
        IndexReader reader = w.GetReader();
        w.Dispose();
        IndexSearcher searcher = NewSearcher(reader);
        foreach (string queryText in new string[]
        {
            "foo",
            "bar"
        }

        )
        {
            Query query = new TermQuery(new Term("f", queryText));
            foreach (bool reverse in new bool[]
            {
                false,
                true
            }

            )
            {
                ScoreDoc[] sortedByDoc = searcher.Search(query, 10).scoreDocs;
                DummyArrays.Sort(sortedByDoc, Comparator.ComparingInt<ScoreDoc>(((sd) => sd.doc)));
                Sort sort = new Sort(new SortField("sort", SortField.Type.LONG, reverse));
                ScoreDoc[] sortedByField = searcher.Search(query, 10, sort).scoreDocs;
                ScoreDoc[] sortedByFieldClone = (ScoreDoc[])sortedByField.Clone();
                TopFieldCollector.PopulateScores(sortedByFieldClone, searcher, query);
                for (int i = 0; i < sortedByFieldClone.Length; ++i)
                {
                    AssertEquals(sortedByFieldClone[i].doc, sortedByField[i].doc);
                    AssertSame(((FieldDoc)(sortedByFieldClone[i])).fields, ((FieldDoc)(sortedByField[i])).fields);
                    AssertEquals(sortedByFieldClone[i].score, sortedByDoc[DummyArrays.BinarySearch(sortedByDoc, sortedByFieldClone[i], Comparator.ComparingInt<ScoreDoc>(((sd) => sd.doc)))].score, 0F);
                }
            }
        }

        reader.Dispose();
        dir.Dispose();
    }

    public virtual void TestConcurrentMinScore()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig().SetMergePolicy(NoMergePolicy.INSTANCE));
        Lucene.Document.Document doc = new Lucene.Document.Document();
        w.AddDocuments(DummyArrays.AsList(doc, doc, doc, doc, doc));
        w.Flush();
        w.AddDocuments(DummyArrays.AsList(doc, doc, doc, doc, doc, doc));
        w.Flush();
        w.AddDocuments(DummyArrays.AsList(doc, doc));
        w.Flush();
        IndexReader reader = DirectoryReader.Open(w);
        AssertEquals(3, reader.Leaves().Count);
        w.Dispose();
        Sort sort = new Sort(SortField.FIELD_SCORE, SortField.FIELD_DOC);
        CollectorManager<TopFieldCollector, TopFieldDocs> manager = new TopFieldCollectorManager(sort, 2, 0);
        TopFieldCollector collector = manager.NewCollector();
        TopFieldCollector collector2 = manager.NewCollector();
        AssertThat(collector2.minScoreAcc, SameInstance(collector.minScoreAcc));
        MaxScoreAccumulator minValueChecker = collector.minScoreAcc;
        // force the check of the global minimum score on every round
        minValueChecker.modInterval = 0;
        ScoreClass scorer = new ScoreClass();
        ScoreClass scorer2 = new ScoreClass();
        LeafCollector leafCollector = collector.GetLeafCollector(reader.Leaves()[0]);
        leafCollector.SetScorer(scorer);
        LeafCollector leafCollector2 = collector2.GetLeafCollector(reader.Leaves()[1]);
        leafCollector2.SetScorer(scorer2);
        scorer.score = 3;
        leafCollector.Collect(0);
        AssertEquals(long.MinValue, minValueChecker.GetRaw());
        AssertNull(scorer.minCompetitiveScore);
        scorer2.score = 6;
        leafCollector2.Collect(0);
        AssertEquals(long.MinValue, minValueChecker.GetRaw());
        AssertNull(scorer2.minCompetitiveScore);
        scorer.score = 2;
        leafCollector.Collect(1);
        AssertEquals(long.MinValue, minValueChecker.GetRaw());
        AssertNull(scorer.minCompetitiveScore);
        scorer2.score = 9;
        leafCollector2.Collect(1);
        AssertEquals(long.MinValue, minValueChecker.GetRaw());
        AssertNull(scorer2.minCompetitiveScore);
        scorer2.score = 7;
        leafCollector2.Collect(2);
        AssertEquals(7F, DocScoreEncoder.ToScore(minValueChecker.GetRaw()), 0F);
        AssertNull(scorer.minCompetitiveScore);
        AssertEquals(7F, scorer2.minCompetitiveScore, 0F);
        scorer2.score = 1;
        leafCollector2.Collect(3);
        AssertEquals(7F, DocScoreEncoder.ToScore(minValueChecker.GetRaw()), 0F);
        AssertNull(scorer.minCompetitiveScore);
        AssertEquals(7F, scorer2.minCompetitiveScore, 0F);
        scorer.score = 10;
        leafCollector.Collect(2);
        AssertEquals(7F, DocScoreEncoder.ToScore(minValueChecker.GetRaw()), 0F);
        AssertEquals(7F, scorer.minCompetitiveScore, 0F);
        AssertEquals(7F, scorer2.minCompetitiveScore, 0F);
        scorer.score = 11;
        leafCollector.Collect(3);
        AssertEquals(10F, DocScoreEncoder.ToScore(minValueChecker.GetRaw()), 0F);
        AssertEquals(10F, scorer.minCompetitiveScore, 0F);
        AssertEquals(7F, scorer2.minCompetitiveScore, 0F);
        TopFieldCollector collector3 = manager.NewCollector();
        LeafCollector leafCollector3 = collector3.GetLeafCollector(reader.Leaves()[2]);
        ScoreClass scorer3 = new ScoreClass();
        leafCollector3.SetScorer(scorer3);
        AssertEquals(10F, scorer3.minCompetitiveScore, 0F);
        scorer3.score = 1F;
        leafCollector3.Collect(0);
        AssertEquals(10F, DocScoreEncoder.ToScore(minValueChecker.GetRaw()), 0F);
        AssertEquals(10F, scorer3.minCompetitiveScore, 0F);
        scorer.score = 11;
        leafCollector.Collect(4);
        AssertEquals(11F, DocScoreEncoder.ToScore(minValueChecker.GetRaw()), 0F);
        AssertEquals(11F, scorer.minCompetitiveScore, 0F);
        AssertEquals(7F, scorer2.minCompetitiveScore, 0F);
        AssertEquals(10F, scorer3.minCompetitiveScore, 0F);
        scorer3.score = 2F;
        leafCollector3.Collect(1);
        AssertEquals(11F, DocScoreEncoder.ToScore(minValueChecker.GetRaw()), 0F);
        AssertEquals(11F, scorer.minCompetitiveScore, 0F);
        AssertEquals(7F, scorer2.minCompetitiveScore, 0F);
        AssertEquals(11F, scorer3.minCompetitiveScore, 0F);
        TopFieldDocs topDocs = manager.Reduce(DummyArrays.AsList(collector, collector2, collector3));
        AssertEquals(11, topDocs.totalHits.value);
        AssertEquals(new TotalHits(11, TotalHits.Relation.GREATER_THAN_OR_EQUAL_TO), topDocs.totalHits);
        leafCollector.SetScorer(scorer);
        leafCollector2.SetScorer(scorer2);
        leafCollector3.SetScorer(scorer3);
        reader.Dispose();
        dir.Dispose();
    }

    public virtual void TestRandomMinCompetitiveScore()
    {
        Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir, NewIndexWriterConfig());
        int numDocs = AtLeast(1000);
        for (int i = 0; i < numDocs; ++i)
        {
            int numAs = 1 + Random().NextInt(5);
            int numBs = Random().NextFloat() < 0.5F ? 0 : 1 + Random().NextInt(5);
            int numCs = Random().NextFloat() < 0.1F ? 0 : 1 + Random().NextInt(5);
            Lucene.Document.Document doc = new Lucene.Document.Document();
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
            Sort sort = new Sort(new SortField[] { SortField.FIELD_SCORE, SortField.FIELD_DOC });
            TopDocs tdc = DoConcurrentSearchWithThreshold(5, 0, query, sort, indexReader);
            TopDocs tdc2 = DoSearchWithThreshold(5, 0, query, sort, indexReader);
            AssertThat(tdc.totalHits.value, GreaterThan(0L));
            AssertThat(tdc2.totalHits.value, GreaterThan(0L));
            CheckHits.CheckEqual(query, tdc.scoreDocs, tdc2.scoreDocs);
        }

        indexReader.Dispose();
        dir.Dispose();
    }

    public virtual void TestRelationVsTopDocsCount()
    {
        Sort sort = new Sort(SortField.FIELD_SCORE, SortField.FIELD_DOC);
        using (Lucene.Store.Directory dir = NewDirectory())
        using (Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig().SetMergePolicy(NoMergePolicy.INSTANCE)))
        {
            Lucene.Document.Document doc = new Lucene.Document.Document();
            doc.Add(new TextField("f", "foo bar", Field.Store.NO));
            w.AddDocuments(DummyArrays.AsList(doc, doc, doc, doc, doc));
            w.Flush();
            w.AddDocuments(DummyArrays.AsList(doc, doc, doc, doc, doc));
            w.Flush();
            using (IndexReader reader = DirectoryReader.Open(w))
            {
                IndexSearcher searcher = new IndexSearcher(reader);
                TopFieldCollectorManager collectorManager = new TopFieldCollectorManager(sort, 2, null, 10);
                TopDocs topDocs = searcher.Search(new TermQuery(new Term("f", "foo")), collectorManager);
                AssertEquals(10, topDocs.totalHits.value);
                AssertEquals(TotalHits.Relation.EQUAL_TO, topDocs.totalHits.relation);
                collectorManager = new TopFieldCollectorManager(sort, 2, null, 2);
                topDocs = searcher.Search(new TermQuery(new Term("f", "foo")), collectorManager);
                AssertThat(topDocs.totalHits.value, LessThanOrEqualTo(10L));
                AssertEquals(TotalHits.Relation.GREATER_THAN_OR_EQUAL_TO, topDocs.totalHits.relation);
                collectorManager = new TopFieldCollectorManager(sort, 10, null, 2);
                topDocs = searcher.Search(new TermQuery(new Term("f", "foo")), collectorManager);
                AssertEquals(10, topDocs.totalHits.value);
                AssertEquals(TotalHits.Relation.EQUAL_TO, topDocs.totalHits.relation);
            }
        }
    }
}