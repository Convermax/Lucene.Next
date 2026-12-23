using Lucene.Document;
using Lucene.Index;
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

namespace Lucene.Search;
public class TestMultiCollector : LuceneTestCase
{
    private class TerminateAfterCollector : FilterCollector
    {
        private int count = 0;
        private readonly int terminateAfter;
        public TerminateAfterCollector(Collector @in, int terminateAfter) : base(@in)
        {
            this.terminateAfter = terminateAfter;
        }

        public override LeafCollector GetLeafCollector(LeafReaderContext context)
        {
            if (count >= terminateAfter)
            {
                throw new CollectionTerminatedException();
            }

            LeafCollector @in = base.GetLeafCollector(context);
            return new AnonymousFilterLeafCollector(@in, this);
        }

        private sealed class AnonymousFilterLeafCollector : FilterLeafCollector
        {
            public override void Collect(int doc)
            {
                if (this.pclass.count >= this.pclass.terminateAfter)
                {
                    throw new CollectionTerminatedException();
                }

                base.Collect(doc);
                this.pclass.count++;
            }

            private readonly Lucene.Search.LeafCollector @in;
            private readonly TerminateAfterCollector pclass;
            public AnonymousFilterLeafCollector(Lucene.Search.LeafCollector @in, TerminateAfterCollector pclass) : base(@in)
            {
                this.@in = @in;
                this.pclass = pclass;
            }
        }
    }

    private class SetScorerCollector : FilterCollector
    {
        private readonly AtomicBoolean setScorerCalled;
        public SetScorerCollector(Collector @in, AtomicBoolean setScorerCalled) : base(@in)
        {
            this.setScorerCalled = setScorerCalled;
        }

        public override LeafCollector GetLeafCollector(LeafReaderContext context)
        {
            return new AnonymousFilterLeafCollector1(base.GetLeafCollector(context), this);
        }

        private sealed class AnonymousFilterLeafCollector1 : FilterLeafCollector
        {
            public override void SetScorer(Scorable scorer)
            {
                base.SetScorer(scorer);
                this.pclass.setScorerCalled.Set(true);
            }

            private readonly Lucene.Search.LeafCollector @in;
            private readonly SetScorerCollector pclass;
            public AnonymousFilterLeafCollector1(Lucene.Search.LeafCollector @in, SetScorerCollector pclass) : base(@in)
            {
                this.pclass = pclass;
            }
        }
    }

    public virtual void TestCollectionTerminatedExceptionHandling()
    {
        int iters = AtLeast(3);
        for (int iter = 0; iter < iters; ++iter)
        {
            Lucene.Store.Directory dir = NewDirectory();
            RandomIndexWriter w = new RandomIndexWriter(Random(), dir);
            int numDocs = TestUtil.NextInt(Random(), 100, 1000);
            Lucene.Document.Document doc = new Lucene.Document.Document();
            for (int i = 0; i < numDocs; ++i)
            {
                w.AddDocument(doc);
            }

            IndexReader reader = w.GetReader();
            w.Dispose();
            IndexSearcher searcher = NewSearcher(reader, true, true, false);
            Dictionary<DummyTotalHitCountCollector, int> expectedCounts = new Dictionary<DummyTotalHitCountCollector, int>();
            IList<Collector> collectors = new List<Collector>();
            int numCollectors = TestUtil.NextInt(Random(), 1, 5);
            for (int i = 0; i < numCollectors; ++i)
            {
                int terminateAfter = Random().NextInt(numDocs + 10);
                int expectedCount = terminateAfter > numDocs ? numDocs : terminateAfter;
                DummyTotalHitCountCollector collector = new DummyTotalHitCountCollector();
                expectedCounts.Put(collector, expectedCount);
                collectors.Add(new TerminateAfterCollector(collector, terminateAfter));
            }

            searcher.Search(MatchAllDocsQuery.INSTANCE, new AnonymousCollectorManager(collectors));
            foreach (KeyValuePair<DummyTotalHitCountCollector, int> expectedCount in expectedCounts.EntrySet())
            {
                AssertEquals(expectedCount.GetValue(), expectedCount.GetKey().GetTotalHits());
            }

            reader.Dispose();
            dir.Dispose();
        }
    }

    private sealed class AnonymousCollectorManager : CollectorManager<Collector, DummyVoid>
    {
        private IList<Collector> collectors;

        public AnonymousCollectorManager(IList<Collector> collectors)
        {
            this.collectors = collectors;
        }

        public Collector NewCollector()
        {
            return MultiCollector.Wrap(collectors);
        }

        public DummyVoid Reduce(ICollection<Collector> collectors)
        {
            return null;
        }
    }

    public virtual void TestSetScorerAfterCollectionTerminated()
    {
        Collector collector1 = new DummyTotalHitCountCollector();
        Collector collector2 = new DummyTotalHitCountCollector();
        AtomicBoolean setScorerCalled1 = new AtomicBoolean();
        collector1 = new SetScorerCollector(collector1, setScorerCalled1);
        AtomicBoolean setScorerCalled2 = new AtomicBoolean();
        collector2 = new SetScorerCollector(collector2, setScorerCalled2);
        collector1 = new TerminateAfterCollector(collector1, 1);
        collector2 = new TerminateAfterCollector(collector2, 2);
        Scorable scorer = new SimpleScorable();
        IList<Collector> collectors = DummyArrays.AsList(collector1, collector2);
        Collections.Shuffle(collectors, Random());
        Collector collector = MultiCollector.Wrap(collectors);
        LeafCollector leafCollector = collector.GetLeafCollector(null);
        leafCollector.SetScorer(scorer);
        AssertTrue(setScorerCalled1.Get());
        AssertTrue(setScorerCalled2.Get());
        leafCollector.Collect(0);
        leafCollector.Collect(1);
        setScorerCalled1.Set(false);
        setScorerCalled2.Set(false);
        leafCollector.SetScorer(scorer);
        AssertFalse(setScorerCalled1.Get());
        AssertTrue(setScorerCalled2.Get());
        ExpectThrows<CollectionTerminatedException>(typeof(CollectionTerminatedException), (() =>
        {
            leafCollector.Collect(1);
        }));
        setScorerCalled1.Set(false);
        setScorerCalled2.Set(false);
        leafCollector.SetScorer(scorer);
        AssertFalse(setScorerCalled1.Get());
        AssertFalse(setScorerCalled2.Get());
    }

    public virtual void TestDisablesSetMinScore()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig());
        w.AddDocument(new Lucene.Document.Document());
        IndexReader reader = DirectoryReader.Open(w);
        w.Dispose();
        Scorable scorer = new AnonymousScorable();
        Collector collector = new AnonymousSimpleCollector();
        Collector multiCollector = MultiCollector.Wrap(collector, new DummyTotalHitCountCollector());
        LeafCollector leafCollector = multiCollector.GetLeafCollector(reader.Leaves()[0]);
        leafCollector.SetScorer(scorer);
        // no exception
        leafCollector.Collect(0);
        reader.Dispose();
        dir.Dispose();
    }

    private sealed class AnonymousScorable : Scorable
    {
        public override float Score()
        {
            return 0;
        }

        public override void SetMinCompetitiveScore(float minScore)
        {
            throw new InvalidOperationException();
        }
    }

    private sealed class AnonymousSimpleCollector : SimpleCollector
    {
        private Scorable scorer;
        internal float minScore = 0;
        public override ScoreMode ScoreMode()
        {
            return Lucene.Search.ScoreMode.TOP_SCORES;
        }

        public override void SetScorer(Scorable scorer)
        {
            this.scorer = scorer;
        }

        public override void Collect(int doc)
        {
            minScore = MathUtils.NextUp(minScore);
            scorer.SetMinCompetitiveScore(minScore);
        }
    }

    public virtual void TestDisablesSetMinScoreWithEarlyTermination()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig());
        w.AddDocument(new Lucene.Document.Document());
        IndexReader reader = DirectoryReader.Open(w);
        w.Dispose();
        Scorable scorer = new AnonymousScorable1();
        Collector collector = new AnonymousSimpleCollector1();
        for (int numCol = 1; numCol < 4; numCol++)
        {
            IList<Collector> cols = new List<Collector>();
            cols.Add(collector);
            for (int col = 0; col < numCol; col++)
            {
                cols.Add(new TerminateAfterCollector(new DummyTotalHitCountCollector(), 0));
            }

            Collections.Shuffle(cols, Random());
            Collector multiCollector = MultiCollector.Wrap(cols);
            LeafCollector leafCollector = multiCollector.GetLeafCollector(reader.Leaves()[0]);
            leafCollector.SetScorer(scorer);
            // no exception
            leafCollector.Collect(0);
        }

        reader.Dispose();
        dir.Dispose();
    }

    private sealed class AnonymousScorable1 : Scorable
    {
        public override float Score()
        {
            return 0;
        }

        public override void SetMinCompetitiveScore(float minScore)
        {
            throw new InvalidOperationException();
        }
    }

    private sealed class AnonymousSimpleCollector1 : SimpleCollector
    {
        private Scorable scorer;
        internal float minScore = 0;
        public override ScoreMode ScoreMode()
        {
            return Lucene.Search.ScoreMode.TOP_SCORES;
        }

        public override void SetScorer(Scorable scorer)
        {
            this.scorer = scorer;
        }

        public override void Collect(int doc)
        {
            minScore = MathUtils.NextUp(minScore);
            scorer.SetMinCompetitiveScore(minScore);
        }
    }

    private class DummyCollector : SimpleCollector
    {
        internal bool collectCalled = false;
        internal bool setNextReaderCalled = false;
        internal bool setScorerCalled = false;
        public override void Collect(int doc)
        {
            collectCalled = true;
        }

        protected override void DoSetNextReader(LeafReaderContext context)
        {
            setNextReaderCalled = true;
        }

        public override void SetScorer(Scorable scorer)
        {
            setScorerCalled = true;
        }

        public override ScoreMode ScoreMode()
        {
            return Lucene.Search.ScoreMode.COMPLETE;
        }
    }

    public virtual void TestNullCollectors()
    {
        // Tests that the collector rejects all null collectors.
        ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            MultiCollector.Wrap(null, null);
        }));
        // Tests that the collector handles some null collectors well. If it
        // doesn't, an NPE would be thrown.
        Collector c = MultiCollector.Wrap(new DummyCollector(), null, new DummyCollector());
        AssertTrue(c is MultiCollector);
        LeafCollector ac = c.GetLeafCollector(null);
        ac.Collect(1);
        c.GetLeafCollector(null);
        c.GetLeafCollector(null).SetScorer(new SimpleScorable());
    }

    public virtual void TestSingleCollector()
    {
        // Tests that if a single Collector is input, it is returned (and not MultiCollector).
        DummyCollector dc = new DummyCollector();
        AssertSame(dc, MultiCollector.Wrap(dc));
        AssertSame(dc, MultiCollector.Wrap(dc, null));
    }

    public virtual void TestCollector()
    {
        // Tests that the collector delegates calls to input collectors properly.
        // Tests that the collector handles some null collectors well. If it
        // doesn't, an NPE would be thrown.
        DummyCollector[] dcs = new DummyCollector[]
        {
            new DummyCollector(),
            new DummyCollector()
        };
        Collector c = MultiCollector.Wrap(dcs);
        LeafCollector ac = c.GetLeafCollector(null);
        ac.Collect(1);
        ac = c.GetLeafCollector(null);
        ac.SetScorer(new SimpleScorable());
        foreach (DummyCollector dc in dcs)
        {
            AssertTrue(dc.collectCalled);
            AssertTrue(dc.setNextReaderCalled);
            AssertTrue(dc.setScorerCalled);
        }
    }

    private static Collector Collector(ScoreMode scoreMode, Type expectedScorer)
    {
        return new AnonymousCollector(scoreMode, expectedScorer);
    }

    private sealed class AnonymousLeafCollector : LeafCollector
    {
        private Type expectedScorer;

        public AnonymousLeafCollector(Type expectedScorer)
        {
            this.expectedScorer = expectedScorer;
        }

        public void SetScorer(Scorable scorer)
        {
            while (expectedScorer.Equals(scorer.GetType()) == false && scorer is FilterScorable)
            {
                scorer = ((FilterScorable)(scorer)).@in;
            }

            AssertEquals(expectedScorer, scorer.GetType());
        }

        public void Collect(int doc)
        {
        }
    }

    private sealed class AnonymousCollector : Collector
    {
        private ScoreMode scoreMode;
        private Type expectedScorer;

        public AnonymousCollector(ScoreMode scoreMode, Type expectedScorer)
        {
            this.scoreMode = scoreMode;
            this.expectedScorer = expectedScorer;
        }

        public LeafCollector GetLeafCollector(LeafReaderContext context)
        {
            return new AnonymousLeafCollector(expectedScorer);
        }

        public ScoreMode ScoreMode()
        {
            return scoreMode;
        }
    }

    public virtual void TestCacheScoresIfNecessary()
    {
        Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter iw = new RandomIndexWriter(Random(), dir);
        iw.AddDocument(new Lucene.Document.Document());
        iw.Commit();
        Lucene.Index.DirectoryReader reader = iw.GetReader();
        iw.Dispose();
        LeafReaderContext ctx = reader.Leaves()[0];
        if (TEST_ASSERTS_ENABLED)
        {
            ExpectThrows(typeof(Xunit.Sdk.XunitException), (() =>
            {
                Collector(ScoreMode.COMPLETE_NO_SCORES, typeof(ScoreCachingWrappingScorer)).GetLeafCollector(ctx).SetScorer(new SimpleScorable());
            }));
        }

        // no collector needs scores => no caching
        Collector c1 = Collector(ScoreMode.COMPLETE_NO_SCORES, typeof(SimpleScorable));
        Collector c2 = Collector(ScoreMode.COMPLETE_NO_SCORES, typeof(SimpleScorable));
        MultiCollector.Wrap(c1, c2).GetLeafCollector(ctx).SetScorer(new SimpleScorable());
        // only one collector needs scores => no caching
        c1 = Collector(ScoreMode.COMPLETE, typeof(SimpleScorable));
        c2 = Collector(ScoreMode.COMPLETE_NO_SCORES, typeof(SimpleScorable));
        MultiCollector.Wrap(c1, c2).GetLeafCollector(ctx).SetScorer(new SimpleScorable());
        // several collectors need scores => caching
        c1 = Collector(ScoreMode.COMPLETE, typeof(ScoreCachingWrappingScorer));
        c2 = Collector(ScoreMode.COMPLETE, typeof(ScoreCachingWrappingScorer));
        MultiCollector.Wrap(c1, c2).GetLeafCollector(ctx).SetScorer(new SimpleScorable());
        reader.Dispose();
        dir.Dispose();
    }

    public virtual void TestScorerWrappingForTopScores()
    {
        Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter iw = new RandomIndexWriter(Random(), dir);
        iw.AddDocument(new Lucene.Document.Document());
        Lucene.Index.DirectoryReader reader = iw.GetReader();
        iw.Dispose();
        LeafReaderContext ctx = reader.Leaves()[0];
        Collector c1 = Collector(ScoreMode.TOP_SCORES, typeof(MultiCollector.MinCompetitiveScoreAwareScorable));
        Collector c2 = Collector(ScoreMode.TOP_SCORES, typeof(MultiCollector.MinCompetitiveScoreAwareScorable));
        MultiCollector.Wrap(c1, c2).GetLeafCollector(ctx).SetScorer(new SimpleScorable());
        c1 = Collector(ScoreMode.TOP_SCORES, typeof(ScoreCachingWrappingScorer));
        c2 = Collector(ScoreMode.COMPLETE, typeof(ScoreCachingWrappingScorer));
        MultiCollector.Wrap(c1, c2).GetLeafCollector(ctx).SetScorer(new SimpleScorable());
        reader.Dispose();
        dir.Dispose();
    }

    public virtual void TestMinCompetitiveScore()
    {
        float[] currentMinScores = new float[3];
        float[] minCompetitiveScore = new float[1];
        Scorable scorer = new AnonymousScorable2(minCompetitiveScore);
        Scorable s0 = new MultiCollector.MinCompetitiveScoreAwareScorable(scorer, 0, currentMinScores);
        Scorable s1 = new MultiCollector.MinCompetitiveScoreAwareScorable(scorer, 1, currentMinScores);
        Scorable s2 = new MultiCollector.MinCompetitiveScoreAwareScorable(scorer, 2, currentMinScores);
        AssertEquals(0F, minCompetitiveScore[0], 0);
        s0.SetMinCompetitiveScore(0.5F);
        AssertEquals(0F, minCompetitiveScore[0], 0);
        s1.SetMinCompetitiveScore(0.8F);
        AssertEquals(0F, minCompetitiveScore[0], 0);
        s2.SetMinCompetitiveScore(0.3F);
        AssertEquals(0.3F, minCompetitiveScore[0], 0);
        s2.SetMinCompetitiveScore(0.1F);
        AssertEquals(0.3F, minCompetitiveScore[0], 0);
        s1.SetMinCompetitiveScore(float.MaxValue);
        AssertEquals(0.3F, minCompetitiveScore[0], 0);
        s2.SetMinCompetitiveScore(float.MaxValue);
        AssertEquals(0.5F, minCompetitiveScore[0], 0);
        s0.SetMinCompetitiveScore(float.MaxValue);
        AssertEquals(float.MaxValue, minCompetitiveScore[0], 0);
    }

    private sealed class AnonymousScorable2 : Scorable
    {
        public override float Score()
        {
            return 0;
        }

        public override void SetMinCompetitiveScore(float minScore)
        {
            minCompetitiveScore[0] = minScore;
        }

        private readonly float[] minCompetitiveScore;
        public AnonymousScorable2(float[] minCompetitiveScore)
        {
            this.minCompetitiveScore = minCompetitiveScore;
        }
    }

    public virtual void TestCollectionTermination()
    {
        Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter iw = new RandomIndexWriter(Random(), dir);
        iw.AddDocument(new Lucene.Document.Document());
        Lucene.Index.DirectoryReader reader = iw.GetReader();
        iw.Dispose();
        LeafReaderContext ctx = reader.Leaves()[0];
        DummyCollector c1 = new TerminatingDummyCollector(1, ScoreMode.COMPLETE);
        DummyCollector c2 = new TerminatingDummyCollector(2, ScoreMode.COMPLETE);
        Collector mc = MultiCollector.Wrap(c1, c2);
        LeafCollector lc = mc.GetLeafCollector(ctx);
        lc.SetScorer(new SimpleScorable());
        // OK
        lc.Collect(0);
        AssertTrue("c1's collect should be called", c1.collectCalled);
        AssertTrue("c2's collect should be called", c2.collectCalled);
        c1.collectCalled = false;
        c2.collectCalled = false;
        // OK, but c1 should terminate
        lc.Collect(1);
        AssertFalse("c1 should be removed already", c1.collectCalled);
        AssertTrue("c2's collect should be called", c2.collectCalled);
        c2.collectCalled = false;
        ExpectThrows<CollectionTerminatedException>(typeof(CollectionTerminatedException), (() =>
        {
            lc.Collect(2);
        }));
        AssertFalse("c1 should be removed already", c1.collectCalled);
        AssertFalse("c2 should be removed already", c2.collectCalled);
        reader.Dispose();
        dir.Dispose();
    }

    public virtual void TestSetScorerOnCollectionTerminationSkipNonCompetitive()
    {
        DoTestSetScorerOnCollectionTermination(true);
    }

    public virtual void TestSetScorerOnCollectionTerminationSkipNoSkips()
    {
        DoTestSetScorerOnCollectionTermination(false);
    }

    private void DoTestSetScorerOnCollectionTermination(bool allowSkipNonCompetitive)
    {
        Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter iw = new RandomIndexWriter(Random(), dir);
        iw.AddDocument(new Lucene.Document.Document());
        Lucene.Index.DirectoryReader reader = iw.GetReader();
        iw.Dispose();
        LeafReaderContext ctx = reader.Leaves()[0];
        DummyCollector c1 = new TerminatingDummyCollector(1, allowSkipNonCompetitive ? ScoreMode.TOP_SCORES : ScoreMode.COMPLETE);
        DummyCollector c2 = new TerminatingDummyCollector(2, allowSkipNonCompetitive ? ScoreMode.TOP_SCORES : ScoreMode.COMPLETE);
        Collector mc = MultiCollector.Wrap(c1, c2);
        LeafCollector lc = mc.GetLeafCollector(ctx);
        AssertFalse(c1.setScorerCalled);
        AssertFalse(c2.setScorerCalled);
        lc.SetScorer(new SimpleScorable());
        AssertTrue(c1.setScorerCalled);
        AssertTrue(c2.setScorerCalled);
        c1.setScorerCalled = false;
        c2.setScorerCalled = false;
        // OK
        lc.Collect(0);
        lc.SetScorer(new SimpleScorable());
        AssertTrue(c1.setScorerCalled);
        AssertTrue(c2.setScorerCalled);
        c1.setScorerCalled = false;
        c2.setScorerCalled = false;
        // OK, but c1 should terminate
        lc.Collect(1);
        lc.SetScorer(new SimpleScorable());
        AssertFalse(c1.setScorerCalled);
        AssertTrue(c2.setScorerCalled);
        c2.setScorerCalled = false;
        ExpectThrows<CollectionTerminatedException>(typeof(CollectionTerminatedException), (() =>
        {
            lc.Collect(2);
        }));
        lc.SetScorer(new SimpleScorable());
        AssertFalse(c1.setScorerCalled);
        AssertFalse(c2.setScorerCalled);
        reader.Dispose();
        dir.Dispose();
    }

    public virtual void TestMergeScoreModes()
    {
        foreach (ScoreMode sm1 in Enum.GetValues<ScoreMode>())
        {
            foreach (ScoreMode sm2 in Enum.GetValues<ScoreMode>())
            {
                Collector c1 = new TerminatingDummyCollector(0, sm1);
                Collector c2 = new TerminatingDummyCollector(0, sm2);
                Collector c = MultiCollector.Wrap(c1, c2);
                if (sm1 == sm2)
                {
                    AssertEquals(sm1, c.ScoreMode());
                }
                else if (sm1.NeedsScores() || sm2.NeedsScores())
                {
                    AssertEquals(ScoreMode.COMPLETE, c.ScoreMode());
                }
                else
                {
                    AssertEquals(ScoreMode.COMPLETE_NO_SCORES, c.ScoreMode());
                }
            }
        }
    }

    public virtual void TestCollectDocIdStream()
    {
        Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter iw = new RandomIndexWriter(Random(), dir);
        iw.AddDocument(new Lucene.Document.Document());
        DirectoryReader reader = iw.GetReader();
        iw.Dispose();
        LeafReaderContext ctx = reader.Leaves()[0];

        IList<DocIdStreamRecordingCollector> collectors = new List<DocIdStreamRecordingCollector>();
        for (int i = TestUtil.NextInt(Random(), 2, 5); i > 0; --i)
        {
            collectors.Add(new DocIdStreamRecordingCollector(Random().NextBoolean(), int.MaxValue));
        }

        LeafCollector lc = MultiCollector.Wrap(collectors).GetLeafCollector(ctx);

        FixedBitSet window1 = RandomWindow();
        FixedBitSet window2 = RandomWindow();
        int base2 = window1.Length();
        lc.Collect(new BitSetDocIdStream(window1, 0));
        lc.Collect(new BitSetDocIdStream(window2, base2));
        lc.Finish();

        IList<int> expected = new List<int>();
        expected.AddAll(Docs(window1, 0));
        expected.AddAll(Docs(window2, base2));
        foreach (DocIdStreamRecordingCollector collector in collectors)
        {
            // Every collector got the DocIdStreams, rather than doc IDs one by one
            AssertEquals(2, collector.streamCalls);
            AssertEquals(0, collector.docCalls);
            AssertEquals(expected, collector.docs);
        }

        reader.Dispose();
        dir.Dispose();
    }

    public virtual void TestCollectDocIdStreamWithoutForkSupport()
    {
        Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter iw = new RandomIndexWriter(Random(), dir);
        iw.AddDocument(new Lucene.Document.Document());
        DirectoryReader reader = iw.GetReader();
        iw.Dispose();
        LeafReaderContext ctx = reader.Leaves()[0];

        IList<DocIdStreamRecordingCollector> collectors = new List<DocIdStreamRecordingCollector>();
        IList<string> events = new List<string>();
        for (int i = TestUtil.NextInt(Random(), 2, 5); i > 0; --i)
        {
            DocIdStreamRecordingCollector collector = new DocIdStreamRecordingCollector(Random().NextBoolean(), int.MaxValue);
            collector.name = "c" + collectors.Count;
            collector.events = events;
            collectors.Add(collector);
        }

        LeafCollector lc = MultiCollector.Wrap(collectors).GetLeafCollector(ctx);

        FixedBitSet window = RandomWindow();
        DocIdStream stream = NotForkable(new BitSetDocIdStream(window, 0));
        AssertNull(stream.Fork());
        lc.Collect(stream);

        IList<int> expected = Docs(window, 0);
        IList<string> expectedEvents = new List<string>();
        foreach (int doc in expected)
        {
            foreach (DocIdStreamRecordingCollector collector in collectors)
            {
                expectedEvents.Add(collector.name + ":" + doc);
            }
        }

        foreach (DocIdStreamRecordingCollector collector in collectors)
        {
            // Falls back to collecting doc by doc
            AssertEquals(0, collector.streamCalls);
            AssertEquals(expected.Count, collector.docCalls);
            AssertEquals(expected, collector.docs);
        }
        // Each doc is passed to all collectors before moving on to the next doc, like before forking
        // was supported
        AssertEquals(expectedEvents, events);

        reader.Dispose();
        dir.Dispose();
    }

    public virtual void TestCollectDocIdStreamCollectionTermination()
    {
        Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter iw = new RandomIndexWriter(Random(), dir);
        iw.AddDocument(new Lucene.Document.Document());
        DirectoryReader reader = iw.GetReader();
        iw.Dispose();
        LeafReaderContext ctx = reader.Leaves()[0];

        FixedBitSet window1 = RandomWindow();
        FixedBitSet window2 = RandomWindow();
        int base2 = window1.Length();
        IList<int> docs1 = Docs(window1, 0);
        IList<int> docs2 = Docs(window2, base2);

        // c1 terminates on the first window, c2 on the second one
        int terminateAfter1 = Random().NextInt(docs1.Count);
        int terminateAfter2 = docs1.Count + Random().NextInt(docs2.Count);
        DocIdStreamRecordingCollector c1 = new DocIdStreamRecordingCollector(Random().NextBoolean(), terminateAfter1);
        DocIdStreamRecordingCollector c2 = new DocIdStreamRecordingCollector(Random().NextBoolean(), terminateAfter2);
        LeafCollector lc = MultiCollector.Wrap(c1, c2).GetLeafCollector(ctx);

        lc.Collect(new BitSetDocIdStream(window1, 0));
        AssertTrue(c1.finishCalled);
        AssertFalse(c2.finishCalled);
        AssertEquals(docs1.SubList(0, terminateAfter1), c1.docs);
        AssertEquals(docs1, c2.docs);

        ExpectThrows<CollectionTerminatedException>(typeof(CollectionTerminatedException), () => lc.Collect(new BitSetDocIdStream(window2, base2)));
        AssertEquals(1, c1.streamCalls);
        AssertTrue(c2.finishCalled);
        IList<int> expected2 = new List<int>(docs1);
        expected2.AddAll(docs2);
        AssertEquals(expected2.SubList(0, terminateAfter2), c2.docs);

        reader.Dispose();
        dir.Dispose();
    }

    public virtual void TestCollectDocIdStreamWithoutForkSupportCollectionTermination()
    {
        Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter iw = new RandomIndexWriter(Random(), dir);
        iw.AddDocument(new Lucene.Document.Document());
        DirectoryReader reader = iw.GetReader();
        iw.Dispose();
        LeafReaderContext ctx = reader.Leaves()[0];

        FixedBitSet window = RandomWindow();
        IList<int> docs = Docs(window, 0);

        // c1 terminates within the window, c2 doesn't: the stream is fully collected into c2
        int terminateAfter = Random().NextInt(docs.Count);
        DocIdStreamRecordingCollector c1 = new DocIdStreamRecordingCollector(Random().NextBoolean(), terminateAfter);
        DocIdStreamRecordingCollector c2 = new DocIdStreamRecordingCollector(Random().NextBoolean(), int.MaxValue);
        LeafCollector lc1 = MultiCollector.Wrap(c1, c2).GetLeafCollector(ctx);
        lc1.Collect(NotForkable(new BitSetDocIdStream(window, 0)));
        AssertTrue(c1.finishCalled);
        AssertFalse(c2.finishCalled);
        AssertEquals(docs.SubList(0, terminateAfter), c1.docs);
        AssertEquals(docs, c2.docs);
        AssertEquals(0, c1.streamCalls);
        AssertEquals(0, c2.streamCalls);

        // Both collectors terminate within the window: the exception propagates so that the caller
        // stops collecting this leaf
        int terminateAfter3 = Random().NextInt(docs.Count);
        int terminateAfter4 = Random().NextInt(docs.Count);
        DocIdStreamRecordingCollector c3 = new DocIdStreamRecordingCollector(Random().NextBoolean(), terminateAfter3);
        DocIdStreamRecordingCollector c4 = new DocIdStreamRecordingCollector(Random().NextBoolean(), terminateAfter4);
        LeafCollector lc2 = MultiCollector.Wrap(c3, c4).GetLeafCollector(ctx);
        ExpectThrows<CollectionTerminatedException>(typeof(CollectionTerminatedException), () => lc2.Collect(NotForkable(new BitSetDocIdStream(window, 0))));
        AssertTrue(c3.finishCalled);
        AssertTrue(c4.finishCalled);
        AssertEquals(docs.SubList(0, terminateAfter3), c3.docs);
        AssertEquals(docs.SubList(0, terminateAfter4), c4.docs);

        reader.Dispose();
        dir.Dispose();
    }

    /// <summary>
    /// Wrap the given stream so that it doesn't support forking.
    /// </summary>
    private static DocIdStream NotForkable(DocIdStream @in)
    {
        return new AnonymousDocIdStream(@in);
    }

    private sealed class AnonymousDocIdStream(DocIdStream @in) : DocIdStream
    {
        public override void ForEach(int upTo, IOIntConsumer consumer)
        {
            @in.ForEach(upTo, consumer);
        }

        public override int Count(int upTo)
        {
            return @in.Count(upTo);
        }

        public override int IntoArray(int upTo, int[] array)
        {
            return @in.IntoArray(upTo, array);
        }

        public override bool MayHaveRemaining()
        {
            return @in.MayHaveRemaining();
        }
    }

    public virtual void TestCollectDocIdStreamRandomQueries()
    {
        Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir);
        int numDocs = AtLeast(5000);
        for (int i = 0; i < numDocs; ++i)
        {
            Lucene.Document.Document doc = new Lucene.Document.Document();
            if (Random().NextBoolean())
            {
                doc.Add(new StringField("f", "a", Field.Store.NO));
            }

            if (Random().NextInt(3) == 0)
            {
                doc.Add(new StringField("g", "b", Field.Store.NO));
            }

            w.AddDocument(doc);
        }

        IndexReader reader = w.GetReader();
        w.Dispose();
        IndexSearcher searcher = NewSearcher(reader);

        Query a = new TermQuery(new Term("f", "a"));
        Query b = new TermQuery(new Term("g", "b"));
        Query[] queries = new Query[] { a, new ConstantScoreQuery(b), new BooleanQuery.Builder().Add(a, BooleanClause.Occur.SHOULD).Add(b, BooleanClause.Occur.SHOULD).Build(), new BooleanQuery.Builder().Add(a, BooleanClause.Occur.FILTER).Add(b, BooleanClause.Occur.FILTER).Build(), MatchAllDocsQuery.INSTANCE };
        foreach (Query query in queries)
        {
            IList<int> expected = CollectDocs(searcher, query, 1)[0];
            foreach (IList<int> actual in CollectDocs(searcher, query, TestUtil.NextInt(Random(), 2, 4)))
            {
                AssertEquals(query.ToString(), expected, actual);
            }
        }

        reader.Dispose();
        dir.Dispose();
    }

    /// <summary>
    /// Collect matches of {@code query} into {@code numCollectors} collectors.
    /// </summary>
    private static IList<IList<int>> CollectDocs(IndexSearcher searcher, Query query, int numCollectors)
    {
        IList<IList<DocIdStreamRecordingCollector>> collectorsPerSlice = new List<IList<DocIdStreamRecordingCollector>>();
        searcher.Search(query, new AnonymousCollectorManager1(numCollectors, collectorsPerSlice));
        IList<IList<int>> docs = new List<IList<int>>();
        for (int i = 0; i < numCollectors; ++i)
        {
            IList<int> collectorDocs = new List<int>();
            foreach (IList<DocIdStreamRecordingCollector> collectors in collectorsPerSlice)
            {
                collectorDocs.AddAll(collectors[i].docs);
            }

            Collections.Sort(collectorDocs);
            docs.Add(collectorDocs);
        }

        return docs;
    }

    private sealed class AnonymousCollectorManager1(int numCollectors, IList<IList<DocIdStreamRecordingCollector>> collectorsPerSlice) : CollectorManager<Collector, DummyVoid>
    {
        public Collector NewCollector()
        {
            IList<DocIdStreamRecordingCollector> collectors = new List<DocIdStreamRecordingCollector>();
            for (int i = 0; i < numCollectors; ++i)
            {
                collectors.Add(new DocIdStreamRecordingCollector(Random().NextBoolean(), int.MaxValue));
            }

            collectorsPerSlice.Add(collectors);
            return MultiCollector.Wrap(collectors);
        }

        public DummyVoid Reduce(ICollection<Collector> collectors)
        {
            return null;
        }
    }

    /// <summary>
    /// Return a random window of matches, with at least one match.
    /// </summary>
    private static FixedBitSet RandomWindow()
    {
        FixedBitSet window = new FixedBitSet(TestUtil.NextInt(Random(), 1, 300));
        for (int i = 0; i < window.Length(); ++i)
        {
            if (Random().NextBoolean())
            {
                window.Set(i);
            }
        }

        window.Set(Random().NextInt(window.Length()));
        return window;
    }

    private static IList<int> Docs(FixedBitSet window, int @base)
    {
        IList<int> docs = new List<int>();
        for (int i = 0; i < window.Length(); ++i)
        {
            if (window.Get(i))
            {
                docs.Add(@base + i);
            }
        }

        return docs;
    }

    /// <summary>
    /// Records collected doc IDs, and whether they were collected one by one or through a {@link
    /// DocIdStream}. Throws a {@link CollectionTerminatedException} after {@code terminateAfter} docs.
    /// </summary>
    private class DocIdStreamRecordingCollector : SimpleCollector, LeafCollector
    {
        internal readonly IList<int> docs = new List<int>();
        private readonly bool useIntoArray;
        private readonly int terminateAfter;
        private int docBase;
        internal int streamCalls;
        internal int docCalls;
        internal bool finishCalled;
        // Optional log of "name:doc" events, which can be shared across collectors
        internal string name;
        internal IList<string> events;

        internal DocIdStreamRecordingCollector(bool useIntoArray, int terminateAfter)
        {
            this.useIntoArray = useIntoArray;
            this.terminateAfter = terminateAfter;
        }

        protected override void DoSetNextReader(LeafReaderContext context)
        {
            docBase = context.docBase;
        }

        public override void Collect(int doc)
        {
            docCalls++;
            Record(doc);
        }

        public void Collect(DocIdStream stream)
        {
            streamCalls++;
            if (useIntoArray)
            {
                int[] buffer = new int[7];
                for (int count = stream.IntoArray(buffer); count != 0; count = stream.IntoArray(buffer))
                {
                    for (int i = 0; i < count; ++i)
                    {
                        Record(buffer[i]);
                    }
                }
            }
            else
            {
                stream.ForEach(this.Record);
            }
        }

        private void Record(int doc)
        {
            if (docs.Count >= terminateAfter)
            {
                throw new CollectionTerminatedException();
            }

            docs.Add(docBase + doc);
            if (events != null)
            {
                events.Add(name + ":" + (docBase + doc));
            }
        }

        public void Finish()
        {
            finishCalled = true;
        }

        public override ScoreMode ScoreMode()
        {
            return Lucene.Search.ScoreMode.COMPLETE_NO_SCORES;
        }
    }

    private class TerminatingDummyCollector : DummyCollector
    {
        private readonly int terminateOnDoc;
        private readonly ScoreMode scoreMode;
        public TerminatingDummyCollector(int terminateOnDoc, ScoreMode scoreMode) : base()
        {
            this.terminateOnDoc = terminateOnDoc;
            this.scoreMode = scoreMode;
        }

        public override void Collect(int doc)
        {
            if (doc == terminateOnDoc)
            {
                throw new CollectionTerminatedException();
            }

            base.Collect(doc);
        }

        public override ScoreMode ScoreMode()
        {
            return scoreMode;
        }
    }
}