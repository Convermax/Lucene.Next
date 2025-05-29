using static Org.Apache.Lucene.Search.SortField;
using Org.Apache.Lucene.Document;
using static Org.Apache.Lucene.Document.Field;
using Org.Apache.Lucene.Index;
using static Org.Apache.Lucene.Search.BooleanClause;
using Org.Apache.Lucene.Search.FieldValueHitQueue;
using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Tests.Index;
using Org.Apache.Lucene.Tests.Search;
using Org.Apache.Lucene.Tests.Util;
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
public class TestTopFieldCollector : LuceneTestCase
{
    private IndexSearcher @is;
    private IndexReader ir;
    private Org.Apache.Lucene.Store.Directory dir;
    public override void SetUp()
    {
        base.SetUp();
        dir = NewDirectory();
        RandomIndexWriter iw = new RandomIndexWriter(Random(), dir);
        int numDocs = AtLeast(100);
        for (int i = 0; i < numDocs; i++)
        {
            Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
            iw.AddDocument(doc);
        }

        ir = iw.GetReader();
        iw.Dispose();
        // cannot use threads with this IndexSearcher since some tests rely on no threads
        @is = NewSearcher(ir, true, true, false);
    }

    public override void TearDown()
    {
        ir.Dispose();
        dir.Dispose();
        base.TearDown();
    }

    private static TopDocs DoSearchWithThreshold(int numResults, int thresHold, Query q, Sort sort, IndexReader indexReader)
    {
        IndexSearcher searcher = NewSearcher(indexReader);
        TopFieldCollectorManager manager = new TopFieldCollectorManager(sort, numResults, null, thresHold, searcher.GetSlices().Length > 1);
        return searcher.Search(q, manager);
    }

    private static TopDocs DoConcurrentSearchWithThreshold(int numResults, int threshold, Query q, Sort sort, IndexReader indexReader)
    {
        IndexSearcher searcher = NewSearcher(indexReader, true, true, true);
        TopFieldCollectorManager collectorManager = new TopFieldCollectorManager(sort, numResults, null, threshold, searcher.GetSlices().Length > 1);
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
            Query q = new MatchAllDocsQuery();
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
            Query q = new MatchAllDocsQuery();
            TopFieldCollectorManager tdc = new TopFieldCollectorManager(sort[i], 10, null, int.MaxValue, false);
            TopDocs td = @is.Search(q, tdc);
            ScoreDoc[] sd = td.scoreDocs;
            for (int j = 0; j < sd.Length; j++)
            {
                AssertTrue(Float.IsNaN(sd[j].score));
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
            Query q = new MatchAllDocsQuery();
            TopFieldCollectorManager tdc = new TopFieldCollectorManager(sort[i], 10, int.MaxValue);
            TopDocs td = singleThreadedSearcher.Search(q, tdc);
            TopFieldCollectorManager tsdc = new TopFieldCollectorManager(sort[i], 10, int.MaxValue);
            TopDocs td2 = concurrentSearcher.Search(q, tsdc);
            ScoreDoc[] sd = td.scoreDocs;
            for (int j = 0; j < sd.Length; j++)
            {
                AssertTrue(Float.IsNaN(sd[j].score));
            }

            CheckHits.CheckEqual(q, td.scoreDocs, td2.scoreDocs);
        }
    }

    public virtual void TestSortWithoutTotalHitTracking()
    {
        Sort sort = new Sort(SortField.FIELD_DOC);
        for (int i = 0; i < 2; i++)
        {
            Query q = new MatchAllDocsQuery();
            // check that setting trackTotalHits to false does not throw an NPE because
            // the index is not sorted
            TopFieldCollectorManager manager;
            if (i % 2 == 0)
            {
                manager = new TopFieldCollectorManager(sort, 10, 1);
            }
            else
            {
                FieldDoc fieldDoc = new FieldDoc(1, Float.NaN, new object[] { 1 });
                manager = new TopFieldCollectorManager(sort, 10, fieldDoc, 1);
            }

            TopDocs td = @is.Search(q, manager);
            ScoreDoc[] sd = td.scoreDocs;
            for (int j = 0; j < sd.Length; j++)
            {
                AssertTrue(Float.IsNaN(sd[j].score));
            }
        }
    }

    public virtual void TestTotalHits()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Sort sort = new Sort(new SortField("foo", SortField.Type.LONG));
        Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig().SetMergePolicy(NoMergePolicy.INSTANCE).SetIndexSort(sort).SetMaxBufferedDocs(7).SetRAMBufferSizeMB(IndexWriterConfig.DISABLE_AUTO_FLUSH));
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new NumericDocValuesField("foo", 3));
        foreach (Org.Apache.Lucene.Document.Document d in DummyArrays.AsList(doc, doc, doc, doc))
        {
            w.AddDocument(d);
        }

        w.Flush();
        foreach (Org.Apache.Lucene.Document.Document d in DummyArrays.AsList(doc, doc, doc, doc, doc, doc))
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
                new FieldDoc(4, Float.NaN, new object[] { 2L })
            }

            )
            {
                TopFieldCollector collector = new TopFieldCollectorManager(sort, 2, after, totalHitsThreshold).NewCollector();
                Score scorer = new Score();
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
                    ExpectThrows(typeof(CollectionTerminatedException), (() => leafCollector2.Collect(1)));
                    TopDocs topDocs = collector.TopDocs();
                    AssertEquals(new TotalHits(3, TotalHits.Relation.GREATER_THAN_OR_EQUAL_TO), topDocs.totalHits);
                    continue;
                }
                else
                {
                    leafCollector2.Collect(1);
                }

                scorer.score = 4;
                if (totalHitsThreshold == 3)
                {
                    ExpectThrows(typeof(CollectionTerminatedException), (() => leafCollector2.Collect(1)));
                    TopDocs topDocs = collector.TopDocs();
                    AssertEquals(new TotalHits(4, TotalHits.Relation.GREATER_THAN_OR_EQUAL_TO), topDocs.totalHits);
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

    private class Score : Scorable
    {
        internal float score;
        internal float minCompetitiveScore = null;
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
        Sort sort = new Sort(FIELD_SCORE, new SortField("foo", SortField.Type.LONG));
        TopFieldCollector collector = new TopFieldCollectorManager(sort, 2, 2).NewCollector();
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
        AssertEquals(2F, scorer.minCompetitiveScore, 0F);
        scorer.score = 0.5F;
        // Make sure we do not call setMinCompetitiveScore for non-competitive hits
        scorer.minCompetitiveScore = Float.NaN;
        leafCollector.Collect(3);
        AssertTrue(Float.IsNaN(scorer.minCompetitiveScore));
        scorer.score = 4;
        leafCollector.Collect(4);
        AssertEquals(3F, scorer.minCompetitiveScore, 0F);
        // Make sure the min score is set on scorers on new segments
        scorer = new Score();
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
            Sort sort = new Sort(FIELD_SCORE, new SortField("foo", SortField.Type.LONG));
            TopFieldCollector collector = new TopFieldCollectorManager(sort, 2, totalHitsThreshold).NewCollector();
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
            TopDocsCollector<Entry> tdc = new TopFieldCollectorManager(sort[i], 10, null, int.MaxValue, false).NewCollector();
            TopDocs td = tdc.TopDocs();
            AssertEquals(0, td.totalHits.Value());
        }
    }

    public virtual void TestComputeScoresOnlyOnce()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir);
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        StringField text = new StringField("text", "foo", Store.NO);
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
            searcher.Search(query, new AnonymousCollectorManager());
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
            if (lastComputedDoc == currentDoc)
            {
                throw new InvalidOperationException("Score computed twice on " + currentDoc);
            }

            lastComputedDoc = currentDoc;
            return scorer.Score();
        }

        private readonly Org.Apache.Lucene.Search.Scorable scorer;
        private readonly Scorable scorer;
        public AnonymousFilterScorable(Org.Apache.Lucene.Search.Scorable scorer, Scorable scorer) : base(scorer)
        {
            this.scorer = scorer;
            this.scorer = scorer;
        }
    }

    private sealed class AnonymousFilterLeafCollector : FilterLeafCollector
    {
        internal int currentDoc = -1;
        public override void Collect(int doc)
        {
            currentDoc = doc;
            base.Collect(doc);
        }

        public override void SetScorer(Scorable scorer)
        {
            Scorable s = new AnonymousFilterScorable(scorer, scorer);
            base.SetScorer(s);
        }
    }

    private sealed class AnonymousCollector : Collector
    {
        public LeafCollector GetLeafCollector(LeafReaderContext context)
        {
            LeafCollector @in = topCollector.GetLeafCollector(context);
            return new AnonymousFilterLeafCollector(@in);
        }

        public ScoreMode ScoreMode()
        {
            return ScoreMode.COMPLETE;
        }
    }

    private sealed class AnonymousCollectorManager : CollectorManager
    {
        internal TopFieldCollectorManager topFieldCollectorManager = new TopFieldCollectorManager(sort, TestUtil.NextInt(Random(), 1, 2), int.MaxValue);
        public Collector NewCollector()
        {
            TopFieldCollector topCollector = topFieldCollectorManager.NewCollector();
            return new AnonymousCollector();
        }

        public DummyVoid Reduce(Collection<Collector> collectors)
        {
            return null;
        }
    }

    public virtual void TestPopulateScores()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir);
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        TextField field = new TextField("f", "foo bar", Store.NO);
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
                DummyArrays.Sort(sortedByDoc, Comparator.ComparingInt(((sd) => sd.doc)));
                Sort sort = new Sort(new SortField("sort", SortField.Type.LONG, reverse));
                ScoreDoc[] sortedByField = searcher.Search(query, 10, sort).scoreDocs;
                ScoreDoc[] sortedByFieldClone = sortedByField.Clone();
                TopFieldCollector.PopulateScores(sortedByFieldClone, searcher, query);
                for (int i = 0; i < sortedByFieldClone.Length; ++i)
                {
                    AssertEquals(sortedByFieldClone[i].doc, sortedByField[i].doc);
                    AssertSame(((FieldDoc)(sortedByFieldClone[i])).fields, ((FieldDoc)(sortedByField[i])).fields);
                    AssertEquals(sortedByFieldClone[i].score, sortedByDoc[Arrays.BinarySearch(sortedByDoc, sortedByFieldClone[i], Comparator.ComparingInt(((sd) => sd.doc)))].score, 0F);
                }
            }
        }

        reader.Dispose();
        dir.Dispose();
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
        Sort sort = new Sort(SortField.FIELD_SCORE, SortField.FIELD_DOC);
        CollectorManager<TopFieldCollector, TopFieldDocs> manager = new TopFieldCollectorManager(sort, 2, 0);
        TopFieldCollector collector = manager.NewCollector();
        TopFieldCollector collector2 = manager.NewCollector();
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
        AssertEquals(2F, scorer.minCompetitiveScore, 0F);
        AssertNull(scorer2.minCompetitiveScore);
        scorer2.score = 9;
        leafCollector2.Collect(1);
        AssertEquals(6F, minValueChecker.Get().Score(), 0F);
        AssertEquals(2F, scorer.minCompetitiveScore, 0F);
        AssertEquals(6F, scorer2.minCompetitiveScore, 0F);
        scorer2.score = 7;
        leafCollector2.Collect(2);
        AssertEquals(7F, minValueChecker.Get().Score(), 0F);
        AssertEquals(2F, scorer.minCompetitiveScore, 0F);
        AssertEquals(7F, scorer2.minCompetitiveScore, 0F);
        scorer2.score = 1;
        leafCollector2.Collect(3);
        AssertEquals(7F, minValueChecker.Get().Score(), 0F);
        AssertEquals(2F, scorer.minCompetitiveScore, 0F);
        AssertEquals(7F, scorer2.minCompetitiveScore, 0F);
        scorer.score = 10;
        leafCollector.Collect(2);
        AssertEquals(7F, minValueChecker.Get().Score(), 0F);
        AssertEquals(7F, scorer.minCompetitiveScore, 0F);
        AssertEquals(7F, scorer2.minCompetitiveScore, 0F);
        scorer.score = 11;
        leafCollector.Collect(3);
        AssertEquals(10F, minValueChecker.Get().Score(), 0F);
        AssertEquals(10F, scorer.minCompetitiveScore, 0F);
        AssertEquals(7F, scorer2.minCompetitiveScore, 0F);
        TopFieldCollector collector3 = manager.NewCollector();
        LeafCollector leafCollector3 = collector3.GetLeafCollector(reader.Leaves()[2]);
        Score scorer3 = new Score();
        leafCollector3.SetScorer(scorer3);
        AssertEquals(10F, scorer3.minCompetitiveScore, 0F);
        scorer3.score = 1F;
        leafCollector3.Collect(0);
        AssertEquals(10F, minValueChecker.Get().Score(), 0F);
        AssertEquals(10F, scorer3.minCompetitiveScore, 0F);
        scorer.score = 11;
        leafCollector.Collect(4);
        AssertEquals(11F, minValueChecker.Get().Score(), 0F);
        AssertEquals(11F, scorer.minCompetitiveScore, 0F);
        AssertEquals(7F, scorer2.minCompetitiveScore, 0F);
        AssertEquals(10F, scorer3.minCompetitiveScore, 0F);
        scorer3.score = 2F;
        leafCollector3.Collect(1);
        AssertEquals(11F, minValueChecker.Get().Score(), 0F);
        AssertEquals(11F, scorer.minCompetitiveScore, 0F);
        AssertEquals(7F, scorer2.minCompetitiveScore, 0F);
        AssertEquals(11F, scorer3.minCompetitiveScore, 0F);
        TopFieldDocs topDocs = manager.Reduce(Arrays.AsList(collector, collector2, collector3));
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
            Sort sort = new Sort(new SortField[] { SortField.FIELD_SCORE, SortField.FIELD_DOC });
            TopDocs tdc = DoConcurrentSearchWithThreshold(5, 0, query, sort, indexReader);
            TopDocs tdc2 = DoSearchWithThreshold(5, 0, query, sort, indexReader);
            AssertTrue(tdc.totalHits.Value() > 0);
            AssertTrue(tdc2.totalHits.Value() > 0);
            CheckHits.CheckEqual(query, tdc.scoreDocs, tdc2.scoreDocs);
        }

        indexReader.Dispose();
        dir.Dispose();
    }

    public virtual void TestRelationVsTopDocsCount()
    {
        Sort sort = new Sort(SortField.FIELD_SCORE, SortField.FIELD_DOC);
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
                TopFieldCollectorManager collectorManager = new TopFieldCollectorManager(sort, 2, null, 10, true);
                TopDocs topDocs = searcher.Search(new TermQuery(new Term("f", "foo")), collectorManager);
                AssertEquals(10, topDocs.totalHits.Value());
                AssertEquals(TotalHits.Relation.EQUAL_TO, topDocs.totalHits.Relation());
                collectorManager = new TopFieldCollectorManager(sort, 2, null, 2, true);
                topDocs = searcher.Search(new TermQuery(new Term("f", "foo")), collectorManager);
                AssertTrue(10 >= topDocs.totalHits.Value());
                AssertEquals(TotalHits.Relation.GREATER_THAN_OR_EQUAL_TO, topDocs.totalHits.Relation());
                collectorManager = new TopFieldCollectorManager(sort, 10, null, 2, true);
                topDocs = searcher.Search(new TermQuery(new Term("f", "foo")), collectorManager);
                AssertEquals(10, topDocs.totalHits.Value());
                AssertEquals(TotalHits.Relation.EQUAL_TO, topDocs.totalHits.Relation());
            }
        }
    }
}