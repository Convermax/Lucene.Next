using static Lucene.Util.RamUsageEstimator;
using Lucene.Document;
using static Lucene.Document.Field;
using Lucene.Index;
using static Lucene.Search.BooleanClause;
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

using static System.MatcherAssert.Matchers;
namespace Lucene.Search;
public class TestLRUQueryCache : LuceneTestCase
{
    private static readonly QueryCachingPolicy ALWAYS_CACHE = new AnonymousQueryCachingPolicy();
    private sealed class AnonymousQueryCachingPolicy : QueryCachingPolicy
    {
        public void OnUse(Query query)
        {
        }

        public bool ShouldCache(Query query)
        {
            return true;
        }
    }

    private static readonly QueryCachingPolicy NEVER_CACHE = new AnonymousQueryCachingPolicy1();
    private sealed class AnonymousQueryCachingPolicy1 : QueryCachingPolicy
    {
        public void OnUse(Query query)
        {
        }

        public bool ShouldCache(Query query)
        {
            return false;
        }
    }

    public virtual void TestConcurrency()
    {
        LRUQueryCache queryCache = new LRUQueryCache((1 + Random().NextInt(20)) * 16, (1 + Random().NextInt(10000)) * 16, ((_) => Random().NextBoolean()), Float.POSITIVE_INFINITY);
        Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir);
        SearcherFactory searcherFactory = new AnonymousSearcherFactory(queryCache);
        bool applyDeletes = Random().NextBoolean();
        SearcherManager mgr = new SearcherManager(w.w, applyDeletes, false, searcherFactory);
        AtomicBoolean indexing = new AtomicBoolean(true);
        AtomicReference<Exception> error = new AtomicReference<Exception>();
        int numDocs = AtLeast(257);
        ThreadWrapper[] threads = new ThreadWrapper[3];
        threads[0] = new AnonymousThreadWrapper(indexing, numDocs, w, mgr, queryCache, error);
        for (int i = 1; i < threads.Length; ++i)
        {
            threads[i] = new AnonymousThreadWrapper1(indexing, mgr, error);
        }

        foreach (ThreadWrapper thread in threads)
        {
            thread.Start();
        }

        foreach (ThreadWrapper thread in threads)
        {
            thread.Join();
        }

        try
        {
            if (error.Get() != null)
            {
                throw error.Get();
            }

            queryCache.AssertConsistent();
        }
        finally
        {
            mgr.Dispose();
            w.Dispose();
            dir.Dispose();
            queryCache.CleanUp();
            queryCache.AssertConsistent();
            queryCache.Dispose();
        }
    }

    private sealed class AnonymousSearcherFactory : SearcherFactory
    {
        public override IndexSearcher NewSearcher(IndexReader reader, IndexReader previous)
        {
            IndexSearcher searcher = new IndexSearcher(reader);
            searcher.SetQueryCachingPolicy(MAYBE_CACHE_POLICY);
            searcher.SetQueryCache(queryCache);
            return searcher;
        }

        private readonly LRUQueryCache queryCache;
        public AnonymousSearcherFactory(LRUQueryCache queryCache)
        {
            this.queryCache = queryCache;
        }
    }

    private sealed class AnonymousThreadWrapper : ThreadWrapper
    {
        public override void Run()
        {
            Lucene.Document.Document doc = new Lucene.Document.Document();
            StringField f = new StringField("color", "", Field.Store.NO);
            doc.Add(f);
            for (int i = 0; indexing.Get() && i < numDocs; ++i)
            {
                f.SetStringValue(RandomPicks.RandomFrom(Random(), new string[] { "blue", "red", "yellow" }));
                try
                {
                    w.AddDocument(doc);
                    if ((i & 63) == 0)
                    {
                        mgr.MaybeRefresh();
                        if (Rarely())
                        {
                            queryCache.Clear();
                        }

                        if (Rarely())
                        {
                            string color = RandomPicks.RandomFrom(Random(), new string[] { "blue", "red", "yellow" });
                            w.DeleteDocuments(new Term("color", color));
                        }
                    }
                }
                catch (Exception t)
                {
                    error.CompareAndSet(null, t);
                    break;
                }
            }

            indexing.Set(false);
        }

        private readonly AtomicBoolean indexing;
        private readonly int numDocs;
        private readonly RandomIndexWriter w;
        private readonly SearcherManager mgr;
        private readonly LRUQueryCache queryCache;
        private readonly AtomicReference<Exception> error;
        public AnonymousThreadWrapper(AtomicBoolean indexing, int numDocs, RandomIndexWriter w, SearcherManager mgr, LRUQueryCache queryCache, AtomicReference<Exception> error)
        {
            this.indexing = indexing;
            this.numDocs = numDocs;
            this.w = w;
            this.mgr = mgr;
            this.queryCache = queryCache;
            this.error = error;
        }
    }

    private sealed class AnonymousFilterCollector : FilterCollector
    {
        public AnonymousFilterCollector(Collector @in) : base(@in)
        {
        }

        public override ScoreMode ScoreMode()
        {
            // will not use the cache because of scores
            return Lucene.Search.ScoreMode.COMPLETE;
        }
    }

    private sealed class AnonymousCollectorManager : CollectorManager<FilterCollector, int>
    {
        private CollectorManager<DummyTotalHitCountCollector, int> collectorManager;

        public AnonymousCollectorManager(CollectorManager<DummyTotalHitCountCollector, int> collectorManager)
        {
            this.collectorManager = collectorManager;
        }

        public FilterCollector NewCollector()
        {
            return new AnonymousFilterCollector(collectorManager.NewCollector());
        }

        public int Reduce(ICollection<FilterCollector> collectors)
        {
            return collectorManager.Reduce(collectors.Stream().Map(((filterCollector) => (DummyTotalHitCountCollector)(filterCollector.@in))).ToList());
        }
    }

    private sealed class AnonymousThreadWrapper1 : ThreadWrapper
    {
        public override void Run()
        {
            while (indexing.Get())
            {
                try
                {
                    IndexSearcher searcher = mgr.Acquire();
                    try
                    {
                        string value = RandomPicks.RandomFrom(Random(), new string[] { "blue", "red", "yellow", "green" });
                        Query q = new TermQuery(new Term("color", value));
                        CollectorManager<DummyTotalHitCountCollector, int> collectorManager = DummyTotalHitCountCollector.CreateManager();
                        // will use the cache
                        int totalHits1 = searcher.Search(q, collectorManager);
                        long totalHits2 = searcher.Search(q, new AnonymousCollectorManager(collectorManager));
                        AssertEquals(totalHits2, totalHits1);
                    }
                    finally
                    {
                        mgr.Release(searcher);
                    }
                }
                catch (Exception t)
                {
                    error.CompareAndSet(null, t);
                }
            }
        }

        private readonly AtomicBoolean indexing;
        private readonly SearcherManager mgr;
        private readonly AtomicReference<Exception> error;
        public AnonymousThreadWrapper1(AtomicBoolean indexing, SearcherManager mgr, AtomicReference<Exception> error)
        {
            this.indexing = indexing;
            this.mgr = mgr;
            this.error = error;
        }
    }

    public virtual void TestCleanUpDoesNotRaceWithCacheInserts()
    {
        using Lucene.Store.Directory dir = NewDirectory();
        using RandomIndexWriter w = new RandomIndexWriter(Random(), dir);
        // Index one document so there is a segment for entries to be cached on.
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(new StringField("color", "red", Field.Store.NO));
        w.AddDocument(doc);
        using Lucene.Index.DirectoryReader reader = w.GetReader();
        using LRUQueryCache queryCache = new LRUQueryCache(int.MaxValue, long.MaxValue, ((_) => true), Float.POSITIVE_INFINITY, 4, null);
        IndexSearcher searcher = NewSearcher(reader);
        searcher.SetQueryCache(queryCache);
        searcher.SetQueryCachingPolicy(ALWAYS_CACHE);
        int numIterations = 200;
        int numQueryThreads = 4;
        CountDownLatch startLatch = new CountDownLatch(1);
        CountDownLatch queryDoneLatch = new CountDownLatch(numQueryThreads);
        AtomicReference<Exception> error = new AtomicReference<Exception>();
        AtomicBoolean running = new AtomicBoolean(true);
        // Query threads: repeatedly cache queries and mark some for cleanup.
        // clearQuery() populates queriesToClean so that cleanUp() actually
        // scans cache entries instead of taking the early-return path.
        ThreadWrapper[] queryThreads = new ThreadWrapper[numQueryThreads];
        for (int t = 0; t < numQueryThreads; t++)
        {
            int threadId = t;
            queryThreads[t] = new ThreadWrapper((() =>
            {
                try
                {
                    startLatch.Await();
                    for (int i = 0; i < numIterations; i++)
                    {
                        int queryId = threadId * numIterations + i;
                        Query q = new TermQuery(new Term("color", "q" + queryId));
                        searcher.Search(new ConstantScoreQuery(q), 1);
                        if ((i & 3) == 0 && i > 0)
                        {
                            Query toClear = new TermQuery(new Term("color", "q" + (queryId - numQueryThreads)));
                            queryCache.ClearQuery(toClear);
                        }
                    }
                }
                catch (Exception ex)
                {
                    error.CompareAndSet(null, ex);
                }
                finally
                {
                    queryDoneLatch.CountDown();
                }
            }), "query-thread-" + threadId);
            queryThreads[t].Start();
        }

        // Cleanup thread: hammer cleanUp() in a tight loop while query threads run.
        ThreadWrapper cleanupThread = new ThreadWrapper((() =>
        {
            try
            {
                startLatch.Await();
                while (running.Get())
                {
                    queryCache.CleanUp();
                }
            }
            catch (Exception ex)
            {
                error.CompareAndSet(null, ex);
            }
        }), "cleanup-thread");
        cleanupThread.Start();
        startLatch.CountDown();
        AssertTrue(queryDoneLatch.Await(60, TimeUnit.SECONDS));
        running.Set(false);
        cleanupThread.Join(5000);
        AssertFalse("cleanup thread should have stopped", cleanupThread.IsAlive());
        foreach (ThreadWrapper thread in queryThreads)
        {
            thread.Join(5000);
            AssertFalse("query thread should have stopped", thread.IsAlive());
        }

        if (error.Get() != null)
        {
            throw error.Get();
        }

        // Sanity check: entries were cached, and cleanUp() removed the cleared ones
        queryCache.CleanUp();
        AssertTrue("nothing was cached", queryCache.GetCacheCount() > 0);
        AssertTrue("cleanUp removed nothing", queryCache.GetEvictionCount() > 0);
        queryCache.AssertConsistent();
    }

    [SuppressForbidden(reason: "Thread sleep")]
    public virtual void TestLRUEviction()
    {
        Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir);
        Lucene.Document.Document doc = new Lucene.Document.Document();
        StringField f = new StringField("color", "blue", Field.Store.NO);
        doc.Add(f);
        w.AddDocument(doc);
        f.SetStringValue("red");
        w.AddDocument(doc);
        f.SetStringValue("green");
        w.AddDocument(doc);
        Lucene.Index.DirectoryReader reader = w.GetReader();
        IndexSearcher searcher = NewSearcher(reader);
        int segmentCount = reader.Leaves().Count;
        ScheduledThreadPoolExecutor scheduledThreadPoolExecutor = new ScheduledThreadPoolExecutor(1, new DefaultCleanUpThreadFactory());
        LRUQueryCache.CacheCleanUpParameters cacheCleanUpParameters = new LRUQueryCache.CacheCleanUpParameters(1000000, scheduledThreadPoolExecutor);
        LRUQueryCache queryCache = new LRUQueryCache(segmentCount * 2, 100000, ((_) => true), Float.POSITIVE_INFINITY, 1, cacheCleanUpParameters);
        Query blue = new TermQuery(new Term("color", "blue"));
        Query red = new TermQuery(new Term("color", "red"));
        Query green = new TermQuery(new Term("color", "green"));
        AssertEquals(Collections.EmptyList<Query>(), queryCache.CachedQueries());
        searcher.SetQueryCache(queryCache);
        // the filter is not cached on any segment: no changes
        searcher.SetQueryCachingPolicy(NEVER_CACHE);
        searcher.Search(new ConstantScoreQuery(green), 1);
        AssertEquals(Collections.EmptyList<Query>(), queryCache.CachedQueries());
        searcher.SetQueryCachingPolicy(ALWAYS_CACHE);
        searcher.Search(new ConstantScoreQuery(red), 1);
        if (!(Objects.Equals(queryCache.CachedQueries(), Collections.EmptyList<Query>())))
        {
            AssertEquals(DummyArrays.AsList(red), queryCache.CachedQueries());
        }
        else
        {
            // Let the cache load be completed
            Thread.Sleep(200);
            AssertEquals(DummyArrays.AsList(red), queryCache.CachedQueries());
        }

        searcher.Search(new ConstantScoreQuery(green), 1);
        if (!(Objects.Equals(queryCache.CachedQueries(), DummyArrays.AsList(red))))
        {
            AssertEquals(DummyArrays.AsList(red, green), queryCache.CachedQueries());
        }
        else
        {
            // Let the cache load be completed
            Thread.Sleep(200);
            AssertEquals(DummyArrays.AsList(red, green), queryCache.CachedQueries());
        }

        searcher.Search(new ConstantScoreQuery(red), 1);
        AssertEquals(DummyArrays.AsList(green, red), queryCache.CachedQueries());
        searcher.Search(new ConstantScoreQuery(blue), 1);
        if (!(Objects.Equals(queryCache.CachedQueries(), DummyArrays.AsList(green, red))))
        {
            AssertEquals(DummyArrays.AsList(red, blue), queryCache.CachedQueries());
        }
        else
        {
            // Let the cache load be completed
            Thread.Sleep(200);
            AssertEquals(DummyArrays.AsList(red, blue), queryCache.CachedQueries());
        }

        searcher.Search(new ConstantScoreQuery(blue), 1);
        AssertEquals(DummyArrays.AsList(red, blue), queryCache.CachedQueries());
        searcher.Search(new ConstantScoreQuery(green), 1);
        if (!(Objects.Equals(queryCache.CachedQueries(), DummyArrays.AsList(red, blue))))
        {
            AssertEquals(DummyArrays.AsList(blue, green), queryCache.CachedQueries());
        }
        else
        {
            // Let the cache load be completed
            Thread.Sleep(200);
            AssertEquals(DummyArrays.AsList(blue, green), queryCache.CachedQueries());
        }

        searcher.SetQueryCachingPolicy(NEVER_CACHE);
        searcher.Search(new ConstantScoreQuery(red), 1);
        AssertEquals(DummyArrays.AsList(blue, green), queryCache.CachedQueries());
        reader.Dispose();
        w.Dispose();
        dir.Dispose();
        queryCache.Dispose();
    }

    public virtual void TestClearFilter()
    {
        Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir);
        Lucene.Document.Document doc = new Lucene.Document.Document();
        StringField f = new StringField("color", "", Field.Store.NO);
        doc.Add(f);
        int numDocs = AtLeast(10);
        for (int i = 0; i < numDocs; ++i)
        {
            f.SetStringValue(Random().NextBoolean() ? "red" : "blue");
            w.AddDocument(doc);
        }

        Lucene.Index.DirectoryReader reader = w.GetReader();
        IndexSearcher searcher = NewSearcher(reader);
        Query query1 = new TermQuery(new Term("color", "blue"));
        // different instance yet equal
        Query query2 = new TermQuery(new Term("color", "blue"));
        LRUQueryCache queryCache = new LRUQueryCache(int.MaxValue, long.MaxValue, ((_) => true), 1);
        searcher.SetQueryCache(queryCache);
        searcher.SetQueryCachingPolicy(ALWAYS_CACHE);
        searcher.Search(new BoostQuery(new ConstantScoreQuery(query1), Random().NextFloat()), 1);
        AssertEquals(1, queryCache.CachedQueries().Count);
        queryCache.ClearQuery(query2);
        queryCache.CleanUp();
        AssertTrue(queryCache.CachedQueries().IsEmpty());
        reader.Dispose();
        w.Dispose();
        dir.Dispose();
        queryCache.Dispose();
    }

    // This test makes sure that by making the same assumptions as LRUQueryCache, RAMUsageTester
    // computes the same memory usage.
    [AwaitsFix(bugUrl: "https://issues.apache.org/jira/browse/LUCENE-7595")]
    public virtual void TestRamBytesUsedAgreesWithRamUsageTester()
    {
        LRUQueryCache queryCache = new LRUQueryCache(1 + Random().NextInt(5), 1 + Random().NextInt(10000), ((_) => Random().NextBoolean()), Float.POSITIVE_INFINITY);
        // an accumulator that only sums up memory usage of referenced filters and doc id sets
        RamUsageTester.Accumulator acc = new AnonymousAccumulator();
        Lucene.Store.Directory dir = NewDirectory();
        // serial merges so that segments do not get closed while we are measuring ram usage
        // with RamUsageTester
        Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig().SetMergeScheduler(new SerialMergeScheduler());
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir, iwc);
        IList<string> colors = DummyArrays.AsList("blue", "red", "green", "yellow");
        Lucene.Document.Document doc = new Lucene.Document.Document();
        StringField f = new StringField("color", "", Field.Store.NO);
        doc.Add(f);
        int iters = AtLeast(5);
        for (int iter = 0; iter < iters; ++iter)
        {
            int numDocs = AtLeast(10);
            for (int i = 0; i < numDocs; ++i)
            {
                f.SetStringValue(RandomPicks.RandomFrom(Random(), colors));
                w.AddDocument(doc);
            }

            using (Lucene.Index.DirectoryReader reader = w.GetReader())
            {
                IndexSearcher searcher = NewSearcher(reader);
                searcher.SetQueryCache(queryCache);
                searcher.SetQueryCachingPolicy(MAYBE_CACHE_POLICY);
                for (int i = 0; i < 3; ++i)
                {
                    Query query = new TermQuery(new Term("color", RandomPicks.RandomFrom(Random(), colors)));
                    searcher.Search(new ConstantScoreQuery(query), 1);
                }
            }

            queryCache.AssertConsistent();
            AssertEquals(RamUsageTester.RamUsed(queryCache, acc), queryCache.RamBytesUsed());
        }

        w.Dispose();
        dir.Dispose();
        queryCache.Dispose();
    }

    private sealed class AnonymousAccumulator : RamUsageTester.Accumulator
    {
        public override long AccumulateObject(object o, long shallowSize, IDictionary<System.Reflection.FieldInfo, object> fieldValues, ICollection<object> queue)
        {
            if (o is DocIdSet)
            {
                return ((DocIdSet)(o)).RamBytesUsed();
            }

            if (o is Query)
            {
                return QUERY_DEFAULT_RAM_BYTES_USED;
            }

            if (o is IndexReader || o.GetType().GetSimpleName().Equals("SegmentCoreReaders"))
            {
                // do not take readers or core cache keys into account
                return 0;
            }

            if (o is Dictionary<object, object>)
            {
                Dictionary<object, object> map = (Dictionary<object, object>)(o);
                queue.AddAll(map.KeySet());
                queue.AddAll(map.Values());
                long sizePerEntry = o.GetType().GetGenericTypeDefinition() == typeof(LinkedHashMap<,>) ? LINKED_HASHTABLE_RAM_BYTES_PER_ENTRY : HASHTABLE_RAM_BYTES_PER_ENTRY;
                return sizePerEntry * map.Count;
            }

            // follow links to other objects, but ignore their memory usage
            base.AccumulateObject(o, shallowSize, fieldValues, queue);
            return 0;
        }

        public override long AccumulateArray(object array, long shallowSize, IReadOnlyList<object> values, ICollection<object> queue)
        {
            // follow links to other objects, but ignore their memory usage
            base.AccumulateArray(array, shallowSize, values, queue);
            return 0;
        }
    }

    /// <summary>
    /// A query that doesn't match anything
    /// </summary>
    private class DummyQuery : Query
    {
        private static readonly AnonymousIntSupplier COUNTER = new AnonymousIntSupplier();
        private sealed class AnonymousIntSupplier : IntSupplier
        {
            internal int counter = 0;
            public int GetAsInt()
            {
                return counter++;
            }
        }

        private readonly int id;
        internal DummyQuery()
        {
            id = COUNTER.GetAsInt();
        }

        public override Weight CreateWeight(IndexSearcher searcher, ScoreMode scoreMode, float boost)
        {
            return new AnonymousConstantScoreWeight(this, boost);
        }

        private sealed class AnonymousConstantScoreWeight : ConstantScoreWeight
        {
            public AnonymousConstantScoreWeight(Query query, float score) : base(query, score)
            {
            }

            public override ScorerSupplier ScorerSupplier(LeafReaderContext context)
            {
                return null;
            }

            public override bool IsCacheable(LeafReaderContext ctx)
            {
                return true;
            }
        }

        public override void Visit(QueryVisitor visitor)
        {
        }

        public override bool Equals(Query other)
        {
            return SameClassAs(other) && id == ((DummyQuery)(other)).id;
        }

        public override int GetHashCode()
        {
            return id;
        }

        public override string ToString(string field)
        {
            return "DummyQuery";
        }
    }

    // Test what happens when the cache contains only filters and doc id sets
    // that require very little memory. In that case most of the memory is taken
    // by the cache itself, not cache entries, and we want to make sure that
    // memory usage is not grossly underestimated.
    [AwaitsFix(bugUrl: "https://issues.apache.org/jira/browse/LUCENE-7595")]
    public virtual void TestRamBytesUsedConstantEntryOverhead()
    {
        LRUQueryCache queryCache = new LRUQueryCache(1000000, 10000000, ((_) => true), Float.POSITIVE_INFINITY);
        RamUsageTester.Accumulator acc = new AnonymousAccumulator1();
        Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir);
        Lucene.Document.Document doc = new Lucene.Document.Document();
        int numDocs = AtLeast(100);
        for (int i = 0; i < numDocs; ++i)
        {
            w.AddDocument(doc);
        }

        Lucene.Index.DirectoryReader reader = w.GetReader();
        IndexSearcher searcher = new IndexSearcher(reader);
        searcher.SetQueryCache(queryCache);
        searcher.SetQueryCachingPolicy(ALWAYS_CACHE);
        int numQueries = AtLeast(1000);
        for (int i = 0; i < numQueries; ++i)
        {
            Query query = new DummyQuery();
            searcher.Search(new ConstantScoreQuery(query), 1);
        }

        AssertTrue(queryCache.GetCacheCount() > 0);
        long actualRamBytesUsed = RamUsageTester.RamUsed(queryCache, acc);
        long expectedRamBytesUsed = queryCache.RamBytesUsed();
        // error < 30%
        AssertEquals((double)(actualRamBytesUsed), (double)(expectedRamBytesUsed), 30.0D * actualRamBytesUsed / 100.0D);
        reader.Dispose();
        w.Dispose();
        dir.Dispose();
        queryCache.Dispose();
    }

    private sealed class AnonymousAccumulator1 : RamUsageTester.Accumulator
    {
        public override long AccumulateObject(object o, long shallowSize, IDictionary<System.Reflection.FieldInfo, object> fieldValues, ICollection<object> queue)
        {
            if (o is DocIdSet)
            {
                return ((DocIdSet)(o)).RamBytesUsed();
            }

            if (o is Query)
            {
                return QUERY_DEFAULT_RAM_BYTES_USED;
            }

            if (o.GetType().GetSimpleName().Equals("SegmentCoreReaders"))
            {
                // do not follow references to core cache keys
                return 0;
            }

            return base.AccumulateObject(o, shallowSize, fieldValues, queue);
        }
    }

    /// <summary>
    /// DummyQuery with Accountable, pretending to be a memory-eating query
    /// </summary>
    private class AccountableDummyQuery : DummyQuery, Accountable
    {
        public virtual long RamBytesUsed()
        {
            return 10 * QUERY_DEFAULT_RAM_BYTES_USED;
        }
    }

    public virtual void TestCachingAccountableQuery()
    {
        LRUQueryCache queryCache = new LRUQueryCache(10000000, 100000000000L, ((_) => true), Float.POSITIVE_INFINITY);
        Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir);
        Lucene.Document.Document doc = new Lucene.Document.Document();
        int numDocs = AtLeast(100);
        for (int i = 0; i < numDocs; ++i)
        {
            w.AddDocument(doc);
        }

        Lucene.Index.DirectoryReader reader = w.GetReader();
        IndexSearcher searcher = new IndexSearcher(reader);
        searcher.SetQueryCache(queryCache);
        searcher.SetQueryCachingPolicy(ALWAYS_CACHE);
        int numQueries = Random().NextInt(100) + 100;
        for (int i = 0; i < numQueries; ++i)
        {
            Query query = new AccountableDummyQuery();
            searcher.Count(query);
        }

        long queryRamBytesUsed = numQueries * (10 * QUERY_DEFAULT_RAM_BYTES_USED);
        // make sure the query cache reflects the big queries
        AssertTrue(queryCache.RamBytesUsed() > queryRamBytesUsed);
        reader.Dispose();
        w.Dispose();
        dir.Dispose();
        queryCache.Dispose();
    }

    public virtual void TestConsistencyWithAccountableQueries()
    {
        var dir = NewDirectory();
        var writer = new RandomIndexWriter(Random(), dir);
        writer.AddDocument(new Lucene.Document.Document());
        var reader = writer.GetReader();
        var searcher = new IndexSearcher(reader);
        var queryCache = new LRUQueryCache(16 * reader.Leaves().Count, 10000000, ((_) => true), Float.POSITIVE_INFINITY);
        searcher.SetQueryCache(queryCache);
        searcher.SetQueryCachingPolicy(ALWAYS_CACHE);
        queryCache.AssertConsistent();
        var accountableQuery = new AccountableDummyQuery();
        searcher.Count(accountableQuery);
        LRUQueryCache.QueryCacheKey queryCacheKey = new LRUQueryCache.QueryCacheKey(reader.GetReaderCacheHelper().GetKey(), accountableQuery);
        var expectedRamBytesUsed = HASHTABLE_RAM_BYTES_PER_ENTRY + queryCacheKey.RamBytesUsed() +
            // The query object is accounted once per distinct query, separately from the per-entry
            // key overhead (here there is a single segment, so a single entry).
            RamUsageEstimator.SizeOf(accountableQuery, 32) + queryCache.GetChildResources().GetEnumerator().Next().RamBytesUsed();
        AssertEquals(expectedRamBytesUsed, queryCache.RamBytesUsed());
        queryCache.AssertConsistent();
        queryCache.ClearQuery(accountableQuery);
        queryCache.CleanUp();
        AssertEquals(0, queryCache.RamBytesUsed());
        queryCache.AssertConsistent();
        queryCache.ClearCoreCacheKey(reader.GetContext().Leaves()[0].Reader().GetCoreCacheHelper().GetKey());
        queryCache.CleanUp();
        AssertEquals(0, queryCache.RamBytesUsed());
        queryCache.AssertConsistent();
        reader.Dispose();
        writer.Dispose();
        dir.Dispose();
        queryCache.Dispose();
    }

    public virtual void TestOnUse()
    {
        LRUQueryCache queryCache = new LRUQueryCache(1 + Random().NextInt(5), 1 + Random().NextInt(1000), ((_) => Random().NextBoolean()), Float.POSITIVE_INFINITY);
        Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir);
        Lucene.Document.Document doc = new Lucene.Document.Document();
        StringField f = new StringField("color", "", Field.Store.NO);
        doc.Add(f);
        int numDocs = AtLeast(10);
        for (int i = 0; i < numDocs; ++i)
        {
            f.SetStringValue(RandomPicks.RandomFrom(Random(), DummyArrays.AsList("red", "blue", "green", "yellow")));
            w.AddDocument(doc);
            if (Random().NextBoolean())
            {
                w.GetReader().Dispose();
            }
        }

        Lucene.Index.DirectoryReader reader = w.GetReader();
        IndexSearcher searcher = new IndexSearcher(reader);
        Dictionary<Query, int> actualCounts = new Dictionary<Query, int>();
        Dictionary<Query, int> expectedCounts = new Dictionary<Query, int>();
        QueryCachingPolicy countingPolicy = new AnonymousQueryCachingPolicy2(expectedCounts);
        Query[] queries = new Query[10 + Random().NextInt(10)];
        for (int i = 0; i < queries.Length; ++i)
        {
            queries[i] = new BoostQuery(new TermQuery(new Term("color", RandomPicks.RandomFrom(Random(), DummyArrays.AsList("red", "blue", "green", "yellow")))), Random().NextFloat());
        }

        searcher.SetQueryCache(queryCache);
        searcher.SetQueryCachingPolicy(countingPolicy);
        for (int i = 0; i < 20; ++i)
        {
            int idx = Random().NextInt(queries.Length);
            searcher.Search(new ConstantScoreQuery(queries[idx]), 1);
            Query cacheKey = queries[idx];
            while (cacheKey is BoostQuery)
            {
                cacheKey = ((BoostQuery)(cacheKey)).GetQuery();
            }

            actualCounts.Put(cacheKey, 1 + actualCounts.GetOrDefault(cacheKey, 0));
        }

        AssertEquals(actualCounts, expectedCounts);
        reader.Dispose();
        w.Dispose();
        dir.Dispose();
        queryCache.Dispose();
    }

    private sealed class AnonymousQueryCachingPolicy2 : QueryCachingPolicy
    {
        public bool ShouldCache(Query query)
        {
            return Random().NextBoolean();
        }

        public void OnUse(Query query)
        {
            expectedCounts.Put(query, 1 + expectedCounts.GetOrDefault(query, 0));
        }

        private readonly Dictionary<Query, int> expectedCounts;
        public AnonymousQueryCachingPolicy2(Dictionary<Query, int> expectedCounts)
        {
            this.expectedCounts = expectedCounts;
        }
    }

    public virtual void TestStats()
    {
        // Do immediate evictions if needed in 1ms for testing
        // max size definition is now changing as we just don't store the query itself in LRU, but a
        // combination of <CacheKey, Query>
        ScheduledThreadPoolExecutor scheduledThreadPoolExecutor = new ScheduledThreadPoolExecutor(1, new DefaultCleanUpThreadFactory());
        LRUQueryCache.CacheCleanUpParameters cacheCleanUpParameters = new LRUQueryCache.CacheCleanUpParameters(1000000, scheduledThreadPoolExecutor);
        LRUQueryCache queryCache = new LRUQueryCache(1000, 10000000, ((_) => true), 1, 1, cacheCleanUpParameters);
        Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir);
        IList<string> colors = DummyArrays.AsList("blue", "red", "green", "yellow");
        Lucene.Document.Document doc = new Lucene.Document.Document();
        StringField f = new StringField("color", "", Field.Store.NO);
        doc.Add(f);
        for (int i = 0; i < 10; ++i)
        {
            f.SetStringValue(RandomPicks.RandomFrom(Random(), colors));
            w.AddDocument(doc);
            if (Random().NextBoolean())
            {
                w.GetReader().Dispose();
            }
        }

        Lucene.Index.DirectoryReader reader = w.GetReader();
        int segmentCount = reader.Leaves().Count;
        IndexSearcher searcher = new IndexSearcher(reader);
        Query query = new TermQuery(new Term("color", "red"));
        Query query2 = new TermQuery(new Term("color", "blue"));
        LRUQueryCache.LRUQueryCachePartition[] lruQueryCachePartitions = queryCache.GetLruQueryCacheSegments();
        lruQueryCachePartitions[0].SetMaxSize(segmentCount);
        searcher.SetQueryCache(queryCache);
        // first pass, lookups without caching that all miss
        searcher.SetQueryCachingPolicy(NEVER_CACHE);
        for (int i = 0; i < 10; ++i)
        {
            searcher.Search(new ConstantScoreQuery(query), 1);
        }

        AssertEquals(10 * segmentCount, queryCache.GetTotalCount());
        AssertEquals(0, queryCache.GetHitCount());
        AssertEquals(10 * segmentCount, queryCache.GetMissCount());
        AssertEquals(0, queryCache.GetCacheCount());
        AssertEquals(0, queryCache.GetEvictionCount());
        AssertEquals(0, queryCache.GetCacheSize());
        // second pass, lookups + caching, only the first one is a miss
        searcher.SetQueryCachingPolicy(ALWAYS_CACHE);
        for (int i = 0; i < 10; ++i)
        {
            searcher.Search(new ConstantScoreQuery(query), 1);
        }

        AssertEquals(20 * segmentCount, queryCache.GetTotalCount());
        AssertEquals(9 * segmentCount, queryCache.GetHitCount());
        AssertEquals(11 * segmentCount, queryCache.GetMissCount());
        AssertEquals(1 * segmentCount, queryCache.GetCacheCount());
        AssertEquals(0, queryCache.GetEvictionCount());
        AssertEquals(1 * segmentCount, queryCache.GetCacheSize());
        // third pass lookups without caching, we only have hits
        searcher.SetQueryCachingPolicy(NEVER_CACHE);
        for (int i = 0; i < 10; ++i)
        {
            searcher.Search(new ConstantScoreQuery(query), 1);
        }

        AssertEquals(30 * segmentCount, queryCache.GetTotalCount());
        AssertEquals(19 * segmentCount, queryCache.GetHitCount());
        AssertEquals(11 * segmentCount, queryCache.GetMissCount());
        AssertEquals(1 * segmentCount, queryCache.GetCacheCount());
        AssertEquals(0, queryCache.GetEvictionCount());
        AssertEquals(1 * segmentCount, queryCache.GetCacheSize());
        // fourth pass with a different filter which will trigger evictions since the size is 1
        searcher.SetQueryCachingPolicy(ALWAYS_CACHE);
        for (int i = 0; i < 10; ++i)
        {
            searcher.Search(new ConstantScoreQuery(query2), 1);
        }

        AssertEquals(40 * segmentCount, queryCache.GetTotalCount());
        AssertEquals(28 * segmentCount, queryCache.GetHitCount());
        AssertEquals(12 * segmentCount, queryCache.GetMissCount());
        AssertEquals(2 * segmentCount, queryCache.GetCacheCount());
        AssertEquals(1 * segmentCount, queryCache.GetEvictionCount());
        AssertEquals(1 * segmentCount, queryCache.GetCacheSize());
        // now close, causing evictions due to the closing of segment cores
        reader.Dispose();
        w.Dispose();
        queryCache.CleanUp();
        AssertEquals(40 * segmentCount, queryCache.GetTotalCount());
        AssertEquals(28 * segmentCount, queryCache.GetHitCount());
        AssertEquals(12 * segmentCount, queryCache.GetMissCount());
        AssertEquals(2 * segmentCount, queryCache.GetCacheCount());
        AssertEquals(2 * segmentCount, queryCache.GetEvictionCount());
        AssertEquals(0, queryCache.GetCacheSize());
        dir.Dispose();
        queryCache.Dispose();
    }

    public virtual void TestFineGrainedStats()
    {
        Lucene.Store.Directory dir1 = NewDirectory();
        RandomIndexWriter w1 = new RandomIndexWriter(Random(), dir1);
        Lucene.Store.Directory dir2 = NewDirectory();
        RandomIndexWriter w2 = new RandomIndexWriter(Random(), dir2);
        IList<string> colors = DummyArrays.AsList("blue", "red", "green", "yellow");
        Lucene.Document.Document doc = new Lucene.Document.Document();
        StringField f = new StringField("color", "", Field.Store.NO);
        doc.Add(f);
        foreach (RandomIndexWriter w in DummyArrays.AsList(w1, w2))
        {
            for (int i = 0; i < 10; ++i)
            {
                f.SetStringValue(RandomPicks.RandomFrom(Random(), colors));
                w.AddDocument(doc);
                if (Random().NextBoolean())
                {
                    w.GetReader().Dispose();
                }
            }
        }

        Lucene.Index.DirectoryReader reader1 = w1.GetReader();
        int segmentCount1 = reader1.Leaves().Count;
        IndexSearcher searcher1 = new IndexSearcher(reader1);
        Lucene.Index.DirectoryReader reader2 = w2.GetReader();
        int segmentCount2 = reader2.Leaves().Count;
        IndexSearcher searcher2 = new IndexSearcher(reader2);
        Dictionary<IndexReader.CacheKey, int> indexId = new Dictionary<IndexReader.CacheKey, int>();
        foreach (LeafReaderContext ctx in reader1.Leaves())
        {
            indexId.Put(ctx.Reader().GetCoreCacheHelper().GetKey(), 1);
        }

        foreach (LeafReaderContext ctx in reader2.Leaves())
        {
            indexId.Put(ctx.Reader().GetCoreCacheHelper().GetKey(), 2);
        }

        AtomicInt64 hitCount1 = new AtomicInt64();
        AtomicInt64 hitCount2 = new AtomicInt64();
        AtomicInt64 missCount1 = new AtomicInt64();
        AtomicInt64 missCount2 = new AtomicInt64();
        AtomicInt64 ramBytesUsage = new AtomicInt64();
        AtomicInt64 cacheSize = new AtomicInt64();
        ScheduledThreadPoolExecutor scheduledThreadPoolExecutor = new ScheduledThreadPoolExecutor(1, new DefaultCleanUpThreadFactory());
        LRUQueryCache.CacheCleanUpParameters cacheCleanUpParameters = new LRUQueryCache.CacheCleanUpParameters(10000000, scheduledThreadPoolExecutor);
        LRUQueryCache queryCache = new AnonymousLRUQueryCache(10000, 10000000, ((_) => true), 1, 1, cacheCleanUpParameters, indexId, hitCount1, hitCount2, missCount1, missCount2, ramBytesUsage, cacheSize);
        LRUQueryCache.LRUQueryCachePartition[] lruQueryCachePartitions = queryCache.GetLruQueryCacheSegments();
        lruQueryCachePartitions[0].SetMaxSize(segmentCount1 + segmentCount2);
        Query query = new TermQuery(new Term("color", "red"));
        Query query2 = new TermQuery(new Term("color", "blue"));
        Query query3 = new TermQuery(new Term("color", "green"));
        foreach (IndexSearcher searcher in DummyArrays.AsList(searcher1, searcher2))
        {
            searcher.SetQueryCache(queryCache);
            searcher.SetQueryCachingPolicy(ALWAYS_CACHE);
        }

        // search on searcher1
        for (int i = 0; i < 10; ++i)
        {
            searcher1.Search(new ConstantScoreQuery(query), 1);
        }

        AssertEquals(9 * segmentCount1, hitCount1.LongValue());
        AssertEquals(0, hitCount2.LongValue());
        AssertEquals(segmentCount1, missCount1.LongValue());
        AssertEquals(0, missCount2.LongValue());
        // then on searcher2
        for (int i = 0; i < 20; ++i)
        {
            searcher2.Search(new ConstantScoreQuery(query2), 1);
        }

        AssertEquals(9 * segmentCount1, hitCount1.LongValue());
        AssertEquals(19 * segmentCount2, hitCount2.LongValue());
        AssertEquals(segmentCount1, missCount1.LongValue());
        AssertEquals(segmentCount2, missCount2.LongValue());
        // now on searcher1 again to trigger evictions
        for (int i = 0; i < 30; ++i)
        {
            searcher1.Search(new ConstantScoreQuery(query3), 1);
        }

        AssertEquals(segmentCount1, queryCache.GetEvictionCount());
        AssertEquals(38 * segmentCount1, hitCount1.LongValue());
        AssertEquals(19 * segmentCount2, hitCount2.LongValue());
        AssertEquals(2 * segmentCount1, missCount1.LongValue());
        AssertEquals(segmentCount2, missCount2.LongValue());
        // check that the recomputed stats are the same as those reported by the cache
        // TODO:
        AssertEquals(queryCache.RamBytesUsed(), +ramBytesUsage.LongValue());
        AssertEquals(queryCache.GetCacheSize(), cacheSize.LongValue());
        reader1.Dispose();
        reader2.Dispose();
        w1.Dispose();
        w2.Dispose();
        queryCache.CleanUp();
        AssertEquals(queryCache.RamBytesUsed(), ramBytesUsage.LongValue());
        AssertEquals(0, cacheSize.LongValue());
        // TODO: fix this
        queryCache.Clear();
        AssertEquals(0, ramBytesUsage.LongValue());
        AssertEquals(0, cacheSize.LongValue());
        dir1.Dispose();
        dir2.Dispose();
        queryCache.Dispose();
    }

    private sealed class AnonymousLRUQueryCache : LRUQueryCache
    {
        protected override void OnHit(object readerCoreKey, Query query)
        {
            base.OnHit(readerCoreKey, query);
            switch (indexId[(IndexReader.CacheKey)readerCoreKey])
            {
                case 1:
                    hitCount1.IncrementAndGet();
                    break;
                case 2:
                    hitCount2.IncrementAndGet();
                    break;
                default:
                    throw new InvalidOperationException();
                    break;
            }
        }

        protected override void OnMiss(object readerCoreKey, Query query)
        {
            base.OnMiss(readerCoreKey, query);
            switch (indexId[(IndexReader.CacheKey)readerCoreKey])
            {
                case 1:
                    missCount1.IncrementAndGet();
                    break;
                case 2:
                    missCount2.IncrementAndGet();
                    break;
                default:
                    throw new InvalidOperationException();
                    break;
            }
        }

        protected override void OnQueryCache(Query query, long ramBytesUsed)
        {
            base.OnQueryCache(query, ramBytesUsed);
            AssertNotNull("cached query is null", query);
            ramBytesUsage.AddAndGet(ramBytesUsed);
        }

        protected override void OnQueryEviction(Query query, long ramBytesUsed)
        {
            base.OnQueryEviction(query, ramBytesUsed);
            AssertNotNull("evicted query is null", query);
            ramBytesUsage.AddAndGet(-ramBytesUsed);
        }

        protected override void OnDocIdSetCache(object readerCoreKey, long ramBytesUsed)
        {
            base.OnDocIdSetCache(readerCoreKey, ramBytesUsed);
            ramBytesUsage.AddAndGet(ramBytesUsed);
            cacheSize.IncrementAndGet();
        }

        protected override void OnDocIdSetEviction(object readerCoreKey, int numEntries, long sumRamBytesUsed)
        {
            base.OnDocIdSetEviction(readerCoreKey, numEntries, sumRamBytesUsed);
            ramBytesUsage.AddAndGet(-sumRamBytesUsed);
            cacheSize.AddAndGet(-numEntries);
        }

        protected override void OnClear()
        {
            base.OnClear();
            ramBytesUsage.Set(0);
            cacheSize.Set(0);
        }

        private readonly int maxSize;
        private readonly long maxRamBytesUsed;
        private readonly System.Predicate<Lucene.Index.LeafReaderContext> leavesToCache;
        private readonly float skipCacheFactor;
        private readonly int numberOfPartitions;
        private readonly Lucene.Search.LRUQueryCache.CacheCleanUpParameters cacheCleanUpParameters;
        private readonly Dictionary<IndexReader.CacheKey, int> indexId;
        private readonly AtomicInt64 hitCount1;
        private readonly AtomicInt64 hitCount2;
        private readonly AtomicInt64 missCount1;
        private readonly AtomicInt64 missCount2;
        private readonly AtomicInt64 ramBytesUsage;
        private readonly AtomicInt64 cacheSize;
        public AnonymousLRUQueryCache(int maxSize, long maxRamBytesUsed, System.Predicate<Lucene.Index.LeafReaderContext> leavesToCache, float skipCacheFactor, int numberOfPartitions, Lucene.Search.LRUQueryCache.CacheCleanUpParameters cacheCleanUpParameters, Dictionary<IndexReader.CacheKey, int> indexId, AtomicInt64 hitCount1, AtomicInt64 hitCount2, AtomicInt64 missCount1, AtomicInt64 missCount2, AtomicInt64 ramBytesUsage, AtomicInt64 cacheSize) : base(maxSize, maxRamBytesUsed, leavesToCache, skipCacheFactor, numberOfPartitions, cacheCleanUpParameters)
        {
            this.cacheCleanUpParameters = cacheCleanUpParameters;
            this.indexId = indexId;
            this.hitCount1 = hitCount1;
            this.hitCount2 = hitCount2;
            this.missCount1 = missCount1;
            this.missCount2 = missCount2;
            this.ramBytesUsage = ramBytesUsage;
            this.cacheSize = cacheSize;
        }
    }

    public virtual void TestUseRewrittenQueryAsCacheKey()
    {
        Query expectedCacheKey = new TermQuery(new Term("foo", "bar"));
        BooleanQuery.Builder query = new BooleanQuery.Builder();
        query.Add(new BoostQuery(expectedCacheKey, 42F), Occur.MUST);
        LRUQueryCache queryCache = new LRUQueryCache(1000000, 10000000, ((_) => Random().NextBoolean()), Float.POSITIVE_INFINITY);
        Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir);
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(new StringField("foo", "bar", Field.Store.YES));
        w.AddDocument(doc);
        w.Commit();
        IndexReader reader = w.GetReader();
        IndexSearcher searcher = NewSearcher(reader);
        w.Dispose();
        QueryCachingPolicy policy = new AnonymousQueryCachingPolicy3(expectedCacheKey);
        searcher.SetQueryCache(queryCache);
        searcher.SetQueryCachingPolicy(policy);
        searcher.Search(query.Build(), DummyTotalHitCountCollector.CreateManager());
        reader.Dispose();
        dir.Dispose();
        queryCache.Dispose();
    }

    private sealed class AnonymousQueryCachingPolicy3 : QueryCachingPolicy
    {
        public bool ShouldCache(Query query)
        {
            AssertEquals(expectedCacheKey, query);
            return true;
        }

        public void OnUse(Query query)
        {
            AssertEquals(expectedCacheKey, query);
        }

        private readonly Query expectedCacheKey;
        public AnonymousQueryCachingPolicy3(Query expectedCacheKey)
        {
            this.expectedCacheKey = expectedCacheKey;
        }
    }

    public virtual void TestBooleanQueryCachesSubClauses()
    {
        Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir);
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(new StringField("foo", "bar", Field.Store.YES));
        doc.Add(new StringField("foo", "quux", Field.Store.YES));
        w.AddDocument(doc);
        w.Commit();
        IndexReader reader = w.GetReader();
        IndexSearcher searcher = NewSearcher(reader);
        w.Dispose();
        LRUQueryCache queryCache = new LRUQueryCache(1000000, 10000000, ((_) => true), Float.POSITIVE_INFINITY);
        searcher.SetQueryCache(queryCache);
        searcher.SetQueryCachingPolicy(ALWAYS_CACHE);
        BooleanQuery.Builder bq = new BooleanQuery.Builder();
        TermQuery must = new TermQuery(new Term("foo", "bar"));
        TermQuery filter = new TermQuery(new Term("foo", "quux"));
        TermQuery mustNot = new TermQuery(new Term("foo", "foo"));
        bq.Add(must, Occur.MUST);
        bq.Add(filter, Occur.FILTER);
        bq.Add(mustNot, Occur.MUST_NOT);
        // same bq but with FILTER instead of MUST
        BooleanQuery.Builder bq2 = new BooleanQuery.Builder();
        bq2.Add(must, Occur.FILTER);
        bq2.Add(filter, Occur.FILTER);
        bq2.Add(mustNot, Occur.MUST_NOT);
        AssertEquals(Collections.EmptySet<Query>(), new HashSet<Query>(queryCache.CachedQueries()));
        searcher.Search(bq.Build(), 1);
        AssertEquals(new HashSet<Query>(DummyArrays.AsList(filter, mustNot)), new HashSet<Query>(queryCache.CachedQueries()));
        queryCache.Clear();
        AssertEquals(Collections.EmptySet<Query>(), new HashSet<Query>(queryCache.CachedQueries()));
        searcher.Search(new ConstantScoreQuery(bq.Build()), 1);
        AssertEquals(new HashSet<Query>(DummyArrays.AsList<Query>(bq2.Build(), must, filter, mustNot)), new HashSet<Query>(queryCache.CachedQueries()));
        reader.Dispose();
        dir.Dispose();
        queryCache.Dispose();
    }

    public virtual void TestCachePopulationUsesLeafCollectorCollectRange()
    {
        LRUQueryCache queryCache = new LRUQueryCache(1000000, long.MaxValue, ((_) => true), Float.POSITIVE_INFINITY);
        int maxDoc = Random().NextInt(100, 1000000);
        int minDocId = Random().NextInt(0, maxDoc - 1);
        int maxDocId = Random().NextInt(minDocId + 1, maxDoc);
        LRUQueryCache.CacheAndCount cacheAndCount = queryCache.CacheImpl(new AnonymousBulkScorer(minDocId, maxDocId), 1000000);
        AssertEquals(maxDocId - minDocId, cacheAndCount.Count());
        DocIdSetIterator iterator = cacheAndCount.GetEnumerator();
        AssertEquals(minDocId, iterator.Advance(0));
        // docIDRunEnd may return a prefix of the run
        int runEnd = iterator.DocIDRunEnd();
        while (runEnd < maxDocId)
        {
            AssertEquals(runEnd, iterator.Advance(runEnd));
            runEnd = iterator.DocIDRunEnd();
        }

        AssertEquals(maxDocId, runEnd);
        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, iterator.Advance(maxDocId));
        queryCache.Dispose();
    }

    private sealed class AnonymousBulkScorer : BulkScorer
    {
        private readonly int minDocId;
        private readonly int maxDocId;

        public AnonymousBulkScorer(int minDocId, int maxDocId)
        {
            this.minDocId = minDocId;
            this.maxDocId = maxDocId;
        }

        public override int Score(LeafCollector collector, Bits acceptDocs, int min, int max)
        {
            collector.CollectRange(minDocId, maxDocId);
            return max;
        }

        public override long Cost()
        {
            return maxDocId - minDocId;
        }
    }

    public virtual void TestQuerySizeBytesAreCached()
    {
        using (Lucene.Store.Directory dir = NewDirectory())
        using (RandomIndexWriter w = new RandomIndexWriter(Random(), dir))
        {
            Lucene.Document.Document doc = new Lucene.Document.Document();
            doc.Add(new StringField("foo", "bar", Field.Store.YES));
            doc.Add(new StringField("foo", "quux", Field.Store.YES));
            w.AddDocument(doc);
            w.Commit();
            IndexReader reader = w.GetReader();
            IndexSearcher searcher = NewSearcher(reader);
            LRUQueryCache queryCache = new LRUQueryCache(1000000, 10000000, ((_) => true), Float.POSITIVE_INFINITY);
            searcher.SetQueryCache(queryCache);
            searcher.SetQueryCachingPolicy(ALWAYS_CACHE);
            StringBuilder sb = new StringBuilder();
            sb.Append("a".Repeat(100));
            string term = sb.ToString();
            TermQuery termQuery = new TermQuery(new Term("foo", term));
            LRUQueryCache.QueryCacheKey queryCacheKey = new LRUQueryCache.QueryCacheKey(reader.GetReaderCacheHelper().GetKey(), termQuery);
            long expectedQueryInBytes = queryCacheKey.RamBytesUsed();
            searcher.Search(new ConstantScoreQuery(termQuery), 1);
            Dictionary<LRUQueryCache.QueryCacheKey, LRUQueryCache.QueryMetadata> map = queryCache.GetUniqueQueries();
            AssertEquals(1, map.Count);
            long actualBytes = map.Values().GetEnumerator().Next().queryRamBytesUsed;
            AssertEquals(expectedQueryInBytes, actualBytes);
            reader.Dispose();
            queryCache.Dispose();
        }
    }

    public virtual void TestCacheRamBytesWithALargeTermQuery()
    {
        using (Lucene.Store.Directory dir = NewDirectory())
        using (RandomIndexWriter w = new RandomIndexWriter(Random(), dir))
        {
            Lucene.Document.Document doc = new Lucene.Document.Document();
            doc.Add(new StringField("foo", "bar", Field.Store.YES));
            doc.Add(new StringField("foo", "quux", Field.Store.YES));
            w.AddDocument(doc);
            w.Commit();
            IndexReader reader = w.GetReader();
            IndexSearcher searcher = NewSearcher(reader);
            LRUQueryCache queryCache = new LRUQueryCache(1000000, 10000000, ((_) => true), Float.POSITIVE_INFINITY);
            searcher.SetQueryCache(queryCache);
            searcher.SetQueryCachingPolicy(ALWAYS_CACHE);
            StringBuilder sb = new StringBuilder();
            // Create a large string for the field value so it certainly exceeds the default query size we
            // use ie 1024 bytes.
            sb.Append("a".Repeat(1200));
            string longTerm = sb.ToString();
            TermQuery must = new TermQuery(new Term("foo", longTerm));
            long queryInBytes = RamUsageEstimator.SizeOf(must, 32);
            AssertTrue(queryInBytes > QUERY_DEFAULT_RAM_BYTES_USED);
            searcher.Search(new ConstantScoreQuery(must), 1);
            AssertEquals(1, queryCache.CachedQueries().Count);
            AssertTrue(queryCache.RamBytesUsed() >= queryInBytes);
            reader.Dispose();
            queryCache.Dispose();
        }
    }

    private static Term RandomTerm()
    {
        string term = RandomPicks.RandomFrom(Random(), DummyArrays.AsList("foo", "bar", "baz"));
        return new Term("foo", term);
    }

    private static Query BuildRandomQuery(int level)
    {
        if (level == 10)
        {
            // at most 10 levels
            return MatchAllDocsQuery.INSTANCE;
        }

        switch (Random().NextInt(6))
        {
            case 0:
                return new TermQuery(RandomTerm());
            case 1:
                BooleanQuery.Builder bq = new BooleanQuery.Builder();
                int numClauses = TestUtil.NextInt(Random(), 1, 3);
                int numShould = 0;
                for (int i = 0; i < numClauses; ++i)
                {
                    Lucene.Search.BooleanClause.Occur occur = RandomPicks.RandomFrom(Random(), Enum.GetValues<Occur>());
                    bq.Add(BuildRandomQuery(level + 1), occur);
                    if (occur == Occur.SHOULD)
                    {
                        numShould++;
                    }
                }

                bq.SetMinimumNumberShouldMatch(TestUtil.NextInt(Random(), 0, numShould));
                return bq.Build();
            case 2:
                Term t1 = RandomTerm();
                Term t2 = RandomTerm();
                PhraseQuery pq = new PhraseQuery(Random().NextInt(2), t1.Field(), t1.Bytes(), t2.Bytes());
                return pq;
            case 3:
                return MatchAllDocsQuery.INSTANCE;
            case 4:
                return new ConstantScoreQuery(BuildRandomQuery(level + 1));
            case 5:
                IList<Query> disjuncts = new List<Query>();
                int numQueries = TestUtil.NextInt(Random(), 1, 3);
                for (int i = 0; i < numQueries; ++i)
                {
                    disjuncts.Add(BuildRandomQuery(level + 1));
                }

                return new DisjunctionMaxQuery(disjuncts, Random().NextFloat());
            default:
                throw new InvalidOperationException();
                break;
        }
    }

    public virtual void TestRandom()
    {
        Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir);
        Lucene.Document.Document doc = new Lucene.Document.Document();
        TextField f = new TextField("foo", "foo", Field.Store.NO);
        doc.Add(f);
        w.AddDocument(doc);
        IndexReader reader = w.GetReader();
        int maxSize;
        long maxRamBytesUsed;
        int iters;
        if (TEST_NIGHTLY)
        {
            maxSize = TestUtil.NextInt(Random(), 1, 10000);
            maxRamBytesUsed = TestUtil.NextLong(Random(), 1, 5000000);
            iters = AtLeast(20000);
        }
        else
        {
            maxSize = TestUtil.NextInt(Random(), 1, 1000);
            maxRamBytesUsed = TestUtil.NextLong(Random(), 1, 500000);
            iters = AtLeast(2000);
        }

        // Also checks that onQueryCache and onQueryEviction fire once per distinct query

        QueryCallbackRecordingCache queryCache = new QueryCallbackRecordingCache(maxSize, maxRamBytesUsed, _ => Random().NextBoolean());
        IndexSearcher uncachedSearcher = null;
        IndexSearcher cachedSearcher = null;
        for (int i = 0; i < iters; ++i)
        {
            if (i == 0 || Random().NextInt(100) == 1)
            {
                reader.Dispose();
                f.SetStringValue(RandomPicks.RandomFrom(Random(), DummyArrays.AsList("foo", "bar", "bar baz")));
                w.AddDocument(doc);
                if (Random().NextBoolean())
                {
                    w.DeleteDocuments(BuildRandomQuery(0));
                }

                reader = w.GetReader();
                uncachedSearcher = NewSearcher(reader);
                uncachedSearcher.SetQueryCache(null);
                cachedSearcher = NewSearcher(reader);
                cachedSearcher.SetQueryCache(queryCache);
                cachedSearcher.SetQueryCachingPolicy(ALWAYS_CACHE);
            }

            Query q = BuildRandomQuery(0);
            /*
             * Counts are the same. If the query has already been cached
             * this'll use the O(1) Weight#count method.
             */
            AssertEquals(uncachedSearcher.Count(q), cachedSearcher.Count(q));
            /*
             * Just to make sure we can iterate every time also check that the
             * same docs are returned in the same order.
             */
            int size = 1 + Random().NextInt(1000);
            CheckHits.CheckEqual(q, uncachedSearcher.Search(q, size).scoreDocs, cachedSearcher.Search(q, size).scoreDocs);
            if (Rarely())
            {
                queryCache.AssertConsistent();
                queryCache.AssertLiveQueriesMatchCache();
            }
        }

        queryCache.AssertConsistent();
        queryCache.AssertLiveQueriesMatchCache();
        w.Dispose();
        reader.Dispose();
        dir.Dispose();
        // All segments are closed now, so cleaning up evicts every remaining query
        queryCache.CleanUp();
        AssertEquals(0, queryCache.GetCacheSize());
        AssertEquals(queryCache.queryCacheCalls.Count, queryCache.queryEvictionCalls.Count);
        queryCache.AssertLiveQueriesMatchCache();
        queryCache.AssertConsistent();
        queryCache.Dispose();
    }

    private class BadQuery : Query
    {
        // an array so that clone keeps the reference
        internal int[] i = new int[]
        {
            42
        };
        public override Weight CreateWeight(IndexSearcher searcher, ScoreMode scoreMode, float boost)
        {
            return new AnonymousConstantScoreWeight1(this, boost);
        }

        private sealed class AnonymousConstantScoreWeight1 : ConstantScoreWeight
        {
            public AnonymousConstantScoreWeight1(Query query, float score) : base(query, score)
            {
            }

            public override ScorerSupplier ScorerSupplier(LeafReaderContext context)
            {
                return null;
            }

            public override bool IsCacheable(LeafReaderContext ctx)
            {
                return true;
            }
        }

        public override void Visit(QueryVisitor visitor)
        {
        }

        public override string ToString(string field)
        {
            return "BadQuery";
        }

        public override int GetHashCode()
        {
            return ClassHash() ^ i[0];
        }

        public override bool Equals(Query other)
        {
            return SameClassAs(other) && i[0] == ((BadQuery)(other)).i[0];
        }
    }

    [AwaitsFix(bugUrl: "https://issues.apache.org/jira/browse/LUCENE-7604")]
    public virtual void TestDetectMutatedQueries()
    {
        Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir);
        w.AddDocument(new Lucene.Document.Document());
        IndexReader reader = w.GetReader();
        // size of 1 so that 2nd query evicts from the cache
        LRUQueryCache queryCache = new LRUQueryCache(1, 10000, ((_) => true), Float.POSITIVE_INFINITY);
        IndexSearcher searcher = NewSearcher(reader);
        searcher.SetQueryCache(queryCache);
        searcher.SetQueryCachingPolicy(ALWAYS_CACHE);
        BadQuery query = new BadQuery();
        searcher.Search(query, DummyTotalHitCountCollector.CreateManager());
        // change the hashCode!
        query.i[0] += 1;
        try
        {
            // trigger an eviction
            searcher.Search(MatchAllDocsQuery.INSTANCE, DummyTotalHitCountCollector.CreateManager());
            Fail();
        }
        catch (ConcurrentModificationException _)
        {
        }
        catch (Exception e)
        {
            // expected: wrapped when executor is in use
            Exception cause = e.GetCause();
            AssertTrue(cause is ExecutionException);
            AssertTrue(cause.GetCause() is ConcurrentModificationException);
        }

        IOUtils.Dispose(w, reader, dir, queryCache);
    }

    public virtual void TestRefuseToCacheTooLargeEntries()
    {
        Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir);
        for (int i = 0; i < 100; ++i)
        {
            w.AddDocument(new Lucene.Document.Document());
        }

        IndexReader reader = w.GetReader();
        // size of 1 byte
        LRUQueryCache queryCache = new LRUQueryCache(1, 1, ((_) => Random().NextBoolean()), Float.POSITIVE_INFINITY);
        IndexSearcher searcher = NewSearcher(reader);
        searcher.SetQueryCache(queryCache);
        searcher.SetQueryCachingPolicy(ALWAYS_CACHE);
        searcher.Count(MatchAllDocsQuery.INSTANCE);
        AssertEquals(0, queryCache.GetCacheCount());
        AssertEquals(0, queryCache.GetEvictionCount());
        reader.Dispose();
        w.Dispose();
        dir.Dispose();
        queryCache.Dispose();
    }

    /// <summary>
    /// Tests CachingWrapperWeight.scorer() propagation of {@link QueryCachingPolicy#onUse(Query)} when
    /// the first segment is skipped.
    /// 
    /// <p>#f:foo #f:bar causes all frequencies to increment #f:bar #f:foo does not increment the
    /// frequency for f:foo
    /// </summary>
    public virtual void TestOnUseWithRandomFirstSegmentSkipping()
    {
        using (Lucene.Store.Directory directory = NewDirectory())
        {
            using (RandomIndexWriter indexWriter = new RandomIndexWriter(Random(), directory, NewIndexWriterConfig().SetMergePolicy(NoMergePolicy.INSTANCE)))
            {
                Lucene.Document.Document doc = new Lucene.Document.Document();
                doc.Add(new StringField("f", "bar", Field.Store.NO));
                indexWriter.AddDocument(doc);
                if (Random().NextBoolean())
                {
                    indexWriter.GetReader().Dispose();
                }

                doc = new Lucene.Document.Document();
                doc.Add(new StringField("f", "foo", Field.Store.NO));
                doc.Add(new StringField("f", "bar", Field.Store.NO));
                indexWriter.AddDocument(doc);
                indexWriter.Commit();
            }

            using (IndexReader indexReader = DirectoryReader.Open(directory))
            {
                FrequencyCountingPolicy policy = new FrequencyCountingPolicy();
                IndexSearcher indexSearcher = new IndexSearcher(indexReader);
                LRUQueryCache queryCache = new LRUQueryCache(100, 10240, ((_) => Random().NextBoolean()), Float.POSITIVE_INFINITY);
                indexSearcher.SetQueryCache(queryCache);
                indexSearcher.SetQueryCachingPolicy(policy);
                Query foo = new TermQuery(new Term("f", "foo"));
                Query bar = new TermQuery(new Term("f", "bar"));
                BooleanQuery.Builder query = new BooleanQuery.Builder();
                if (Random().NextBoolean())
                {
                    query.Add(foo, Occur.FILTER);
                    query.Add(bar, Occur.FILTER);
                }
                else
                {
                    query.Add(bar, Occur.FILTER);
                    query.Add(foo, Occur.FILTER);
                }

                indexSearcher.Search(query.Build(), DummyTotalHitCountCollector.CreateManager());
                AssertEquals(1, policy.Frequency(query.Build()));
                AssertEquals(1, policy.Frequency(foo));
                AssertEquals(1, policy.Frequency(bar));
                queryCache.Dispose();
            }
        }
    }

    private class FrequencyCountingPolicy : QueryCachingPolicy
    {
        private readonly Dictionary<Query, AtomicInt32> counts = new Dictionary<Query, AtomicInt32>();
        public virtual int Frequency(Query query)
        {
            AtomicInt32 count;
            lock (counts)
            {
                counts.TryGetValue(query, out count);
            }

            return count is null ? 0 : count.Get();
        }

        public virtual void OnUse(Query query)
        {
            AtomicInt32 count;
            lock (counts)
            {
                count = counts.ComputeIfAbsent(query, ((_) => new AtomicInt32()));
            }

            count.IncrementAndGet();
        }

        public virtual bool ShouldCache(Query query)
        {
            return true;
        }
    }

    private class WeightWrapper : FilterWeight
    {
        private readonly AtomicBoolean scorerCalled;
        private readonly AtomicBoolean bulkScorerCalled;
        public WeightWrapper(Weight @in, AtomicBoolean scorerCalled, AtomicBoolean bulkScorerCalled) : base(@in)
        {
            this.scorerCalled = scorerCalled;
            this.bulkScorerCalled = bulkScorerCalled;
        }

        public override ScorerSupplier ScorerSupplier(LeafReaderContext context)
        {
            var scorerSupplier = @in.ScorerSupplier(context);
            if (scorerSupplier == null)
            {
                return null;
            }

            var scorer = scorerSupplier[long.MaxValue];
            return new AnonymousScorerSupplier(this, scorer, context);
        }

        private sealed class AnonymousScorerSupplier : ScorerSupplier
        {
            public override Scorer Get(long leadCost)
            {
                this.pclass.scorerCalled.Set(true);
                return scorer;
            }

            public override BulkScorer BulkScorer()
            {
                this.pclass.bulkScorerCalled.Set(true);
                return this.pclass.@in.BulkScorer(context);
            }

            public override long Cost()
            {
                return scorer.GetEnumerator().Cost();
            }

            private readonly WeightWrapper pclass;
            private readonly Search.Scorer scorer;
            private readonly LeafReaderContext context;
            public AnonymousScorerSupplier(WeightWrapper pclass, Search.Scorer scorer, LeafReaderContext context)
            {
                this.pclass = pclass;
                this.scorer = scorer;
                this.context = context;
            }
        }

        private readonly TestLRUQueryCache pclass;
    }

    public virtual void TestPropagateBulkScorer()
    {
        Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir);
        w.AddDocument(new Lucene.Document.Document());
        IndexReader reader = w.GetReader();
        w.Dispose();
        IndexSearcher searcher = NewSearcher(reader);
        LeafReaderContext leaf = searcher.GetIndexReader().Leaves()[0];
        AtomicBoolean scorerCalled = new AtomicBoolean();
        AtomicBoolean bulkScorerCalled = new AtomicBoolean();
        LRUQueryCache cache = new LRUQueryCache(1, long.MaxValue, ((_) => true), Float.POSITIVE_INFINITY);
        // test that the bulk scorer is propagated when a scorer should not be cached
        Weight weight = searcher.CreateWeight(MatchAllDocsQuery.INSTANCE, ScoreMode.COMPLETE_NO_SCORES, 1);
        weight = new WeightWrapper(weight, scorerCalled, bulkScorerCalled);
        weight = cache.DoCache(weight, NEVER_CACHE);
        weight.BulkScorer(leaf);
        AssertTrue(bulkScorerCalled.Get());
        AssertFalse(scorerCalled.Get());
        AssertEquals(0, cache.GetCacheCount());
        searcher.GetIndexReader().Dispose();
        dir.Dispose();
        cache.Dispose();
    }

    public virtual void TestEvictEmptySegmentCache()
    {
        Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir);
        w.AddDocument(new Lucene.Document.Document());
        Lucene.Index.DirectoryReader reader = w.GetReader();
        IndexSearcher searcher = NewSearcher(reader);
        ScheduledThreadPoolExecutor scheduledThreadPoolExecutor = new ScheduledThreadPoolExecutor(1, new DefaultCleanUpThreadFactory());
        LRUQueryCache.CacheCleanUpParameters cacheCleanUpParameters = new LRUQueryCache.CacheCleanUpParameters(1000000, scheduledThreadPoolExecutor);
        LRUQueryCache queryCache = new AnonymousLRUQueryCache1(2 * reader.Leaves().Count, 100000, ((_) => true), Float.POSITIVE_INFINITY, 1, cacheCleanUpParameters);
        searcher.SetQueryCache(queryCache);
        searcher.SetQueryCachingPolicy(ALWAYS_CACHE);
        Query query = new DummyQuery();
        searcher.Count(query);
        AssertEquals(Collections.SingletonList(query), queryCache.CachedQueries());
        queryCache.ClearQuery(query);
        // make sure this does not trigger eviction of segment caches with no entries
        reader.Dispose();
        w.Dispose();
        dir.Dispose();
        queryCache.Dispose();
    }

    private sealed class AnonymousLRUQueryCache1 : LRUQueryCache
    {
        public AnonymousLRUQueryCache1(int maxSize, long maxRamBytesUsed, Predicate<LeafReaderContext> leavesToCache, float skipCacheFactor, int numberOfPartitions, CacheCleanUpParameters cacheCleanUpParameters) : base(maxSize, maxRamBytesUsed, leavesToCache, skipCacheFactor, numberOfPartitions, cacheCleanUpParameters)
        {
        }

        protected override void OnDocIdSetEviction(object readerCoreKey, int numEntries, long sumRamBytesUsed)
        {
            base.OnDocIdSetEviction(readerCoreKey, numEntries, sumRamBytesUsed);
            AssertTrue(numEntries > 0);
        }
    }

    public virtual void TestMinSegmentSizePredicate()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriterConfig iwc = new Lucene.Index.IndexWriterConfig().SetMergePolicy(NoMergePolicy.INSTANCE);
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, iwc);
        Action<int> newSegment = ((numDocs) =>
        {
            try
            {
                for (int i = 0; i < numDocs; i++)
                {
                    w.AddDocument(new Lucene.Document.Document());
                }

                w.Flush();
            }
            catch (System.IO.IOException e)
            {
                throw new System.IO.IOException(nameof(IOException), e);
            }
        });
        newSegment.Accept(1);
        newSegment.Accept(4);
        newSegment.Accept(10);
        newSegment.Accept(35);
        int numLargeSegments = RandomNumbers.RandomIntBetween(Random(), 2, 40);
        for (int i = 0; i < numLargeSegments; i++)
        {
            newSegment.Accept(RandomNumbers.RandomIntBetween(Random(), 50, 55));
        }

        Lucene.Index.DirectoryReader reader = DirectoryReader.Open(w);
        for (int i = 0; i < 3; i++)
        {
            var predicate = new LRUQueryCache.MinSegmentSizePredicate(RandomNumbers.RandomIntBetween(Random(), 1, int.MaxValue));
            AssertFalse(predicate.Test(reader.Leaves()[i]));
        }

        for (int i = 3; i < reader.Leaves().Count; i++)
        {
            var leaf = reader.Leaves()[i];
            var small = new LRUQueryCache.MinSegmentSizePredicate(RandomNumbers.RandomIntBetween(Random(), 60, int.MaxValue));
            AssertFalse(small.Test(leaf));
            var big = new LRUQueryCache.MinSegmentSizePredicate(RandomNumbers.RandomIntBetween(Random(), 10, 30));
            AssertTrue(big.Test(leaf));
        }

        reader.Dispose();
        w.Dispose();
        dir.Dispose();
    }

    // a reader whose sole purpose is to not be cacheable
    private class DummyDirectoryReader : FilterDirectoryReader
    {
        public DummyDirectoryReader(Lucene.Index.DirectoryReader @in) : base(@in, new AnonymousLuceneIndexFilterDirectoryReaderSubReaderWrapper())
        {
        }

        private sealed class AnonymousFilterLeafReader : FilterLeafReader
        {
            public AnonymousFilterLeafReader(LeafReader @in) : base(@in)
            {
            }

            public override CacheHelper GetCoreCacheHelper()
            {
                return null;
            }

            public override CacheHelper GetReaderCacheHelper()
            {
                return null;
            }
        }

        private sealed class AnonymousLuceneIndexFilterDirectoryReaderSubReaderWrapper : Lucene.Index.FilterDirectoryReader.SubReaderWrapper
        {
            public override LeafReader Wrap(LeafReader reader)
            {
                return new AnonymousFilterLeafReader(reader);
            }
        }

        protected override Lucene.Index.DirectoryReader DoWrapDirectoryReader(Lucene.Index.DirectoryReader @in)
        {
            return new DummyDirectoryReader(@in);
        }

        public override CacheHelper GetReaderCacheHelper()
        {
            return null;
        }
    }

    public virtual void TestReaderNotSuitedForCaching()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig().SetMergePolicy(NoMergePolicy.INSTANCE);
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir, iwc);
        w.AddDocument(new Lucene.Document.Document());
        Lucene.Index.DirectoryReader reader = new DummyDirectoryReader(w.GetReader());
        IndexSearcher searcher = NewSearcher(reader);
        searcher.SetQueryCachingPolicy(ALWAYS_CACHE);
        // don't cache if the reader does not expose a cache helper
        AssertNull(reader.Leaves()[0].Reader().GetCoreCacheHelper());
        LRUQueryCache cache = new LRUQueryCache(2, 10000, ((_) => true), Float.POSITIVE_INFINITY);
        searcher.SetQueryCache(cache);
        AssertEquals(0, searcher.Count(new DummyQuery()));
        AssertEquals(0, cache.GetCacheCount());
        reader.Dispose();
        w.Dispose();
        dir.Dispose();
        cache.Dispose();
    }

    /// <summary>
    /// Tests that we can override {@link LRUQueryCache#tryPopulateCache} to skip caching when multiple
    /// threads concurrently attempt to cache the same segment for the same query.
    /// </summary>
    public virtual void TestSkipCacheIfOngoing()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriterConfig iwc = new Lucene.Index.IndexWriterConfig();
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, iwc);
        int numThreads = RandomNumbers.RandomIntBetween(Random(), 2, 6);
        int numDocs = numThreads * 100;
        for (int i = 0; i < numDocs; i++)
        {
            var doc = new Lucene.Document.Document();
            doc.Add(new StringField("doc", Convert.ToString(i), Field.Store.NO));
            w.AddDocument(doc);
        }

        Lucene.Index.DirectoryReader reader = DirectoryReader.Open(w);
        AssertThat(reader.Leaves(), HasSize(1));
        LeafReaderContext singleLeaf = reader.Leaves()[0];
        AtomicInt32 visited = new AtomicInt32(0);
        Weight weight = new AnonymousConstantScoreWeight2(MatchAllDocsQuery.INSTANCE, 1.0F, numDocs, visited);
        CountDownLatch latch = new CountDownLatch(numThreads);
        LRUQueryCache cache = new AnonymousLRUQueryCache2(2, 10000, ((_) => true), Float.POSITIVE_INFINITY, latch);
        Weight cachingWeight = cache.DoCache(weight, ALWAYS_CACHE);
        ThreadWrapper[] threads = new ThreadWrapper[numThreads];
        for (int t = 0; t < numThreads; t++)
        {
            int from = t * 100;
            int to = Math.Min(from + 100, numDocs);
            threads[t] = new ThreadWrapper((() =>
            {
                try
                {
                    BulkScorer bulkScorer = cachingWeight.ScorerSupplier(singleLeaf).BulkScorer();
                    bulkScorer.Score(new AnonymousLeafCollector(), null, from, to);
                }
                catch (Exception e)
                {
                    throw new InvalidOperationException(e.Message, e);
                }
            }));
            threads[t].Start();
        }

        foreach (ThreadWrapper thread in threads)
        {
            thread.Join();
        }

        AssertThat(visited.Get(), LessThanOrEqualTo(numThreads * 100 + numDocs));
        reader.Dispose();
        w.Dispose();
        dir.Dispose();
    }

    internal class TrackingScorer : Scorer
    {
        internal readonly Scorer scorer;
        private readonly int numDocs;
        private readonly AtomicInt32 visited;
        internal TrackingScorer(Scorer scorer, int numDocs, AtomicInt32 visited)
        {
            this.scorer = scorer;
            this.numDocs = numDocs;
            this.visited = visited;
        }

        public override int DocID()
        {
            return scorer.DocID();
        }

        public override DocIdSetIterator GetEnumerator()
        {
            DocIdSetIterator disi = scorer.GetEnumerator();
            return new AnonymousDocIdSetIterator(disi, numDocs, visited);
        }

        private sealed class AnonymousDocIdSetIterator : DocIdSetIterator
        {
            public override int DocID()
            {
                return disi.DocID();
            }

            public override int NextDoc()
            {
                int docId = disi.NextDoc();
                if (docId < numDocs)
                {
                    visited.IncrementAndGet();
                }

                return docId;
            }

            public override int Advance(int target)
            {
                int docId = disi.Advance(target);
                if (docId < numDocs)
                {
                    visited.IncrementAndGet();
                }

                return docId;
            }

            public override long Cost()
            {
                return disi.Cost();
            }

            private readonly DocIdSetIterator disi;
            private readonly int numDocs;
            private readonly AtomicInt32 visited;
            public AnonymousDocIdSetIterator(DocIdSetIterator disi, int numDocs, AtomicInt32 visited)
            {
                this.disi = disi;
                this.numDocs = numDocs;
                this.visited = visited;
            }
        }

        public override float GetMaxScore(int upTo)
        {
            return scorer.GetMaxScore(upTo);
        }

        public override float Score()
        {
            return scorer.Score();
        }
    }

    private sealed class AnonymousBulkScorer1 : BulkScorer
    {
        private readonly int numDocs;
        private readonly AtomicInt32 visited;

        public AnonymousBulkScorer1(int numDocs, AtomicInt32 visited)
        {
            this.numDocs = numDocs;
            this.visited = visited;
        }

        public override int Score(LeafCollector collector, Bits acceptDocs, int min, int max)
        {
            for (int doc = min; doc < max; doc++)
            {
                if (doc < numDocs)
                {
                    visited.IncrementAndGet();
                }
                else
                {
                    return DocIdSetIterator.NO_MORE_DOCS;
                }
            }

            return max;
        }

        public override long Cost()
        {
            return 0;
        }
    }

    private sealed class AnonymousScorerSupplier1 : ScorerSupplier
    {
        private readonly int numDocs;
        private readonly AtomicInt32 visited;

        public AnonymousScorerSupplier1(int numDocs, AtomicInt32 visited)
        {
            this.numDocs = numDocs;
            this.visited = visited;
        }

        public override Scorer Get(long leadCost)
        {
            Scorer scorer = ConstantScoreScorerSupplier.MatchAll(0F, ScoreMode.COMPLETE_NO_SCORES, numDocs)[leadCost];
            return new TrackingScorer(scorer, numDocs, visited);
        }

        public override BulkScorer BulkScorer()
        {
            return new AnonymousBulkScorer1(numDocs, visited);
        }

        public override long Cost()
        {
            return 0;
        }
    }

    private sealed class AnonymousConstantScoreWeight2 : ConstantScoreWeight
    {
        private readonly int numDocs;
        private readonly AtomicInt32 visited;

        public AnonymousConstantScoreWeight2(Query query, float score, int numDocs, AtomicInt32 visited) : base(query, score)
        {
            this.numDocs = numDocs;
            this.visited = visited;
        }

        public override ScorerSupplier ScorerSupplier(LeafReaderContext context)
        {
            return new AnonymousScorerSupplier1(numDocs, visited);
        }

        public override bool IsCacheable(LeafReaderContext ctx)
        {
            return true;
        }

        public override int Count(LeafReaderContext context)
        {
            return context.Reader().NumDocs();
        }
    }

    private sealed class AnonymousLRUQueryCache2 : LRUQueryCache
    {
        internal readonly AtomicBoolean populated = new AtomicBoolean(false);
        protected override CacheAndCount TryPopulateCache(IndexReader.CacheHelper cacheKey, Weight weight, ScorerSupplier scorerSupplier, LeafReaderContext context)
        {
            try
            {
                latch.CountDown();
                AssertTrue(latch.Await(5, TimeUnit.SECONDS));
            }
            catch (Exception e)
            {
                throw new InvalidOperationException(e.Message, e);
            }

            if (populated.CompareAndSet(false, true))
            {
                return base.TryPopulateCache(cacheKey, weight, scorerSupplier, context);
            }
            else
            {
                return null;
            }
        }

        private readonly int maxSize;
        private readonly long maxRamBytesUsed;
        private readonly System.Predicate<Lucene.Index.LeafReaderContext> leavesToCache;
        private readonly float skipCacheFactor;
        private readonly CountDownLatch latch;
        public AnonymousLRUQueryCache2(int maxSize, long maxRamBytesUsed, System.Predicate<Lucene.Index.LeafReaderContext> leavesToCache, float skipCacheFactor, CountDownLatch latch) : base(maxSize, maxRamBytesUsed, leavesToCache, skipCacheFactor)
        {
            this.latch = latch;
        }
    }

    private sealed class AnonymousLeafCollector : LeafCollector
    {
        public void SetScorer(Scorable scorer)
        {
        }

        public void Collect(int doc)
        {
        }
    }

    // A query that returns null from Weight.getCacheHelper
    private class NoCacheQuery : Query
    {
        public override Weight CreateWeight(IndexSearcher searcher, ScoreMode scoreMode, float boost)
        {
            return new AnonymousWeight(this);
        }

        private sealed class AnonymousWeight : Weight
        {
            public AnonymousWeight(Query query) : base(query)
            {
            }

            public override Explanation Explain(LeafReaderContext context, int doc)
            {
                return null;
            }

            public override ScorerSupplier ScorerSupplier(LeafReaderContext context)
            {
                return null;
            }

            public override bool IsCacheable(LeafReaderContext ctx)
            {
                return false;
            }
        }

        public override void Visit(QueryVisitor visitor)
        {
        }

        public override string ToString(string field)
        {
            return "NoCacheQuery";
        }

        public override bool Equals(Query obj)
        {
            return SameClassAs(obj);
        }

        public override int GetHashCode()
        {
            return 0;
        }
    }

    public virtual void TestQueryNotSuitedForCaching()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig().SetMergePolicy(NoMergePolicy.INSTANCE);
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir, iwc);
        w.AddDocument(new Lucene.Document.Document());
        Lucene.Index.DirectoryReader reader = w.GetReader();
        IndexSearcher searcher = NewSearcher(reader);
        searcher.SetQueryCachingPolicy(ALWAYS_CACHE);
        LRUQueryCache cache = new LRUQueryCache(2, 10000, ((_) => true), Float.POSITIVE_INFINITY);
        searcher.SetQueryCache(cache);
        AssertEquals(0, searcher.Count(new NoCacheQuery()));
        AssertEquals(0, cache.GetCacheCount());
        // BooleanQuery wrapping an uncacheable query should also not be cached
        BooleanQuery bq = new BooleanQuery.Builder().Add(new NoCacheQuery(), Occur.MUST).Add(new TermQuery(new Term("field", "term")), Occur.MUST).Build();
        AssertEquals(0, searcher.Count(bq));
        AssertEquals(0, cache.GetCacheCount());
        reader.Dispose();
        w.Dispose();
        dir.Dispose();
        cache.Dispose();
    }

    private class DummyQuery2 : Query
    {
        internal readonly AtomicBoolean scorerCreated;
        internal DummyQuery2(AtomicBoolean scorerCreated)
        {
            this.scorerCreated = scorerCreated;
        }

        public override Weight CreateWeight(IndexSearcher searcher, ScoreMode scoreMode, float boost)
        {
            return new AnonymousConstantScoreWeight3(this, boost, scoreMode);
        }

        private sealed class AnonymousScorerSupplier2 : ScorerSupplier
        {
            public override Scorer Get(long leadCost)
            {
                this.pclass.pclass.scorerCreated.Set(true);
                return scorer;
            }

            public override long Cost()
            {
                return 1;
            }

            private readonly AnonymousConstantScoreWeight3 pclass;
            private readonly ConstantScoreScorer scorer;
            public AnonymousScorerSupplier2(AnonymousConstantScoreWeight3 pclass, ConstantScoreScorer scorer)
            {
                this.pclass = pclass;
                this.scorer = scorer;
            }
        }

        private sealed class AnonymousConstantScoreWeight3 : ConstantScoreWeight
        {
            public override bool IsCacheable(LeafReaderContext ctx)
            {
                return true;
            }

            public override ScorerSupplier ScorerSupplier(LeafReaderContext context)
            {
                var scorer = new ConstantScoreScorer(boost, scoreMode, DocIdSetIterator.All(1));
                return new AnonymousScorerSupplier2(this, scorer);
            }

            internal readonly DummyQuery2 pclass;
            private readonly float boost;
            private readonly ScoreMode scoreMode;
            public AnonymousConstantScoreWeight3(DummyQuery2 query, float boost, ScoreMode scoreMode) : base(query, boost)
            {
                this.pclass = query;
                this.boost = boost;
                this.scoreMode = scoreMode;
            }
        }

        public override void Visit(QueryVisitor visitor)
        {
        }

        public override bool Equals(Query other)
        {
            return SameClassAs(other);
        }

        public override int GetHashCode()
        {
            return 0;
        }

        public override string ToString(string field)
        {
            return "DummyQuery2";
        }
    }

    public virtual void TestPropagatesScorerSupplier()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig().SetMergePolicy(NoMergePolicy.INSTANCE);
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir, iwc);
        w.AddDocument(new Lucene.Document.Document());
        Lucene.Index.DirectoryReader reader = w.GetReader();
        IndexSearcher searcher = NewSearcher(reader);
        searcher.SetQueryCachingPolicy(NEVER_CACHE);
        LRUQueryCache cache = new LRUQueryCache(1, 1000);
        searcher.SetQueryCache(cache);
        AtomicBoolean scorerCreated = new AtomicBoolean(false);
        Query query = new DummyQuery2(scorerCreated);
        Weight weight = searcher.CreateWeight(searcher.Rewrite(query), ScoreMode.COMPLETE_NO_SCORES, 1);
        ScorerSupplier supplier = weight.ScorerSupplier(searcher.GetIndexReader().Leaves()[0]);
        AssertFalse(scorerCreated.Get());
        Scorer dummy = supplier[Random().NextLong() & 0x7FFFFFFFFFFFFFFFL];
        AssertTrue(scorerCreated.Get());
        reader.Dispose();
        w.Dispose();
        dir.Dispose();
        cache.Dispose();
    }

    internal class DVCacheQuery : Query
    {
        internal readonly string field;
        internal AtomicInt32 scorerCreatedCount = new AtomicInt32(0);
        internal DVCacheQuery(string field)
        {
            this.field = field;
        }

        public override string ToString(string field)
        {
            return "DVCacheQuery";
        }

        public override bool Equals(Query obj)
        {
            return SameClassAs(obj);
        }

        public override int GetHashCode()
        {
            return 0;
        }

        public override Weight CreateWeight(IndexSearcher searcher, ScoreMode scoreMode, float boost)
        {
            return new AnonymousConstantScoreWeight4(this, 1, this, scoreMode);
        }

        private sealed class AnonymousScorerSupplier3 : ScorerSupplier
        {
            public override Scorer Get(long leadCost)
            {
                this.pclass.pclass.scorerCreatedCount.IncrementAndGet();
                return new ConstantScoreScorer(1, scoreMode, DocIdSetIterator.All(context.Reader().MaxDoc()));
            }

            public override long Cost()
            {
                return context.Reader().MaxDoc();
            }

            private readonly AnonymousConstantScoreWeight4 pclass;
            private readonly LeafReaderContext context;
            private readonly ScoreMode scoreMode;
            public AnonymousScorerSupplier3(AnonymousConstantScoreWeight4 pclass, LeafReaderContext context, ScoreMode scoreMode)
            {
                this.pclass = pclass;
                this.context = context;
                this.scoreMode = scoreMode;
            }
        }

        private sealed class AnonymousConstantScoreWeight4 : ConstantScoreWeight
        {
            public override ScorerSupplier ScorerSupplier(LeafReaderContext context)
            {
                return new AnonymousScorerSupplier3(this, context, scoreMode);
            }

            public override bool IsCacheable(LeafReaderContext ctx)
            {
                return DocValues.IsCacheable(ctx, this.pclass.field);
            }

            private readonly float score;
            internal readonly DVCacheQuery pclass;
            private readonly ScoreMode scoreMode;
            public AnonymousConstantScoreWeight4(Lucene.Search.Query query, float score, DVCacheQuery pclass, ScoreMode scoreMode) : base(query, score)
            {
                this.pclass = pclass;
                this.scoreMode = scoreMode;
            }
        }

        public override void Visit(QueryVisitor visitor)
        {
        }
    }

    public virtual void TestDocValuesUpdatesDontBreakCache()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig().SetMergePolicy(NoMergePolicy.INSTANCE);
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, iwc);
        w.AddDocument(new Lucene.Document.Document());
        w.Commit();
        Lucene.Index.DirectoryReader reader = DirectoryReader.Open(w);
        // IMPORTANT:
        // Don't use newSearcher(), because that will sometimes use an ExecutorService, and
        // we need to be single threaded to ensure that LRUQueryCache doesn't skip the cache
        // due to thread contention
        IndexSearcher searcher = new AssertingIndexSearcher(Random(), reader);
        searcher.SetQueryCachingPolicy(ALWAYS_CACHE);
        // 160 so that each partition(total 16 by default) can hold 10 keys at max.
        LRUQueryCache cache = new LRUQueryCache(160, 10000, ((_) => true), Float.POSITIVE_INFINITY, 1, null);
        searcher.SetQueryCache(cache);
        DVCacheQuery query = new DVCacheQuery("field");
        AssertEquals(1, searcher.Count(query));
        AssertEquals(1, query.scorerCreatedCount.Get());
        AssertEquals(1, searcher.Count(query));
        // should be cached
        AssertEquals(1, query.scorerCreatedCount.Get());
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(new NumericDocValuesField("field", 1));
        doc.Add(NewTextField("text", "text", Field.Store.NO));
        w.AddDocument(doc);
        reader.Dispose();
        reader = DirectoryReader.Open(w);
        searcher = new AssertingIndexSearcher(Random(), reader); // no newSearcher(reader) - see comment above
        searcher.SetQueryCachingPolicy(ALWAYS_CACHE);
        searcher.SetQueryCache(cache);
        AssertEquals(2, searcher.Count(query));
        // first segment cached
        AssertEquals(2, query.scorerCreatedCount.Get());
        reader.Dispose();
        reader = DirectoryReader.Open(w);
        searcher = new AssertingIndexSearcher(Random(), reader); // no newSearcher(reader) - see comment above
        searcher.SetQueryCachingPolicy(ALWAYS_CACHE);
        searcher.SetQueryCache(cache);
        AssertEquals(2, searcher.Count(query));
        // both segments cached
        AssertEquals(2, query.scorerCreatedCount.Get());
        w.UpdateNumericDocValue(new Term("text", "text"), "field", 2L);
        reader.Dispose();
        reader = DirectoryReader.Open(w);
        searcher = new AssertingIndexSearcher(Random(), reader); // no newSearcher(reader) - see comment above
        searcher.SetQueryCachingPolicy(ALWAYS_CACHE);
        searcher.SetQueryCache(cache);
        AssertEquals(2, searcher.Count(query));
        AssertEquals(3, query.scorerCreatedCount.Get()); // second segment no longer cached due to DV update
        AssertEquals(2, searcher.Count(query));
        // still no caching
        AssertEquals(4, query.scorerCreatedCount.Get());
        reader.Dispose();
        w.Dispose();
        dir.Dispose();
        cache.Dispose();
    }

    public virtual void TestQueryCacheSoftUpdate()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig().SetSoftDeletesField("soft_delete");
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, iwc);
        LRUQueryCache queryCache = new LRUQueryCache(10000, 1000 * 1000, ((_) => true), Float.POSITIVE_INFINITY);
        IndexSearcher.SetDefaultQueryCache(queryCache);
        IndexSearcher.SetDefaultQueryCachingPolicy(ALWAYS_CACHE);
        SearcherManager sm = new SearcherManager(w, new SearcherFactory());
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(new StringField("id", "1", Field.Store.YES));
        w.AddDocument(doc);
        doc = new Lucene.Document.Document();
        doc.Add(new StringField("id", "2", Field.Store.YES));
        w.AddDocument(doc);
        sm.MaybeRefreshBlocking();
        IndexSearcher searcher = sm.Acquire();
        Query query = new BooleanQuery.Builder().Add(new TermQuery(new Term("id", "1")), BooleanClause.Occur.FILTER).Build();
        searcher.Search(query, 10);
        AssertEquals(1, queryCache.GetCacheSize());
        AssertEquals(0, queryCache.GetEvictionCount());
        bool softDelete = true;
        if (softDelete)
        {
            Lucene.Document.Document tombstone = new Lucene.Document.Document();
            tombstone.Add(new NumericDocValuesField("soft_delete", 1));
            w.SoftUpdateDocument(new Term("id", "1"), tombstone, new NumericDocValuesField("soft_delete", 1));
            w.SoftUpdateDocument(new Term("id", "2"), tombstone, new NumericDocValuesField("soft_delete", 1));
        }
        else
        {
            w.DeleteDocuments(new Term("id", "1"));
            w.DeleteDocuments(new Term("id", "2"));
        }

        sm.MaybeRefreshBlocking();
        // All docs in the first segment are deleted - we should drop it with the default merge policy.
        sm.Release(searcher);
        queryCache.CleanUp();
        AssertEquals(0, queryCache.GetCacheSize());
        AssertEquals(1, queryCache.GetEvictionCount());
        sm.Dispose();
        w.Dispose();
        dir.Dispose();
        queryCache.Dispose();
    }

    public virtual void TestBulkScorerLocking()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig().SetMergePolicy(NoMergePolicy.INSTANCE).SetMaxBufferedDocs(-1);
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, iwc);
        int numDocs = AtLeast(10);
        Lucene.Document.Document emptyDoc = new Lucene.Document.Document();
        for (int d = 0; d < numDocs; ++d)
        {
            for (int i = Random().NextInt(5000); i >= 0; --i)
            {
                w.AddDocument(emptyDoc);
            }

            Lucene.Document.Document doc = new Lucene.Document.Document();
            foreach (string value in DummyArrays.AsList("foo", "bar", "baz"))
            {
                if (Random().NextBoolean())
                {
                    doc.Add(new StringField("field", value, Field.Store.NO));
                }
            }
        }

        for (int i = TestUtil.NextInt(Random(), 3000, 5000); i >= 0; --i)
        {
            w.AddDocument(emptyDoc);
        }

        if (Random().NextBoolean())
        {
            w.ForceMerge(1);
        }

        Lucene.Index.DirectoryReader reader = DirectoryReader.Open(w);
        Lucene.Index.DirectoryReader noCacheReader = new DummyDirectoryReader(reader);
        LRUQueryCache cache = new LRUQueryCache(1, 100000, ((_) => true), Float.POSITIVE_INFINITY);
        IndexSearcher searcher = new AssertingIndexSearcher(Random(), reader);
        searcher.SetQueryCache(cache);
        searcher.SetQueryCachingPolicy(ALWAYS_CACHE);
        Query query = new ConstantScoreQuery(new BooleanQuery.Builder().Add(new BoostQuery(new TermQuery(new Term("field", "foo")), 3), Occur.SHOULD).Add(new BoostQuery(new TermQuery(new Term("field", "bar")), 3), Occur.SHOULD).Add(new BoostQuery(new TermQuery(new Term("field", "baz")), 3), Occur.SHOULD).Build());
        searcher.Search(query, 1);
        IndexSearcher noCacheHelperSearcher = new AssertingIndexSearcher(Random(), noCacheReader);
        noCacheHelperSearcher.SetQueryCache(cache);
        noCacheHelperSearcher.SetQueryCachingPolicy(ALWAYS_CACHE);
        noCacheHelperSearcher.Search(query, 1);
        ThreadWrapper t = new ThreadWrapper((() =>
        {
            try
            {
                noCacheReader.Dispose();
                w.Dispose();
                dir.Dispose();
            }
            catch (Exception e)
            {
                throw new Exception(nameof(Exception), e);
            }
        }));
        t.Start();
        t.Join();
        cache.Dispose();
    }

    public virtual void TestSkipCachingForRangeQuery()
    {
        Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir);
        Lucene.Document.Document doc1 = new Lucene.Document.Document();
        doc1.Add(new StringField("name", "tom", Field.Store.YES));
        doc1.Add(new LongPoint("age", 15));
        doc1.Add(new SortedNumericDocValuesField("age", 15));
        Lucene.Document.Document doc2 = new Lucene.Document.Document();
        doc2.Add(new StringField("name", "alice", Field.Store.YES));
        doc2.Add(new LongPoint("age", 20));
        doc2.Add(new SortedNumericDocValuesField("age", 20));
        Lucene.Document.Document doc3 = new Lucene.Document.Document();
        doc3.Add(new StringField("name", "steve", Field.Store.YES));
        doc3.Add(new LongPoint("age", 25));
        doc3.Add(new SortedNumericDocValuesField("age", 25));
        w.AddDocuments(DummyArrays.AsList(doc1, doc2, doc3));
        IndexReader reader = w.GetReader();
        IndexSearcher searcher = NewSearcher(reader);
        searcher.SetQueryCachingPolicy(ALWAYS_CACHE);
        w.Dispose();
        // lead cost is 1, cost of subQuery1 is 1, cost of subQuery2 is 2
        BooleanQuery.Builder bq = new BooleanQuery.Builder();
        TermQuery subQuery1 = new TermQuery(new Term("name", "tom"));
        IndexOrDocValuesQuery subQuery2 = new IndexOrDocValuesQuery(LongPoint.NewRangeQuery("age", 10, 20), SortedNumericDocValuesField.NewSlowRangeQuery("age", 10, 20));
        BooleanQuery query = bq.Add(subQuery1, Occur.FILTER).Add(subQuery2, Occur.FILTER).Build();
        HashSet<Query> cacheSet = new HashSet<Query>();
        // only term query is cached
        LRUQueryCache partCache = new LRUQueryCache(1000000, 10000000, ((_) => true), 1);
        searcher.SetQueryCache(partCache);
        searcher.Search(query, 1);
        cacheSet.Add(subQuery1);
        AssertEquals(cacheSet, new HashSet<Query>(partCache.CachedQueries()));
        // both queries are cached
        LRUQueryCache allCache = new LRUQueryCache(1000000, 10000000, ((_) => true), Float.POSITIVE_INFINITY);
        searcher.SetQueryCache(allCache);
        searcher.Search(query, 1);
        cacheSet.Add(subQuery2);
        AssertEquals(cacheSet, new HashSet<Query>(allCache.CachedQueries()));
        reader.Dispose();
        dir.Dispose();
        partCache.Dispose();
        allCache.Dispose();
    }

    public virtual void TestCountDelegation()
    {
        Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir);
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(new StringField("foo", "bar", Field.Store.NO));
        int numDocs = Random().NextInt(100) + 20;
        for (int i = 0; i < numDocs; i++)
        {
            w.AddDocument(doc);
        }

        IndexReader reader = w.GetReader();
        IndexSearcher searcher = NewSearcher(reader);
        searcher.SetQueryCachingPolicy(ALWAYS_CACHE);
        Query q = new TermQuery(new Term("foo", "bar"));
        // add to cache
        searcher.Count(q);
        Weight weight = searcher.CreateWeight(searcher.Rewrite(q), ScoreMode.COMPLETE_NO_SCORES, 1);
        AssertNotEquals(-1, weight.Count(searcher.reader.Leaves()[0]));
        reader.Dispose();
        w.Dispose();
        dir.Dispose();
    }

    public virtual void TestSkipCachingForTermQuery()
    {
        Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir);
        Lucene.Document.Document doc1 = new Lucene.Document.Document();
        doc1.Add(new StringField("name", "tom", Field.Store.YES));
        doc1.Add(new StringField("hobby", "movie", Field.Store.YES));
        Lucene.Document.Document doc2 = new Lucene.Document.Document();
        doc2.Add(new StringField("name", "alice", Field.Store.YES));
        doc2.Add(new StringField("hobby", "book", Field.Store.YES));
        Lucene.Document.Document doc3 = new Lucene.Document.Document();
        doc3.Add(new StringField("name", "alice", Field.Store.YES));
        doc3.Add(new StringField("hobby", "movie", Field.Store.YES));
        w.AddDocuments(DummyArrays.AsList(doc1, doc2, doc3));
        IndexReader reader = w.GetReader();
        IndexSearcher searcher = NewSearcher(reader);
        QueryCachingPolicy policy = new AnonymousQueryCachingPolicy4();
        searcher.SetQueryCachingPolicy(policy);
        w.Dispose();
        // lead cost is 2, cost of subQuery1 is 3, cost of subQuery2 is 2
        BooleanQuery.Builder inner = new BooleanQuery.Builder();
        TermQuery innerSubQuery1 = new TermQuery(new Term("hobby", "book"));
        TermQuery innerSubQuery2 = new TermQuery(new Term("hobby", "movie"));
        BooleanQuery subQuery1 = inner.Add(innerSubQuery1, Occur.SHOULD).Add(innerSubQuery2, Occur.SHOULD).Build();
        BooleanQuery.Builder bq = new BooleanQuery.Builder();
        TermQuery subQuery2 = new TermQuery(new Term("name", "alice"));
        BooleanQuery query = bq.Add(new ConstantScoreQuery(subQuery1), Occur.FILTER).Add(subQuery2, Occur.FILTER).Build();
        HashSet<Query> cacheSet = new HashSet<Query>();
        // both queries are not cached
        LRUQueryCache partCache = new LRUQueryCache(1000000, 10000000, ((_) => true), 1);
        searcher.SetQueryCache(partCache);
        searcher.Search(query, 1);
        AssertEquals(cacheSet, new HashSet<Query>(partCache.CachedQueries()));
        // only subQuery1 is cached
        LRUQueryCache allCache = new LRUQueryCache(1000000, 10000000, ((_) => true), Float.POSITIVE_INFINITY);
        searcher.SetQueryCache(allCache);
        searcher.Search(query, 1);
        cacheSet.Add(subQuery1);
        AssertEquals(cacheSet, new HashSet<Query>(allCache.CachedQueries()));
        reader.Dispose();
        dir.Dispose();
        allCache.Dispose();
    }

    private sealed class AnonymousQueryCachingPolicy4 : QueryCachingPolicy
    {
        public bool ShouldCache(Query query)
        {
            return query.GetType() != typeof(TermQuery);
        }

        public void OnUse(Query query)
        {
        }
    }

    public virtual void TestCacheHasFastCount()
    {
        Query query = new PhraseQuery("words", new BytesRef("alice"), new BytesRef("ran"));
        Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir, NewIndexWriterConfig().SetMergePolicy(NoMergePolicy.INSTANCE));
        Lucene.Document.Document doc1 = new Lucene.Document.Document();
        doc1.Add(new TextField("words", "tom ran", Field.Store.NO));
        Lucene.Document.Document doc2 = new Lucene.Document.Document();
        doc2.Add(new TextField("words", "alice ran", Field.Store.NO));
        doc2.Add(new StringField("f", "a", Field.Store.NO));
        Lucene.Document.Document doc3 = new Lucene.Document.Document();
        doc3.Add(new TextField("words", "alice ran", Field.Store.NO));
        doc3.Add(new StringField("f", "b", Field.Store.NO));
        w.AddDocuments(DummyArrays.AsList(doc1, doc2, doc3));
        using (IndexReader reader = w.GetReader())
        {
            IndexSearcher searcher = NewSearcher(reader);
            searcher.SetQueryCachingPolicy(ALWAYS_CACHE);
            LRUQueryCache allCache = new LRUQueryCache(1000000, 10000000, ((_) => true), Float.POSITIVE_INFINITY);
            searcher.SetQueryCache(allCache);
            Weight weight = searcher.CreateWeight(query, ScoreMode.COMPLETE_NO_SCORES, 1);
            LeafReaderContext context = GetOnlyLeafReader(reader).GetContext();
            // We don't have a fast count before the cache is filled
            AssertEquals(-1, weight.Count(context));
            // Fetch the scorer to populate the cache
            weight.Scorer(context);
            AssertEquals(ListUtils.Of(query), allCache.CachedQueries());
            // Now we *do* have a fast count
            AssertEquals(2, weight.Count(context));
            allCache.Dispose();
        }

        w.DeleteDocuments(new TermQuery(new Term("f", new BytesRef("b"))));
        using (IndexReader reader = w.GetReader())
        {
            IndexSearcher searcher = NewSearcher(reader);
            searcher.SetQueryCachingPolicy(ALWAYS_CACHE);
            LRUQueryCache allCache = new LRUQueryCache(1000000, 10000000, ((_) => true), Float.POSITIVE_INFINITY);
            searcher.SetQueryCache(allCache);
            Weight weight = searcher.CreateWeight(query, ScoreMode.COMPLETE_NO_SCORES, 1);
            LeafReaderContext context = GetOnlyLeafReader(reader).GetContext();
            // We don't have a fast count before the cache is filled
            AssertEquals(-1, weight.Count(context));
            // Fetch the scorer to populate the cache
            weight.Scorer(context);
            AssertEquals(ListUtils.Of(query), allCache.CachedQueries());
            // We still don't have a fast count because we have deleted documents
            AssertEquals(-1, weight.Count(context));
            allCache.Dispose();
        }

        w.Dispose();
        dir.Dispose();
    }

    public virtual void TestSkipCacheFactorWithDynamicValues()
    {
        Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir);
        Lucene.Document.Document doc1 = new Lucene.Document.Document();
        doc1.Add(new StringField("name", "tom", Field.Store.YES));
        doc1.Add(new StringField("hobby", "movie", Field.Store.YES));
        Lucene.Document.Document doc2 = new Lucene.Document.Document();
        doc2.Add(new StringField("name", "alice", Field.Store.YES));
        doc2.Add(new StringField("hobby", "book", Field.Store.YES));
        Lucene.Document.Document doc3 = new Lucene.Document.Document();
        doc3.Add(new StringField("name", "alice", Field.Store.YES));
        doc3.Add(new StringField("hobby", "movie", Field.Store.YES));
        w.AddDocuments(DummyArrays.AsList(doc1, doc2, doc3));
        IndexReader reader = w.GetReader();
        IndexSearcher searcher = NewSearcher(reader);
        QueryCachingPolicy policy = new AnonymousQueryCachingPolicy5();
        searcher.SetQueryCachingPolicy(policy);
        w.Dispose();
        // lead cost is 2, cost of subQuery1 is 3, cost of subQuery2 is 2
        BooleanQuery.Builder inner = new BooleanQuery.Builder();
        TermQuery innerSubQuery1 = new TermQuery(new Term("hobby", "book"));
        TermQuery innerSubQuery2 = new TermQuery(new Term("hobby", "movie"));
        BooleanQuery subQuery1 = inner.Add(innerSubQuery1, Occur.SHOULD).Add(innerSubQuery2, Occur.SHOULD).Build();
        BooleanQuery.Builder bq = new BooleanQuery.Builder();
        TermQuery subQuery2 = new TermQuery(new Term("name", "alice"));
        BooleanQuery query = bq.Add(new ConstantScoreQuery(subQuery1), Occur.FILTER).Add(subQuery2, Occur.FILTER).Build();
        HashSet<Query> cacheSet = new HashSet<Query>();
        // Define skip cache factor to be 1, so that query is not cached.
        LRUQueryCache cache = new LRUQueryCache(1000000, 10000000, ((_) => true), 1.0F);
        searcher.SetQueryCache(cache);
        searcher.Search(query, 1);
        AssertEquals(cacheSet, new HashSet<Query>(cache.CachedQueries()));
        AssertEquals(1.0, cache.GetSkipCacheFactor(), 0);
        // Now change the skipCacheFactor to 3.0f, now same query should get cached.
        cache.SetSkipCacheFactor(3.0F);
        searcher.Search(query, 1);
        AssertEquals(new HashSet<Query>(ListUtils.Of<Query>(subQuery1)), new HashSet<Query>(cache.CachedQueries()));
        AssertEquals(3.0, cache.GetSkipCacheFactor(), 0);
        reader.Dispose();
        dir.Dispose();
        cache.Dispose();
    }

    private sealed class AnonymousQueryCachingPolicy5 : QueryCachingPolicy
    {
        public bool ShouldCache(Query query)
        {
            return query.GetType() != typeof(TermQuery);
        }

        public void OnUse(Query query)
        {
        }
    }

    public virtual void TestInvalidation()
    {
        Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir);
        Lucene.Document.Document doc = new Lucene.Document.Document();
        StringField f = new StringField("color", "blue", Field.Store.NO);
        doc.Add(f);
        w.AddDocument(doc);
        Lucene.Index.DirectoryReader reader = w.GetReader();
        IndexSearcher searcher = NewSearcher(reader);
        int segmentCount = reader.Leaves().Count;
        ScheduledThreadPoolExecutor scheduledThreadPoolExecutor = new ScheduledThreadPoolExecutor(1, new DefaultCleanUpThreadFactory());
        LRUQueryCache.CacheCleanUpParameters cacheCleanUpParameters = new LRUQueryCache.CacheCleanUpParameters(1000000, scheduledThreadPoolExecutor);
        LRUQueryCache queryCache = new LRUQueryCache(segmentCount * 2, 100000, ((_) => true), Float.POSITIVE_INFINITY, 1, cacheCleanUpParameters);
        Query blue = new TermQuery(new Term("color", "blue"));
        AssertEquals(Collections.EmptyList<Query>(), queryCache.CachedQueries());
        searcher.SetQueryCache(queryCache);
        // the filter is not cached on any segment: no changes
        searcher.SetQueryCachingPolicy(ALWAYS_CACHE);
        searcher.Search(new ConstantScoreQuery(blue), 1);
        AssertEquals(1, queryCache.CachedQueries().Count);
        queryCache.ClearQuery(blue);
        queryCache.ClearCoreCacheKey(reader.GetContext().Leaves()[0].Reader().GetCoreCacheHelper().GetKey());
        queryCache.CleanUp();
        AssertEquals(0, queryCache.GetCacheSize());
        AssertEquals(0, queryCache.RamBytesUsed());
        reader.Dispose();
        w.Dispose();
        dir.Dispose();
        queryCache.Dispose();
    }

    public virtual void TestInvalidNumberOfPartitions()
    {
        foreach (int numberOfPartitions in new int[] { 0, -1, 3, 10, 17 })
        {
            ArgumentException e = ExpectThrows<ArgumentException>(typeof(ArgumentException), () => new LRUQueryCache(1000, 10000, _ => true, 1, numberOfPartitions, null));
            AssertTrue(e.GetMessage(), e.GetMessage().Contains("power of two"));
        }
    }

    public virtual void TestMaxSizeSmallerThanNumberOfPartitions()
    {
        ArgumentException e = ExpectThrows<ArgumentException>(typeof(ArgumentException), () => new LRUQueryCache(15, 10000, _ => true, 1, 16, null));
        AssertTrue(e.GetMessage(), e.GetMessage().Contains("maxSize must be at least"));
        // exactly one entry per partition is allowed
        new LRUQueryCache(16, 10000, _ => true, 1, 16, null);
    }

    public virtual void TestNonPositiveMaxSizeIsRejected()
    {
        foreach (int maxSize in new int[] { 0, -1, int.MinValue })
        {
            IList<ThrowingRunnable> constructors = new List<ThrowingRunnable> { () => new LRUQueryCache(maxSize, 10000), () => new LRUQueryCache(maxSize, 10000, _ => true, 1), () => new LRUQueryCache(maxSize, 10000, _ => true, 1, 1, null) };
            foreach (ThrowingRunnable constructor in constructors)
            {
                ArgumentException e = ExpectThrows<ArgumentException>(typeof(ArgumentException), constructor);
                AssertTrue(e.GetMessage(), e.GetMessage().Contains("maxSize must be positive"));
                // the message should point people at the right way to turn caching off
                AssertTrue(e.GetMessage(), e.GetMessage().Contains("setQueryCache(null)"));
            }
        }
        // the smallest valid cache still works
        new LRUQueryCache(1, 10000).Dispose();
    }

    public virtual void TestDefaultNumberOfPartitionsFitsMaxSize()
    {
        foreach (int maxSize in new int[] { 1, 2, 3, 10, 15, 16, 17, 1000 })
        {
            LRUQueryCache cache = new LRUQueryCache(maxSize, 10000, _ => true, 1);
            int numberOfPartitions = cache.GetLruQueryCacheSegments().Length;
            AssertEquals(1, Integer.BitCount(numberOfPartitions));
            AssertTrue(numberOfPartitions <= Math.Min(maxSize, 16));
            AssertTrue(numberOfPartitions * 2 > Math.Min(maxSize, 16));
        }
    }

    public virtual void TestCallbacksAccountRamConsistently()
    {
        AtomicInt32 docIdSetCacheCount = new AtomicInt32();
        AtomicInt32 docIdSetEvictionCount = new AtomicInt32();
        AtomicInt64 queryCacheRam = new AtomicInt64();
        AtomicInt64 docIdSetCacheRam = new AtomicInt64();
        AtomicInt64 queryEvictionRam = new AtomicInt64();
        AtomicInt64 docIdSetEvictionRam = new AtomicInt64();

        // maxSize=2 with 1 partition: 2 entries fit, the 3rd triggers eviction. No background cleanup
        // (manual cleanUp calls instead).
        LRUQueryCache queryCache = new AnonymousLRUQueryCache3(2, 10000000, ((_) => true), 1, 1, null, queryCacheRam, docIdSetCacheCount, docIdSetCacheRam, queryEvictionRam, docIdSetEvictionCount, docIdSetEvictionRam);
        // Force exactly 1 segment so cache behavior is deterministic.
        // Use a non-randomized IndexWriterConfig to prevent randomized flush thresholds
        // (e.g., tiny RAM buffer) from splitting 3 docs into multiple segments.
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriterConfig iwc = new Lucene.Index.IndexWriterConfig().SetMergePolicy(NoMergePolicy.INSTANCE);
        Lucene.Index.IndexWriter iw = new Lucene.Index.IndexWriter(dir, iwc);
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(new StringField("color", "red", Field.Store.NO));
        iw.AddDocument(doc);
        doc = new Lucene.Document.Document();
        doc.Add(new StringField("color", "blue", Field.Store.NO));
        iw.AddDocument(doc);
        doc = new Lucene.Document.Document();
        doc.Add(new StringField("color", "green", Field.Store.NO));
        iw.AddDocument(doc);
        iw.Commit();
        Lucene.Index.DirectoryReader reader = DirectoryReader.Open(iw);
        AssertEquals("Expected exactly 1 segment", 1, reader.Leaves().Count);
        IndexSearcher searcher = new IndexSearcher(reader);
        searcher.SetQueryCache(queryCache);
        searcher.SetQueryCachingPolicy(ALWAYS_CACHE);
        Query query1 = new TermQuery(new Term("color", "red"));
        Query query2 = new TermQuery(new Term("color", "blue"));
        Query query3 = new TermQuery(new Term("color", "green"));
        // Cache query1 — 1 segment, 1 insertion
        searcher.Search(new ConstantScoreQuery(query1), 1);
        AssertEquals(1, docIdSetCacheCount.Get());
        AssertEquals(0, docIdSetEvictionCount.Get());
        AssertRamMatchesCallbacks(queryCache, queryCacheRam, docIdSetCacheRam, queryEvictionRam, docIdSetEvictionRam);

        // Cache query2 — fills cache to maxSize=2
        searcher.Search(new ConstantScoreQuery(query2), 1);
        AssertEquals(2, docIdSetCacheCount.Get());
        AssertEquals(0, docIdSetEvictionCount.Get());
        AssertRamMatchesCallbacks(queryCache, queryCacheRam, docIdSetCacheRam, queryEvictionRam, docIdSetEvictionRam);

        // Cache query3 — triggers eviction of LRU entry (query1)
        searcher.Search(new ConstantScoreQuery(query3), 1);
        AssertEquals(3, docIdSetCacheCount.Get());
        AssertEquals(1, docIdSetEvictionCount.Get());
        AssertRamMatchesCallbacks(queryCache, queryCacheRam, docIdSetCacheRam, queryEvictionRam, docIdSetEvictionRam);
        // Close everything and clean up to trigger remaining evictions
        reader.Dispose();
        iw.Dispose();
        queryCache.CleanUp();
        // After full eviction, all inserted RAM should be accounted for in evicted RAM
        AssertEquals(0, queryCache.RamBytesUsed());
        AssertEquals("Total inserted RAM should equal total evicted RAM after full cleanup", queryCacheRam.Get() + docIdSetCacheRam.Get(), queryEvictionRam.Get() + docIdSetEvictionRam.Get());
        dir.Dispose();
        queryCache.Dispose();
    }

    private sealed class AnonymousLRUQueryCache3 : LRUQueryCache
    {
        protected override void OnQueryCache(Query query, long ramBytesUsed)
        {
            base.OnQueryCache(query, ramBytesUsed);
            queryCacheRam.AddAndGet(ramBytesUsed);
        }

        protected override void OnDocIdSetCache(object readerCoreKey, long ramBytesUsed)
        {
            base.OnDocIdSetCache(readerCoreKey, ramBytesUsed);
            docIdSetCacheCount.IncrementAndGet();
            docIdSetCacheRam.AddAndGet(ramBytesUsed);
        }

        protected override void OnQueryEviction(Query query, long ramBytesUsed)
        {
            base.OnQueryEviction(query, ramBytesUsed);
            queryEvictionRam.AddAndGet(ramBytesUsed);
        }

        protected override void OnDocIdSetEviction(object readerCoreKey, int numEntries, long sumRamBytesUsed)
        {
            base.OnDocIdSetEviction(readerCoreKey, numEntries, sumRamBytesUsed);
            docIdSetEvictionCount.AddAndGet(numEntries);
            docIdSetEvictionRam.AddAndGet(sumRamBytesUsed);
        }

        private readonly AtomicInt64 queryCacheRam;
        private readonly AtomicInt32 docIdSetCacheCount;
        private readonly AtomicInt64 docIdSetCacheRam;
        private readonly AtomicInt64 queryEvictionRam;
        private readonly AtomicInt32 docIdSetEvictionCount;
        private readonly AtomicInt64 docIdSetEvictionRam;
        public AnonymousLRUQueryCache3(int maxSize, long maxRamBytesUsed, System.Predicate<Lucene.Index.LeafReaderContext> leavesToCache, float skipCacheFactor, int numberOfPartitions, Lucene.Search.LRUQueryCache.CacheCleanUpParameters cacheCleanUpParameters, AtomicInt64 queryCacheRam, AtomicInt32 docIdSetCacheCount, AtomicInt64 docIdSetCacheRam, AtomicInt64 queryEvictionRam, AtomicInt32 docIdSetEvictionCount, AtomicInt64 docIdSetEvictionRam) : base(maxSize, maxRamBytesUsed, leavesToCache, skipCacheFactor, numberOfPartitions, cacheCleanUpParameters)
        {
            this.queryCacheRam = queryCacheRam;
            this.docIdSetCacheCount = docIdSetCacheCount;
            this.docIdSetCacheRam = docIdSetCacheRam;
            this.queryEvictionRam = queryEvictionRam;
            this.docIdSetEvictionCount = docIdSetEvictionCount;
            this.docIdSetEvictionRam = docIdSetEvictionRam;
        }
    }

    private static void AssertRamMatchesCallbacks(LRUQueryCache queryCache, AtomicInt64 queryCacheRam, AtomicInt64 docIdSetCacheRam, AtomicInt64 queryEvictionRam, AtomicInt64 docIdSetEvictionRam)
    {
        AssertEquals(queryCacheRam.Get() + docIdSetCacheRam.Get() - queryEvictionRam.Get() - docIdSetEvictionRam.Get(), queryCache.RamBytesUsed());
    }

    public virtual void TestReQueryWithEqualButDistinctQueryInstanceHits()
    {
        using Lucene.Store.Directory dir = NewDirectory();
        using RandomIndexWriter w = new RandomIndexWriter(Random(), dir);
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(new StringField("color", "red", Field.Store.NO));
        w.AddDocument(doc);
        w.ForceMerge(1);
        using Lucene.Index.IndexReader reader = w.GetReader();
        AssertEquals(1, reader.Leaves().Count);
        IndexSearcher searcher = NewSearcher(reader);
        AtomicInt64 hitCount = new AtomicInt64();
        AtomicInt64 missCount = new AtomicInt64();
        LRUQueryCache queryCache = new AnonymousLRUQueryCache4(1000000, 10000000, ((_) => true), Float.POSITIVE_INFINITY, hitCount, missCount);
        searcher.SetQueryCache(queryCache);
        searcher.SetQueryCachingPolicy(ALWAYS_CACHE);
        searcher.Search(new ConstantScoreQuery(new TermQuery(new Term("color", "red"))), 1);
        AssertEquals(0, hitCount.LongValue());
        AssertEquals(1, missCount.LongValue());
        // second request uses a distinct-but-value-equal Query instance
        searcher.Search(new ConstantScoreQuery(new TermQuery(new Term("color", "red"))), 1);
        AssertEquals(1, hitCount.LongValue());
        AssertEquals(1, missCount.LongValue());
        queryCache.Dispose();
    }

    private sealed class AnonymousLRUQueryCache4(int maxSize, long maxRamBytesUsed, System.Predicate<Lucene.Index.LeafReaderContext> leavesToCache, float skipCacheFactor, AtomicInt64 hitCount, AtomicInt64 missCount) : LRUQueryCache(maxSize, maxRamBytesUsed, leavesToCache, skipCacheFactor)
    {
        protected override void OnHit(object readerCoreKey, Query query)
        {
            base.OnHit(readerCoreKey, query);
            hitCount.IncrementAndGet();
        }

        protected override void OnMiss(object readerCoreKey, Query query)
        {
            base.OnMiss(readerCoreKey, query);
            missCount.IncrementAndGet();
        }
    }

    private static Lucene.Index.IndexReader TwoSegmentIndex(Lucene.Store.Directory dir, string term)
    {
        return MultiSegmentIndex(dir, term, 2);
    }

    private static IndexReader MultiSegmentIndex(Lucene.Store.Directory dir, string term, int numSegments)
    {
        Lucene.Index.IndexWriterConfig iwc = new Lucene.Index.IndexWriterConfig().SetMergePolicy(NoMergePolicy.INSTANCE);
        using Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, iwc);
        for (int i = 0; i < numSegments; i++)
        {
            Lucene.Document.Document doc = new Lucene.Document.Document();
            doc.Add(new StringField("f", term, Field.Store.NO));
            w.AddDocument(doc);
            w.Commit(); // separate segment per doc
        }

        Lucene.Index.IndexReader reader = DirectoryReader.Open(w);
        AssertEquals(numSegments, reader.Leaves().Count);
        return reader;
    }

    public virtual void TestQueryRamAccountedOncePerDistinctQuery()
    {
        using Lucene.Store.Directory dir = NewDirectory();
        // large term so the query bytes dominate per-entry and doc-id-set overhead
        string bigTerm = new string('x', 4000);
        using Lucene.Index.IndexReader reader = TwoSegmentIndex(dir, bigTerm);
        IndexSearcher searcher = new IndexSearcher(reader);
        LRUQueryCache queryCache = new LRUQueryCache(100, 100_000_000, ((_) => true), Float.POSITIVE_INFINITY);
        searcher.SetQueryCache(queryCache);
        searcher.SetQueryCachingPolicy(ALWAYS_CACHE);
        TermQuery query = new TermQuery(new Term("f", bigTerm));
        long queryBytes = RamUsageEstimator.SizeOf(query, 32);
        searcher.Search(new ConstantScoreQuery(query), 1);
        AssertEquals("cached on both segments", 2, queryCache.GetCacheSize());
        AssertTrue("query bytes should be counted at least once", queryCache.RamBytesUsed() >= queryBytes);
        AssertTrue("query bytes must not be double-counted across segments: " + queryCache.RamBytesUsed() + " should be < 2x " + queryBytes, queryCache.RamBytesUsed() < 2 * queryBytes);
        queryCache.AssertConsistent();
        queryCache.Dispose();
    }

    public virtual void TestCanonicalQueryInstanceSharedAcrossSegments()
    {
        using Lucene.Store.Directory dir = NewDirectory();
        using Lucene.Index.IndexReader reader = TwoSegmentIndex(dir, "red");
        LRUQueryCache queryCache = new LRUQueryCache(100, 100_000_000, ((_) => true), Float.POSITIVE_INFINITY);
        Lucene.Index.IndexReader.CacheHelper h0 = reader.Leaves()[0].Reader().GetCoreCacheHelper();
        Lucene.Index.IndexReader.CacheHelper h1 = reader.Leaves()[1].Reader().GetCoreCacheHelper();
        Query qA = new TermQuery(new Term("f", "red"));
        Query qB = new TermQuery(new Term("f", "red"));
        AssertNotSame(qA, qB);
        queryCache.PutIfAbsent(qA, new LRUQueryCache.CacheAndCount(DocIdSet.EMPTY, 0), h0);
        queryCache.PutIfAbsent(qB, new LRUQueryCache.CacheAndCount(DocIdSet.EMPTY, 0), h1);
        Dictionary<LRUQueryCache.QueryCacheKey, LRUQueryCache.QueryMetadata> unique = queryCache.GetUniqueQueries();
        AssertEquals("one entry per segment", 2, unique.Count);
        Query[] queries = unique.Keys.Select(k => k.query).ToArray();
        AssertSame("both segment entries should share one canonical Query instance despite distinct inputs", queries[0], queries[1]);
        queryCache.Dispose();
    }

    public virtual void TestOnQueryCacheFiresOncePerDistinctQuery()
    {
        using (Lucene.Store.Directory dir = NewDirectory())
        {
            using (IndexReader reader = TwoSegmentIndex(dir, "red"))
            {
                AtomicInt64 queryCacheCalls = new AtomicInt64();
                AtomicInt64 queryEvictionCalls = new AtomicInt64();
                AtomicInt64 docIdSetCacheCalls = new AtomicInt64();
                LRUQueryCache queryCache = new AnonymousLRUQueryCache6(queryCacheCalls, queryEvictionCalls, docIdSetCacheCalls);
                IndexSearcher searcher = new IndexSearcher(reader);
                searcher.SetQueryCache(queryCache);
                searcher.SetQueryCachingPolicy(ALWAYS_CACHE);

                Query query = new TermQuery(new Term("f", "red"));
                searcher.Search(new ConstantScoreQuery(query), 1);

                AssertEquals(2, queryCache.GetCacheSize()); // cached on both segments
                AssertEquals("query cached once, not once per segment", 1, queryCacheCalls.Get());
                AssertEquals("doc-id set cached per segment", 2, docIdSetCacheCalls.Get());

                queryCache.ClearQuery(query);
                queryCache.CleanUp();
                AssertEquals("query evicted once, not once per segment", 1, queryEvictionCalls.Get());
                queryCache.Dispose();
            }
        }
    }

    private sealed class AnonymousLRUQueryCache6(AtomicInt64 queryCacheCalls, AtomicInt64 queryEvictionCalls, AtomicInt64 docIdSetCacheCalls) : LRUQueryCache(100, 100_000_000, _ => true, float.PositiveInfinity)
    {
        protected override void OnQueryCache(Query query, long ramBytesUsed)
        {
            queryCacheCalls.IncrementAndGet();
        }

        protected override void OnQueryEviction(Query query, long ramBytesUsed)
        {
            queryEvictionCalls.IncrementAndGet();
        }

        protected override void OnDocIdSetCache(object readerCoreKey, long ramBytesUsed)
        {
            docIdSetCacheCalls.IncrementAndGet();
        }
    }

    public virtual void TestOnQueryEvictionFiresWhenLastEntryIsEvicted()
    {
        using (Lucene.Store.Directory dir = NewDirectory())
        using (IndexReader reader = MultiSegmentIndex(dir, "red", 3))
        {
            // 1 partition with room for 2 entries, so the LRU eviction order is deterministic
            QueryCallbackRecordingCache queryCache = new QueryCallbackRecordingCache(2, 1);
            IndexReader.CacheHelper h0 = reader.Leaves()[0].Reader().GetCoreCacheHelper();
            IndexReader.CacheHelper h1 = reader.Leaves()[1].Reader().GetCoreCacheHelper();
            IndexReader.CacheHelper h2 = reader.Leaves()[2].Reader().GetCoreCacheHelper();
            Query a = new TermQuery(new Term("f", "a"));
            Query b = new TermQuery(new Term("f", "b"));
            Query c = new TermQuery(new Term("f", "c"));

            PutEmpty(queryCache, a, h0);
            PutEmpty(queryCache, a, h1);
            AssertEquals("A cached on two segments fires once", ListUtils.Of(a), queryCache.queryCacheCalls);

            // B evicts A's entry on h0 (the LRU entry), but A is still cached on h1
            PutEmpty(queryCache, b, h2);
            AssertEquals(1, queryCache.GetEvictionCount());
            AssertEquals(ListUtils.Of(a, b), queryCache.queryCacheCalls);
            AssertEquals("A still has an entry", ListUtils.Of(), queryCache.queryEvictionCalls);

            // C evicts A's entry on h1, which is A's last entry
            PutEmpty(queryCache, c, h0);
            AssertEquals(2, queryCache.GetEvictionCount());
            AssertEquals(ListUtils.Of(a, b, c), queryCache.queryCacheCalls);
            AssertEquals(ListUtils.Of(a), queryCache.queryEvictionCalls);

            // Re-caching A after it was fully evicted fires onQueryCache again. This evicts B's only
            // entry, so B fires onQueryEviction.
            PutEmpty(queryCache, a, h1);
            AssertEquals(ListUtils.Of(a, b, c, a), queryCache.queryCacheCalls);
            AssertEquals(ListUtils.Of(a, b), queryCache.queryEvictionCalls);

            queryCache.AssertLiveQueriesMatchCache();
            queryCache.AssertConsistent();
            queryCache.Dispose();
        }
    }

    /// <summary>
    /// An Accountable query that reports 0 bytes, so its query bytes are 0.
    /// </summary>
    private class ZeroRamAccountableQuery : DummyQuery, Accountable
    {
        public long RamBytesUsed()
        {
            return 0;
        }
    }

    public virtual void TestOnQueryEvictionFiresForZeroRamQuery()
    {
        using (Lucene.Store.Directory dir = NewDirectory())
        using (IndexReader reader = MultiSegmentIndex(dir, "red", 3))
        {
            // 1 partition with room for 2 entries, so the LRU eviction order is deterministic
            QueryCallbackRecordingCache queryCache = new QueryCallbackRecordingCache(2, 1);
            IndexReader.CacheHelper h0 = reader.Leaves()[0].Reader().GetCoreCacheHelper();
            IndexReader.CacheHelper h1 = reader.Leaves()[1].Reader().GetCoreCacheHelper();
            IndexReader.CacheHelper h2 = reader.Leaves()[2].Reader().GetCoreCacheHelper();
            Query zero = new ZeroRamAccountableQuery();
            Query b = new TermQuery(new Term("f", "b"));
            Query c = new TermQuery(new Term("f", "c"));

            PutEmpty(queryCache, zero, h0);
            PutEmpty(queryCache, zero, h1);
            AssertEquals(ListUtils.Of(zero), queryCache.queryCacheCalls);

            // B evicts zero's entry on h0, but zero is still cached on h1
            PutEmpty(queryCache, b, h2);
            AssertEquals(ListUtils.Of(), queryCache.queryEvictionCalls);

            // C evicts zero's entry on h1, its last entry: onQueryEviction must fire even though the
            // query reports 0 bytes
            PutEmpty(queryCache, c, h0);
            AssertEquals(ListUtils.Of(zero), queryCache.queryEvictionCalls);

            // Re-caching it fires onQueryCache again (and evicts B), and clearing it fires
            // onQueryEviction again
            PutEmpty(queryCache, zero, h1);
            AssertEquals(ListUtils.Of(zero, b, c, zero), queryCache.queryCacheCalls);
            AssertEquals(ListUtils.Of(zero, b), queryCache.queryEvictionCalls);
            queryCache.ClearQuery(zero);
            queryCache.CleanUp();
            AssertEquals(ListUtils.Of(zero, b, zero), queryCache.queryEvictionCalls);

            queryCache.AssertLiveQueriesMatchCache();
            queryCache.AssertConsistent();
            queryCache.Dispose();
        }
    }

    public virtual void TestOnQueryEvictionFiresWhenLastSegmentIsCleared()
    {
        using (Lucene.Store.Directory dir = NewDirectory())
        using (IndexReader reader = TwoSegmentIndex(dir, "red"))
        {
            QueryCallbackRecordingCache queryCache = new QueryCallbackRecordingCache(100, 1);
            IndexReader.CacheHelper h0 = reader.Leaves()[0].Reader().GetCoreCacheHelper();
            IndexReader.CacheHelper h1 = reader.Leaves()[1].Reader().GetCoreCacheHelper();
            Query a = new TermQuery(new Term("f", "a"));
            Query b = new TermQuery(new Term("f", "b"));

            PutEmpty(queryCache, a, h0);
            PutEmpty(queryCache, a, h1);
            PutEmpty(queryCache, b, h0);
            AssertEquals(ListUtils.Of(a, b), queryCache.queryCacheCalls);

            // Clearing segment 0 removes B's only entry and one of A's two entries
            queryCache.ClearCoreCacheKey(h0.GetKey());
            queryCache.CleanUp();
            AssertEquals(1, queryCache.GetCacheSize());
            AssertEquals(ListUtils.Of(b), queryCache.queryEvictionCalls);
            queryCache.AssertLiveQueriesMatchCache();

            // Clearing segment 1 removes A's last entry
            queryCache.ClearCoreCacheKey(h1.GetKey());
            queryCache.CleanUp();
            AssertEquals(0, queryCache.GetCacheSize());
            AssertEquals(ListUtils.Of(b, a), queryCache.queryEvictionCalls);
            AssertEquals(0, queryCache.RamBytesUsed());
            queryCache.AssertLiveQueriesMatchCache();
            queryCache.Dispose();
        }
    }

    public virtual void TestEqualQueryInstancesAreCachedAndEvictedOnce()
    {
        using (Lucene.Store.Directory dir = NewDirectory())
        using (IndexReader reader = TwoSegmentIndex(dir, "red"))
        {
            QueryCallbackRecordingCache queryCache = new QueryCallbackRecordingCache(100, 1);
            IndexReader.CacheHelper h0 = reader.Leaves()[0].Reader().GetCoreCacheHelper();
            IndexReader.CacheHelper h1 = reader.Leaves()[1].Reader().GetCoreCacheHelper();
            Query a1 = new TermQuery(new Term("f", "red"));
            Query a2 = new TermQuery(new Term("f", "red"));
            AssertNotSame(a1, a2);

            PutEmpty(queryCache, a1, h0);
            PutEmpty(queryCache, a2, h1);
            AssertEquals(2, queryCache.GetCacheSize());
            AssertEquals("equal queries are one distinct query", 1, queryCache.queryCacheCalls.Count);
            AssertSame(a1, queryCache.queryCacheCalls[0]);

            // Clear with a third, equal instance
            queryCache.ClearQuery(new TermQuery(new Term("f", "red")));
            queryCache.CleanUp();
            AssertEquals(0, queryCache.GetCacheSize());
            AssertEquals(1, queryCache.queryEvictionCalls.Count);
            AssertSame("evicted query is the canonical instance", a1, queryCache.queryEvictionCalls[0]);
            queryCache.AssertLiveQueriesMatchCache();
            queryCache.Dispose();
        }
    }

    public virtual void TestOnQueryCacheFiresOncePerDistinctQueryAcrossPartitions()
    {
        using (Lucene.Store.Directory dir = NewDirectory())
        using (IndexReader reader = TwoSegmentIndex(dir, "red"))
        {
            QueryCallbackRecordingCache queryCache = new QueryCallbackRecordingCache(1000, 16);
            IndexReader.CacheHelper h0 = reader.Leaves()[0].Reader().GetCoreCacheHelper();
            IndexReader.CacheHelper h1 = reader.Leaves()[1].Reader().GetCoreCacheHelper();
            int numQueries = AtLeast(50);
            HashSet<Query> queries = new HashSet<Query>();
            for (int i = 0; i < numQueries; i++)
            {
                Query query = new TermQuery(new Term("f", "term" + i));
                queries.Add(query);
                PutEmpty(queryCache, query, h0);
                PutEmpty(queryCache, query, h1);
            }

            AssertEquals(2 * numQueries, queryCache.GetCacheSize());
            long nonEmptyPartitions = DummyArrays.Stream(queryCache.GetLruQueryCacheSegments()).Filter(p => p.Keys().IsEmpty() == false).Count();
            AssertTrue("queries should span several partitions", nonEmptyPartitions > 1);
            AssertEquals(numQueries, queryCache.queryCacheCalls.Count);
            AssertEquals(queries, new HashSet<Query>(queryCache.queryCacheCalls));

            // Each query still has an entry on segment 1
            queryCache.ClearCoreCacheKey(h0.GetKey());
            queryCache.CleanUp();
            AssertEquals(ListUtils.Of(), queryCache.queryEvictionCalls);

            queryCache.ClearCoreCacheKey(h1.GetKey());
            queryCache.CleanUp();
            AssertEquals(numQueries, queryCache.queryEvictionCalls.Count);
            AssertEquals(queries, new HashSet<Query>(queryCache.queryEvictionCalls));
            AssertEquals(0, queryCache.RamBytesUsed());
            queryCache.AssertLiveQueriesMatchCache();
            queryCache.Dispose();
        }
    }

    private static void PutEmpty(LRUQueryCache queryCache, Query query, IndexReader.CacheHelper cacheHelper)
    {
        queryCache.PutIfAbsent(query, new LRUQueryCache.CacheAndCount(DocIdSet.EMPTY, 0), cacheHelper);
    }

    /// <summary>
    /// Records {@link #onQueryCache} and {@link #onQueryEviction} calls and checks that they fire once
    /// per distinct query: {@code onQueryCache} only for a query that is not already cached, and
    /// {@code onQueryEviction} only for a cached query, with the same RAM that was reported when it
    /// was cached.
    /// </summary>
    private class QueryCallbackRecordingCache : LRUQueryCache
    {
        internal readonly IList<Query> queryCacheCalls = Collections.SynchronizedList(new List<Query>());
        internal readonly IList<Query> queryEvictionCalls = Collections.SynchronizedList(new List<Query>());
        private readonly ConcurrentDictionary<Query, long> liveQueryBytes = new ConcurrentDictionary<Query, long>();

        internal QueryCallbackRecordingCache(int maxSize, int numberOfPartitions) : base(maxSize, 100_000_000, _ => true, float.PositiveInfinity, numberOfPartitions, null)
        {
        }

        internal QueryCallbackRecordingCache(int maxSize, long maxRamBytesUsed, Predicate<LeafReaderContext> leavesToCache) : base(maxSize, maxRamBytesUsed, leavesToCache, float.PositiveInfinity)
        {
        }

        protected override void OnQueryCache(Query query, long ramBytesUsed)
        {
            base.OnQueryCache(query, ramBytesUsed);
            queryCacheCalls.Add(query);
            long? previous = liveQueryBytes.Put(query, ramBytesUsed);
            AssertNull("onQueryCache fired for a query that is already cached: " + query, previous);
        }

        protected override void OnQueryEviction(Query query, long ramBytesUsed)
        {
            base.OnQueryEviction(query, ramBytesUsed);
            queryEvictionCalls.Add(query);
            long? cachedBytes = liveQueryBytes.RemoveAt(query);
            AssertNotNull("onQueryEviction fired for a query that is not cached: " + query, cachedBytes);
            AssertEquals("evicted query bytes must match cached query bytes", cachedBytes.Value, ramBytesUsed);
        }

        /// <summary>
        /// The queries the callbacks say are cached match the queries actually in the cache.
        /// </summary>
        internal virtual void AssertLiveQueriesMatchCache()
        {
            AssertEquals(new HashSet<Query>(CachedQueries()), new HashSet<Query>(liveQueryBytes.Keys));
        }
    }

    public class DefaultCleanUpThreadFactory : ThreadFactory
    {
        private readonly string namePrefix;
        public DefaultCleanUpThreadFactory()
        {
            this.namePrefix = "query-cache-cleanup-" + Guid.NewGuid();
        }

        public override ThreadWrapper NewThread(Runnable r)
        {
            ThreadWrapper thread = new ThreadWrapper(r, namePrefix);
            thread.SetDaemon(true);
            thread.SetPriority(ThreadPriority.Normal);
            thread.SetUncaughtExceptionHandler(((t, e) =>
            {
                DummySystem.err.Println("Uncaught exception in thread " + t.GetName() + ": " + e.GetMessage());
                e.PrintStackTrace();
            }));
            return thread;
        }
    }
}