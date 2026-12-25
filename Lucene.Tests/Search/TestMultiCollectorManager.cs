using Lucene.Documents;
using Lucene.Index;
using Lucene.Tests.Index;
using Lucene.Tests.Util;

namespace Lucene.Search;

public class TestMultiCollectorManager : LuceneTestCase
{
    public virtual void TestCollection()
    {
        Directory dir = NewDirectory();
        DirectoryReader reader = Reader(dir);
        LeafReaderContext ctx = reader.Leaves()[0];
        // Setup two collector managers, one that will only collect even doc ids and one that
        // only collects odd. Create some random doc ids and keep track of the ones that we
        // expect each collector manager to collect:
        Predicate<int> evenPredicate = (val) => val % 2 == 0;
        Predicate<int> oddPredicate = (val) => val % 2 == 1;
        SimpleCollectorManager cm1 = new SimpleCollectorManager(evenPredicate);
        SimpleCollectorManager cm2 = new SimpleCollectorManager(oddPredicate);
        for (int iter = 0; iter < 100; iter++)
        {
            int docs = RandomNumbers.RandomIntBetween(Random(), 1000, 10000);
            SortedSet<int> expected = GenerateDocIds(docs, Random());
            IList<int> expectedEven = expected.Stream().Filter(evenPredicate).ToList();
            IList<int> expectedOdd = expected.Stream().Filter(oddPredicate).ToList();
            // Test only wrapping one of the collector managers:
            MultiCollectorManager mcm = new MultiCollectorManager(cm1);
            object[] results = (object[])CollectAll(ctx, expected, mcm);
            AssertEquals(1, results.Length);
            IList<int> intResults = (IList<int>)results[0];
            AssertArrayEquals(expectedEven.ToArray(), intResults.ToArray());
            // Test wrapping both collector managers:
            mcm = new MultiCollectorManager(cm1, cm2);
            results = (object[])CollectAll(ctx, expected, mcm);
            AssertEquals(2, results.Length);
            intResults = (IList<int>)results[0];
            AssertArrayEquals(expectedEven.ToArray(), intResults.ToArray());
            intResults = (IList<int>)results[1];
            AssertArrayEquals(expectedOdd.ToArray(), intResults.ToArray());
        }

        reader.Dispose();
        dir.Dispose();
    }

    public virtual void TestNullCollectorManagers()
    {
        AssertThrows(typeof(ArgumentException), () => new MultiCollectorManager(null, null));
        AssertThrows(typeof(ArgumentException), () => new MultiCollectorManager(new SimpleCollectorManager(), null));
    }

    public virtual void TestCacheScoresIfNecessary()
    {
        Directory dir = NewDirectory();
        DirectoryReader reader = Reader(dir);
        LeafReaderContext ctx = reader.Leaves()[0];
        // no collector needs scores => no caching
        ICollectorManager<ICollector, object> cm1 = CollectorManager(ScoreMode.COMPLETE_NO_SCORES, typeof(SimpleScorable));
        ICollectorManager<ICollector, object> cm2 = CollectorManager(ScoreMode.COMPLETE_NO_SCORES, typeof(SimpleScorable));
        new MultiCollectorManager(cm1, cm2).NewCollector().GetLeafCollector(ctx).SetScorer(new SimpleScorable());
        // only one collector needs scores => no caching
        cm1 = CollectorManager(ScoreMode.COMPLETE, typeof(SimpleScorable));
        cm2 = CollectorManager(ScoreMode.COMPLETE_NO_SCORES, typeof(SimpleScorable));
        new MultiCollectorManager(cm1, cm2).NewCollector().GetLeafCollector(ctx).SetScorer(new SimpleScorable());
        // several collectors need scores => caching
        cm1 = CollectorManager(ScoreMode.COMPLETE, typeof(ScoreCachingWrappingScorer));
        cm2 = CollectorManager(ScoreMode.COMPLETE, typeof(ScoreCachingWrappingScorer));
        new MultiCollectorManager(cm1, cm2).NewCollector().GetLeafCollector(ctx).SetScorer(new SimpleScorable());
        reader.Dispose();
        dir.Dispose();
    }

    public virtual void TestScoreWrapping()
    {
        Directory dir = NewDirectory();
        DirectoryReader reader = Reader(dir);
        LeafReaderContext ctx = reader.Leaves()[0];
        // all wrapped collector managers are TOP_SCORE score mode, so they should see a
        // MinCompetitiveScoreAwareScorable passed in as their scorer:
        ICollectorManager<ICollector, object> cm1 = CollectorManager(ScoreMode.TOP_SCORES, typeof(MultiCollector.MinCompetitiveScoreAwareScorable));
        ICollectorManager<ICollector, object> cm2 = CollectorManager(ScoreMode.TOP_SCORES, typeof(MultiCollector.MinCompetitiveScoreAwareScorable));
        new MultiCollectorManager(cm1, cm2).NewCollector().GetLeafCollector(ctx).SetScorer(new SimpleScorable());
        // both wrapped collector managers need scores, but one is exhaustive, so they should
        // see a ScoreCachingWrappingScorer pass in as their scorer:
        cm1 = CollectorManager(ScoreMode.COMPLETE, typeof(ScoreCachingWrappingScorer));
        cm2 = CollectorManager(ScoreMode.TOP_SCORES, typeof(ScoreCachingWrappingScorer));
        new MultiCollectorManager(cm1, cm2).NewCollector().GetLeafCollector(ctx).SetScorer(new SimpleScorable());
        reader.Dispose();
        dir.Dispose();
    }

    public virtual void TestEarlyTermination()
    {
        Directory dir = NewDirectory();
        DirectoryReader reader = Reader(dir);
        LeafReaderContext ctx = reader.Leaves()[0];
        int docs = RandomNumbers.RandomIntBetween(Random(), 1000, 10000);
        ICollection<int> expected = GenerateDocIds(docs, Random());
        // The first collector manager should collect all docs even though the second throws
        // CollectionTerminatedException immediately:
        SimpleCollectorManager cm1 = new SimpleCollectorManager();
        TerminatingCollectorManager cm2 = new TerminatingCollectorManager();
        MultiCollectorManager mcm = new MultiCollectorManager(cm1, cm2);
        object[] results = (object[])CollectAll(ctx, expected, mcm);
        AssertEquals(2, results.Length);
        IList<int> intResults = (IList<int>)results[0];
        AssertArrayEquals(expected.ToArray(), intResults.ToArray());
        AssertNull(results[1]);
        // If we wrap multiple collector managers that throw CollectionTerminatedException, the
        // exception should be thrown by the MultiCollectorManager's collector:
        TerminatingCollectorManager cm3 = new TerminatingCollectorManager();
        AssertThrows(typeof(CollectionTerminatedException), () => CollectAll(ctx, expected, new MultiCollectorManager(cm2, cm3)));
        reader.Dispose();
        dir.Dispose();
    }

    private static DirectoryReader Reader(Directory dir)
    {
        RandomIndexWriter iw = new RandomIndexWriter(Random(), dir);
        iw.AddDocument(new Document());
        iw.Commit();
        DirectoryReader reader = iw.GetReader();
        iw.Dispose();
        return reader;
    }

    private static object CollectAll<C>(LeafReaderContext ctx, ICollection<int> values, ICollectorManager<C, object> collectorManager)
        where C : ICollector
    {
        IList<C> collectors = new List<C>();
        C collector = collectorManager.NewCollector();
        collectors.Add(collector);
        ILeafCollector leafCollector = collector.GetLeafCollector(ctx);
        Random random = NonAssertingRandom(Random());
        foreach (int v in values)
        {
            if (random.NextInt(10) == 1)
            {
                collector = collectorManager.NewCollector();
                collectors.Add(collector);
                leafCollector = collector.GetLeafCollector(ctx);
            }

            leafCollector.Collect(v);
        }

        return collectorManager.Reduce(collectors);
    }

    /// <summary>
    /// Generate test doc ids. This will de-dupe and create a sorted collection to be more realistic
    /// with real-world use-cases. Note that it's possible this will generate fewer than 'count'
    /// entries because of de-duping, but that should be quite rare and probably isn't worth worrying
    /// about for these testing purposes.
    /// </summary>
    private static SortedSet<int> GenerateDocIds(int count, Random random)
    {
        SortedSet<int> generated = new TreeSet<int>();
        for (int i = 0; i < count; i++)
        {
            generated.Add(random.NextInt());
        }

        return generated;
    }

    private sealed class SimpleCollectorManager : ICollectorManager</*SimpleListCollector*/ICollector, IList<int>>
    {
        private readonly Predicate<int> predicate;
        internal SimpleCollectorManager()
        {
            this.predicate = (_) => true;
        }

        internal SimpleCollectorManager(Predicate<int> predicate)
        {
            this.predicate = predicate;
        }

        public ICollector NewCollector()
        {
            return new SimpleListCollector(predicate);
        }

        public IList<int> Reduce(ICollection<ICollector> collectors)
        {
            IList<int> all = new List<int>();
            foreach (SimpleListCollector c in collectors)
            {
                all.AddAll(c.collected);
            }

            return all;
        }
    }

    private sealed class SimpleListCollector : ICollector
    {
        internal readonly Predicate<int> predicate;
        internal readonly IList<int> collected = new List<int>();
        internal SimpleListCollector(Predicate<int> predicate)
        {
            this.predicate = predicate;
        }

        public ILeafCollector GetLeafCollector(LeafReaderContext context)
        {
            return new AnonymousLeafCollector(this);
        }

        private sealed class AnonymousLeafCollector : ILeafCollector
        {
            public void SetScorer(Scorable scorer)
            {
            }

            public void Collect(int doc)
            {
                if (this.pclass.predicate.Test(doc))
                {
                    this.pclass.collected.Add(doc);
                }
            }

            private readonly SimpleListCollector pclass;
            public AnonymousLeafCollector(SimpleListCollector pclass)
            {
                this.pclass = pclass;
            }
        }

        public ScoreMode ScoreMode()
        {
            return Lucene.Search.ScoreMode.COMPLETE;
        }
    }

    private sealed class TerminatingCollectorManager : ICollectorManager<ICollector, object>
    {
        public ICollector NewCollector()
        {
            return new AnonymousSimpleCollector();
        }

        private sealed class AnonymousSimpleCollector : SimpleCollector
        {
            public override void Collect(int doc)
            {
                throw new CollectionTerminatedException();
            }

            public override ScoreMode ScoreMode()
            {
                return Lucene.Search.ScoreMode.COMPLETE;
            }
        }

        public object Reduce(ICollection<ICollector> collectors)
        {
            return null;
        }
    }

    private static ICollectorManager<ICollector, object> CollectorManager(ScoreMode scoreMode, Type expectedScorer)
    {
        return new AnonymousCollectorManager(scoreMode, expectedScorer);
    }

    private sealed class AnonymousLeafCollector1 : ILeafCollector
    {
        private Type expectedScorer;

        public AnonymousLeafCollector1(Type expectedScorer)
        {
            this.expectedScorer = expectedScorer;
        }

        public void SetScorer(Scorable scorer)
        {
            while (expectedScorer.Equals(scorer.GetType()) == false && scorer is FilterScorable)
            {
                scorer = ((FilterScorable)scorer).@in;
            }

            AssertEquals(expectedScorer, scorer.GetType());
        }

        public void Collect(int doc)
        {
        }
    }

    private sealed class AnonymousCollector : ICollector
    {
        public ScoreMode ScoreMode()
        {
            return scoreMode;
        }

        public ILeafCollector GetLeafCollector(LeafReaderContext context)
        {
            return new AnonymousLeafCollector1(expectedScorer);
        }

        private readonly ScoreMode scoreMode;
        private readonly Type expectedScorer;

        public AnonymousCollector(ScoreMode scoreMode, Type expectedScorer)
        {
            this.scoreMode = scoreMode;
            this.expectedScorer = expectedScorer;
        }
    }

    private sealed class AnonymousCollectorManager : ICollectorManager<ICollector, object>
    {
        private ScoreMode scoreMode;
        private readonly Type expectedScorer;

        public AnonymousCollectorManager(ScoreMode scoreMode, Type expectedScorer)
        {
            this.scoreMode = scoreMode;
            this.expectedScorer = expectedScorer;
        }

        public ICollector NewCollector()
        {
            return new AnonymousCollector(scoreMode, expectedScorer);
        }

        public object Reduce(ICollection<ICollector> collectors)
        {
            return null;
        }
    }
}
