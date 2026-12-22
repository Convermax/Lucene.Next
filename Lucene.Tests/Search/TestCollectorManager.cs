using Lucene.Document;
using Lucene.Index;
using Lucene.Store;
using Lucene.Tests.Index;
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
using static System.MatcherAssert.Matchers;

namespace Lucene.Search;
public class TestCollectorManager : LuceneTestCase
{
    public virtual void TestCollection()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.DirectoryReader reader = Reader(dir);
        LeafReaderContext ctx = reader.Leaves()[0];
        // Setup two collectors, one that will only collect even doc ids and one that
        // only collects odd. Create some random doc ids and keep track of the ones that we
        // expect each collector manager to collect:
        Predicate<int> evenPredicate = ((val) => val % 2 == 0);
        Predicate<int> oddPredicate = ((val) => val % 2 == 1);
        CompositeCollectorManager cm = new CompositeCollectorManager(DummyArrays.AsList(evenPredicate, oddPredicate));
        for (int iter = 0; iter < 100; iter++)
        {
            int docs = RandomNumbers.RandomIntBetween(Random(), 1000, 10000);
            ICollection<int> expected = GenerateDocIds(docs, Random());
            IntStream expectedEven = expected.Stream().Filter(evenPredicate).MapToInt(((i) => i));
            IntStream expectedOdd = expected.Stream().Filter(oddPredicate).MapToInt(((i) => i));
            // Test only wrapping one of the collector managers:
            object result = CollectAll(ctx, expected, cm);
            MatcherAssert.AssertThat(result, InstanceOf(typeof(IList<int>)));
            IntStream intResults = ((IList<int>)(result)).Stream().MapToInt(((i) => i));
            AssertArrayEquals(IntStream.Concat(expectedEven, expectedOdd).Sorted().ToArray(), intResults.Sorted().ToArray());
        }

        reader.Dispose();
        dir.Dispose();
    }

    private void AssertArrayEquals(object value1, object value2)
    {
        throw new NotImplementedException();
    }

    public virtual void TestEmptyCollectors()
    {
        AssertThrows(typeof(ArgumentException), (() => new CompositeCollectorManager(Collections.EmptyList<Predicate<int>>()).NewCollector()));
    }

    private static Lucene.Index.DirectoryReader Reader(Lucene.Store.Directory dir)
    {
        RandomIndexWriter iw = new RandomIndexWriter(Random(), dir);
        iw.AddDocument(new Lucene.Document.Document());
        iw.Commit();
        Lucene.Index.DirectoryReader reader = iw.GetReader();
        iw.Dispose();
        return reader;
    }

    private static object CollectAll<C>(LeafReaderContext ctx, ICollection<int> values, CollectorManager<C, object> collectorManager)
        where C : Collector
    {
        var rnd = NonAssertingRandom(Random());
        IList<C> collectors = new List<C>();
        C collector = collectorManager.NewCollector();
        collectors.Add(collector);
        LeafCollector leafCollector = collector.GetLeafCollector(ctx);
        foreach (int v in values)
        {
            if (rnd.NextInt(10) == 1)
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

    private record CompositeCollectorManager(IList<Predicate<int>> predicates) : CollectorManager<Collector, IList<int>>
    {
        public virtual Collector NewCollector()
        {
            return MultiCollector.Wrap(predicates.Stream().Map(v=>new SimpleListCollector(v)).ToArray());
        }

        public virtual IList<int> Reduce(ICollection<Collector> collectors)
        {
            IList<int> all = new List<int>();
            foreach (Collector m in collectors)
            {
                foreach (Collector c in ((MultiCollector)(m)).GetCollectors())
                {
                    all.AddAll(((SimpleListCollector)(c)).collected);
                }
            }

            return all;
        }
    }

    private sealed class SimpleListCollector : Collector
    {
        internal readonly Predicate<int> predicate;
        internal readonly IList<int> collected = new List<int>();
        internal SimpleListCollector(Predicate<int> predicate)
        {
            this.predicate = predicate;
        }

        public LeafCollector GetLeafCollector(LeafReaderContext context)
        {
            return new AnonymousLeafCollector(this);
        }

        private sealed class AnonymousLeafCollector : LeafCollector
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
}