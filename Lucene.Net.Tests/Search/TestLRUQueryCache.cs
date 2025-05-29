using static Org.Apache.Lucene.Util.RamUsageEstimator;
using Org.Apache.Lucene.Document;
using static Org.Apache.Lucene.Document.Field;
using Org.Apache.Lucene.Index;
using static Org.Apache.Lucene.Search.BooleanClause;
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
        LRUQueryCache queryCache = new LRUQueryCache(1 + Random().NextInt(20), 1 + Random().NextInt(10000), ((context) => Random().NextBoolean()), Float.POSITIVE_INFINITY);
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir);
        SearcherFactory searcherFactory = new AnonymousSearcherFactory(queryCache);
        bool applyDeletes = Random().NextBoolean();
        SearcherManager mgr = new SearcherManager(w.w, applyDeletes, false, searcherFactory);
        AtomicBoolean indexing = new AtomicBoolean(true);
        AtomicReference<Exception> error = new AtomicReference();
        int numDocs = AtLeast(1000);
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
            queryCache.AssertConsistent();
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
        public void Run()
        {
            Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
            StringField f = new StringField("color", "", Store.NO);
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
        public override ScoreMode ScoreMode()
        {
            // will not use the cache because of scores
            return ScoreMode.COMPLETE;
        }
    }

    private sealed class AnonymousCollectorManager : CollectorManager<FilterCollector, int>
    {
        public FilterCollector NewCollector()
        {
            return new AnonymousFilterCollector(collectorManager.NewCollector());
        }

        public int Reduce(Collection<FilterCollector> collectors)
        {
            return collectorManager.Reduce(collectors.Stream().Map(((filterCollector) => (DummyTotalHitCountCollector)(filterCollector.@in))).ToList());
        }
    }

    private sealed class AnonymousThreadWrapper1 : ThreadWrapper
    {
        public void Run()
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
                        long totalHits2 = searcher.Search(q, new AnonymousCollectorManager());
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

    [SuppressForbidden(reason: "Thread sleep")]
    public virtual void TestLRUEviction()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir);
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        StringField f = new StringField("color", "blue", Store.NO);
        doc.Add(f);
        w.AddDocument(doc);
        f.SetStringValue("red");
        w.AddDocument(doc);
        f.SetStringValue("green");
        w.AddDocument(doc);
        Org.Apache.Lucene.Index.DirectoryReader reader = w.GetReader();
        IndexSearcher searcher = NewSearcher(reader);
        LRUQueryCache queryCache = new LRUQueryCache(2, 100000, ((context) => true), Float.POSITIVE_INFINITY);
        Query blue = new TermQuery(new Term("color", "blue"));
        Query red = new TermQuery(new Term("color", "red"));
        Query green = new TermQuery(new Term("color", "green"));
        AssertEquals(Collections.EmptyList(), queryCache.CachedQueries());
        searcher.SetQueryCache(queryCache);
        // the filter is not cached on any segment: no changes
        searcher.SetQueryCachingPolicy(NEVER_CACHE);
        searcher.Search(new ConstantScoreQuery(green), 1);
        AssertEquals(Collections.EmptyList(), queryCache.CachedQueries());
        searcher.SetQueryCachingPolicy(ALWAYS_CACHE);
        searcher.Search(new ConstantScoreQuery(red), 1);
        if (!(queryCache.CachedQueries().Equals(Collections.EmptyList())))
        {
            AssertEquals(Arrays.AsList(red), queryCache.CachedQueries());
        }
        else
        {
            // Let the cache load be completed
            Thread.Sleep(200);
            AssertEquals(Arrays.AsList(red), queryCache.CachedQueries());
        }

        searcher.Search(new ConstantScoreQuery(green), 1);
        if (!(queryCache.CachedQueries().Equals(Arrays.AsList(red))))
        {
            AssertEquals(Arrays.AsList(red, green), queryCache.CachedQueries());
        }
        else
        {
            // Let the cache load be completed
            Thread.Sleep(200);
            AssertEquals(Arrays.AsList(red, green), queryCache.CachedQueries());
        }

        searcher.Search(new ConstantScoreQuery(red), 1);
        AssertEquals(Arrays.AsList(green, red), queryCache.CachedQueries());
        searcher.Search(new ConstantScoreQuery(blue), 1);
        if (!(queryCache.CachedQueries().Equals(Arrays.AsList(green, red))))
        {
            AssertEquals(Arrays.AsList(red, blue), queryCache.CachedQueries());
        }
        else
        {
            // Let the cache load be completed
            Thread.Sleep(200);
            AssertEquals(Arrays.AsList(red, blue), queryCache.CachedQueries());
        }

        searcher.Search(new ConstantScoreQuery(blue), 1);
        AssertEquals(Arrays.AsList(red, blue), queryCache.CachedQueries());
        searcher.Search(new ConstantScoreQuery(green), 1);
        if (!(queryCache.CachedQueries().Equals(Arrays.AsList(red, blue))))
        {
            AssertEquals(Arrays.AsList(blue, green), queryCache.CachedQueries());
        }
        else
        {
            // Let the cache load be completed
            Thread.Sleep(200);
            AssertEquals(Arrays.AsList(blue, green), queryCache.CachedQueries());
        }

        searcher.SetQueryCachingPolicy(NEVER_CACHE);
        searcher.Search(new ConstantScoreQuery(red), 1);
        AssertEquals(Arrays.AsList(blue, green), queryCache.CachedQueries());
        reader.Dispose();
        w.Dispose();
        dir.Dispose();
    }

    public virtual void TestClearFilter()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir);
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        StringField f = new StringField("color", "", Store.NO);
        doc.Add(f);
        int numDocs = AtLeast(10);
        for (int i = 0; i < numDocs; ++i)
        {
            f.SetStringValue(Random().NextBoolean() ? "red" : "blue");
            w.AddDocument(doc);
        }

        Org.Apache.Lucene.Index.DirectoryReader reader = w.GetReader();
        IndexSearcher searcher = NewSearcher(reader);
        Query query1 = new TermQuery(new Term("color", "blue"));
        // different instance yet equal
        Query query2 = new TermQuery(new Term("color", "blue"));
        LRUQueryCache queryCache = new LRUQueryCache(int.MaxValue, long.MaxValue, ((context) => true), 1);
        searcher.SetQueryCache(queryCache);
        searcher.SetQueryCachingPolicy(ALWAYS_CACHE);
        searcher.Search(new BoostQuery(new ConstantScoreQuery(query1), Random().NextFloat()), 1);
        AssertEquals(1, queryCache.CachedQueries().Count);
        queryCache.ClearQuery(query2);
        AssertTrue(queryCache.CachedQueries().IsEmpty());
        queryCache.AssertConsistent();
        reader.Dispose();
        w.Dispose();
        dir.Dispose();
    }

    // This test makes sure that by making the same assumptions as LRUQueryCache, RAMUsageTester
    // computes the same memory usage.
    [AwaitsFix(bugUrl: "https://issues.apache.org/jira/browse/LUCENE-7595")]
    public virtual void TestRamBytesUsedAgreesWithRamUsageTester()
    {
        LRUQueryCache queryCache = new LRUQueryCache(1 + Random().NextInt(5), 1 + Random().NextInt(10000), ((context) => Random().NextBoolean()), Float.POSITIVE_INFINITY);
        // an accumulator that only sums up memory usage of referenced filters and doc id sets
        RamUsageTester.Accumulator acc = new AnonymousAccumulator();
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        // serial merges so that segments do not get closed while we are measuring ram usage
        // with RamUsageTester
        Org.Apache.Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig().SetMergeScheduler(new SerialMergeScheduler());
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir, iwc);
        IList<string> colors = DummyArrays.AsList("blue", "red", "green", "yellow");
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        StringField f = new StringField("color", "", Store.NO);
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

            using (Org.Apache.Lucene.Index.DirectoryReader reader = w.GetReader())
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
    }

    private sealed class AnonymousAccumulator : RamUsageTester.Accumulator
    {
        public override long AccumulateObject(object o, long shallowSize, Dictionary<Org.Apache.Lucene.Document.Field, object> fieldValues, Collection<object> queue)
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

            if (o is Dictionary)
            {
                Dictionary<object, object> map = (Dictionary<object, object>)(o);
                queue.AddAll(map.KeySet());
                queue.AddAll(map.Values());
                long sizePerEntry = o is LinkedHashMap ? LINKED_HASHTABLE_RAM_BYTES_PER_ENTRY : HASHTABLE_RAM_BYTES_PER_ENTRY;
                return sizePerEntry * map.Count;
            }

            // follow links to other objects, but ignore their memory usage
            base.AccumulateObject(o, shallowSize, fieldValues, queue);
            return 0;
        }

        public override long AccumulateArray(object array, long shallowSize, IList<object> values, Collection<object> queue)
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
        private static int COUNTER = 0;
        private readonly int id;
        internal DummyQuery()
        {
            id = COUNTER++;
        }

        public override Weight CreateWeight(IndexSearcher searcher, ScoreMode scoreMode, float boost)
        {
            return new AnonymousConstantScoreWeight(this, boost);
        }

        private sealed class AnonymousConstantScoreWeight : ConstantScoreWeight
        {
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

        public override bool Equals(object other)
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
        LRUQueryCache queryCache = new LRUQueryCache(1000000, 10000000, ((context) => true), Float.POSITIVE_INFINITY);
        RamUsageTester.Accumulator acc = new AnonymousAccumulator1();
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir);
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        int numDocs = AtLeast(100);
        for (int i = 0; i < numDocs; ++i)
        {
            w.AddDocument(doc);
        }

        Org.Apache.Lucene.Index.DirectoryReader reader = w.GetReader();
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
        AssertEquals((double)(actualRamBytesUsed), (double)(expectedRamBytesUsed), 30.D * actualRamBytesUsed / 100.D);
        reader.Dispose();
        w.Dispose();
        dir.Dispose();
    }

    private sealed class AnonymousAccumulator1 : RamUsageTester.Accumulator
    {
        public override long AccumulateObject(object o, long shallowSize, Dictionary<Org.Apache.Lucene.Document.Field, object> fieldValues, Collection<object> queue)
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
        LRUQueryCache queryCache = new LRUQueryCache(1000000, 10000000, ((context) => true), Float.POSITIVE_INFINITY);
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir);
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        int numDocs = AtLeast(100);
        for (int i = 0; i < numDocs; ++i)
        {
            w.AddDocument(doc);
        }

        Org.Apache.Lucene.Index.DirectoryReader reader = w.GetReader();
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
    }

    public virtual void TestConsistencyWithAccountableQueries()
    {
        var queryCache = new LRUQueryCache(1, 10000000, ((context) => true), Float.POSITIVE_INFINITY);
        var dir = NewDirectory();
        var writer = new RandomIndexWriter(Random(), dir);
        writer.AddDocument(new Org.Apache.Lucene.Document.Document());
        var reader = writer.GetReader();
        var searcher = new IndexSearcher(reader);
        searcher.SetQueryCache(queryCache);
        searcher.SetQueryCachingPolicy(ALWAYS_CACHE);
        queryCache.AssertConsistent();
        var accountableQuery = new AccountableDummyQuery();
        searcher.Count(accountableQuery);
        var expectedRamBytesUsed = HASHTABLE_RAM_BYTES_PER_ENTRY + LINKED_HASHTABLE_RAM_BYTES_PER_ENTRY + accountableQuery.RamBytesUsed() + queryCache.GetChildResources().GetEnumerator().Next().RamBytesUsed();
        AssertEquals(expectedRamBytesUsed, queryCache.RamBytesUsed());
        queryCache.AssertConsistent();
        queryCache.ClearQuery(accountableQuery);
        AssertEquals(HASHTABLE_RAM_BYTES_PER_ENTRY, queryCache.RamBytesUsed());
        queryCache.AssertConsistent();
        queryCache.ClearCoreCacheKey(reader.GetContext().Leaves()[0].Reader().GetCoreCacheHelper().GetKey());
        AssertEquals(0, queryCache.RamBytesUsed());
        queryCache.AssertConsistent();
        reader.Dispose();
        writer.Dispose();
        dir.Dispose();
    }

    public virtual void TestOnUse()
    {
        LRUQueryCache queryCache = new LRUQueryCache(1 + Random().NextInt(5), 1 + Random().NextInt(1000), ((context) => Random().NextBoolean()), Float.POSITIVE_INFINITY);
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir);
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        StringField f = new StringField("color", "", Store.NO);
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

        Org.Apache.Lucene.Index.DirectoryReader reader = w.GetReader();
        IndexSearcher searcher = new IndexSearcher(reader);
        Dictionary<Query, int> actualCounts = new Dictionary();
        Dictionary<Query, int> expectedCounts = new Dictionary();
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
        LRUQueryCache queryCache = new LRUQueryCache(1, 10000000, ((context) => true), 1);
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir);
        IList<string> colors = DummyArrays.AsList("blue", "red", "green", "yellow");
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        StringField f = new StringField("color", "", Store.NO);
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

        Org.Apache.Lucene.Index.DirectoryReader reader = w.GetReader();
        int segmentCount = reader.Leaves().Count;
        IndexSearcher searcher = new IndexSearcher(reader);
        Query query = new TermQuery(new Term("color", "red"));
        Query query2 = new TermQuery(new Term("color", "blue"));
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
        AssertEquals(40 * segmentCount, queryCache.GetTotalCount());
        AssertEquals(28 * segmentCount, queryCache.GetHitCount());
        AssertEquals(12 * segmentCount, queryCache.GetMissCount());
        AssertEquals(2 * segmentCount, queryCache.GetCacheCount());
        AssertEquals(2 * segmentCount, queryCache.GetEvictionCount());
        AssertEquals(0, queryCache.GetCacheSize());
        dir.Dispose();
    }

    public virtual void TestFineGrainedStats()
    {
        Org.Apache.Lucene.Store.Directory dir1 = NewDirectory();
        RandomIndexWriter w1 = new RandomIndexWriter(Random(), dir1);
        Org.Apache.Lucene.Store.Directory dir2 = NewDirectory();
        RandomIndexWriter w2 = new RandomIndexWriter(Random(), dir2);
        IList<string> colors = DummyArrays.AsList("blue", "red", "green", "yellow");
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        StringField f = new StringField("color", "", Store.NO);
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

        Org.Apache.Lucene.Index.DirectoryReader reader1 = w1.GetReader();
        int segmentCount1 = reader1.Leaves().Count;
        IndexSearcher searcher1 = new IndexSearcher(reader1);
        Org.Apache.Lucene.Index.DirectoryReader reader2 = w2.GetReader();
        int segmentCount2 = reader2.Leaves().Count;
        IndexSearcher searcher2 = new IndexSearcher(reader2);
        Dictionary<IndexReader.CacheKey, int> indexId = new Dictionary();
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
        LRUQueryCache queryCache = new AnonymousLRUQueryCache(2, 10000000, ((context) => true), 1, indexId, hitCount1, hitCount2, missCount1, missCount2, ramBytesUsage);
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
        AssertEquals(queryCache.RamBytesUsed(), (segmentCount1 + segmentCount2) * HASHTABLE_RAM_BYTES_PER_ENTRY + ramBytesUsage.LongValue());
        AssertEquals(queryCache.GetCacheSize(), cacheSize.LongValue());
        reader1.Dispose();
        reader2.Dispose();
        w1.Dispose();
        w2.Dispose();
        AssertEquals(queryCache.RamBytesUsed(), ramBytesUsage.LongValue());
        AssertEquals(0, cacheSize.LongValue());
        queryCache.Clear();
        AssertEquals(0, ramBytesUsage.LongValue());
        AssertEquals(0, cacheSize.LongValue());
        dir1.Dispose();
        dir2.Dispose();
    }

    private sealed class AnonymousLRUQueryCache : LRUQueryCache
    {
        protected override void OnHit(object readerCoreKey, Query query)
        {
            base.OnHit(readerCoreKey, query);
            switch (indexId[readerCoreKey])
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
            switch (indexId[readerCoreKey])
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
        private readonly System.Predicate<Org.Apache.Lucene.Index.LeafReaderContext> leavesToCache;
        private readonly float skipCacheFactor;
        private readonly Dictionary<IndexReader.CacheKey, int> indexId;
        private readonly AtomicInt64 hitCount1;
        private readonly AtomicInt64 hitCount2;
        private readonly AtomicInt64 missCount1;
        private readonly AtomicInt64 missCount2;
        private readonly AtomicInt64 ramBytesUsage;
        public AnonymousLRUQueryCache(int maxSize, long maxRamBytesUsed, System.Predicate<Org.Apache.Lucene.Index.LeafReaderContext> leavesToCache, float skipCacheFactor, Dictionary<IndexReader.CacheKey, int> indexId, AtomicInt64 hitCount1, AtomicInt64 hitCount2, AtomicInt64 missCount1, AtomicInt64 missCount2, AtomicInt64 ramBytesUsage) : base(maxSize, maxRamBytesUsed, leavesToCache, skipCacheFactor)
        {
            this.indexId = indexId;
            this.hitCount1 = hitCount1;
            this.hitCount2 = hitCount2;
            this.missCount1 = missCount1;
            this.missCount2 = missCount2;
            this.ramBytesUsage = ramBytesUsage;
        }
    }

    public virtual void TestUseRewrittenQueryAsCacheKey()
    {
        Query expectedCacheKey = new TermQuery(new Term("foo", "bar"));
        BooleanQuery.Builder query = new BooleanQuery.Builder();
        query.Add(new BoostQuery(expectedCacheKey, 42F), Occur.MUST);
        LRUQueryCache queryCache = new LRUQueryCache(1000000, 10000000, ((context) => Random().NextBoolean()), Float.POSITIVE_INFINITY);
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir);
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new StringField("foo", "bar", Store.YES));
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
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir);
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new StringField("foo", "bar", Store.YES));
        doc.Add(new StringField("foo", "quux", Store.YES));
        w.AddDocument(doc);
        w.Commit();
        IndexReader reader = w.GetReader();
        IndexSearcher searcher = NewSearcher(reader);
        w.Dispose();
        LRUQueryCache queryCache = new LRUQueryCache(1000000, 10000000, ((context) => true), Float.POSITIVE_INFINITY);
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
        AssertEquals(Collections.EmptySet(), new HashSet(queryCache.CachedQueries()));
        searcher.Search(bq.Build(), 1);
        AssertEquals(new HashSet(Arrays.AsList(filter, mustNot)), new HashSet(queryCache.CachedQueries()));
        queryCache.Clear();
        AssertEquals(Collections.EmptySet(), new HashSet(queryCache.CachedQueries()));
        searcher.Search(new ConstantScoreQuery(bq.Build()), 1);
        AssertEquals(new HashSet(Arrays.AsList(bq2.Build(), must, filter, mustNot)), new HashSet(queryCache.CachedQueries()));
        reader.Dispose();
        dir.Dispose();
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
            return new MatchAllDocsQuery();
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
                    Org.Apache.Lucene.Search.BooleanClause.Occur occur = RandomPicks.RandomFrom(Random(), Occur.Values());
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
                return new MatchAllDocsQuery();
            case 4:
                return new ConstantScoreQuery(BuildRandomQuery(level + 1));
            case 5:
                IList<Query> disjuncts = new List();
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
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir);
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        TextField f = new TextField("foo", "foo", Store.NO);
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

        LRUQueryCache queryCache = new LRUQueryCache(maxSize, maxRamBytesUsed, ((context) => Random().NextBoolean()), Float.POSITIVE_INFINITY);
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
            }
        }

        queryCache.AssertConsistent();
        w.Dispose();
        reader.Dispose();
        dir.Dispose();
        queryCache.AssertConsistent();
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

        public override bool Equals(object other)
        {
            return SameClassAs(other) && i[0] == ((BadQuery)(other)).i[0];
        }
    }

    [AwaitsFix(bugUrl: "https://issues.apache.org/jira/browse/LUCENE-7604")]
    public virtual void TestDetectMutatedQueries()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir);
        w.AddDocument(new Org.Apache.Lucene.Document.Document());
        IndexReader reader = w.GetReader();
        // size of 1 so that 2nd query evicts from the cache
        LRUQueryCache queryCache = new LRUQueryCache(1, 10000, ((context) => true), Float.POSITIVE_INFINITY);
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
            searcher.Search(new MatchAllDocsQuery(), DummyTotalHitCountCollector.CreateManager());
            Fail();
        }
        catch (ConcurrentModificationException e)
        {
        }
        catch (Exception e)
        {
            // expected: wrapped when executor is in use
            Exception cause = e.GetCause();
            AssertTrue(cause is ExecutionException);
            AssertTrue(cause.GetCause() is ConcurrentModificationException);
        }

        IOUtils.Dispose(w, reader, dir);
    }

    public virtual void TestRefuseToCacheTooLargeEntries()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir);
        for (int i = 0; i < 100; ++i)
        {
            w.AddDocument(new Org.Apache.Lucene.Document.Document());
        }

        IndexReader reader = w.GetReader();
        // size of 1 byte
        LRUQueryCache queryCache = new LRUQueryCache(1, 1, ((context) => Random().NextBoolean()), Float.POSITIVE_INFINITY);
        IndexSearcher searcher = NewSearcher(reader);
        searcher.SetQueryCache(queryCache);
        searcher.SetQueryCachingPolicy(ALWAYS_CACHE);
        searcher.Count(new MatchAllDocsQuery());
        AssertEquals(0, queryCache.GetCacheCount());
        AssertEquals(0, queryCache.GetEvictionCount());
        reader.Dispose();
        w.Dispose();
        dir.Dispose();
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
        using (Org.Apache.Lucene.Store.Directory directory = NewDirectory())
        {
            using (RandomIndexWriter indexWriter = new RandomIndexWriter(Random(), directory, NewIndexWriterConfig().SetMergePolicy(NoMergePolicy.INSTANCE)))
            {
                Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
                doc.Add(new StringField("f", "bar", Store.NO));
                indexWriter.AddDocument(doc);
                if (Random().NextBoolean())
                {
                    indexWriter.GetReader().Dispose();
                }

                doc = new Org.Apache.Lucene.Document.Document();
                doc.Add(new StringField("f", "foo", Store.NO));
                doc.Add(new StringField("f", "bar", Store.NO));
                indexWriter.AddDocument(doc);
                indexWriter.Commit();
            }

            using (IndexReader indexReader = DirectoryReader.Open(directory))
            {
                FrequencyCountingPolicy policy = new FrequencyCountingPolicy();
                IndexSearcher indexSearcher = new IndexSearcher(indexReader);
                indexSearcher.SetQueryCache(new LRUQueryCache(100, 10240, ((context) => Random().NextBoolean()), Float.POSITIVE_INFINITY));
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
            }
        }
    }

    private class FrequencyCountingPolicy : QueryCachingPolicy
    {
        private readonly Dictionary<Query, AtomicInt32> counts = new Dictionary();
        public virtual int Frequency(Query query)
        {
            AtomicInt32 count;
            lock (counts)
            {
                count = counts[query];
            }

            return count != null ? count.Get() : 0;
        }

        public virtual void OnUse(Query query)
        {
            AtomicInt32 count;
            lock (counts)
            {
                count = counts.ComputeIfAbsent(query, ((k) => new AtomicInt32()));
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
        protected WeightWrapper(Weight @in, AtomicBoolean scorerCalled, AtomicBoolean bulkScorerCalled) : base(@in)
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
                return this.pclass.pclass.@in.BulkScorer(context);
            }

            public override long Cost()
            {
                return scorer.GetEnumerator().Cost();
            }

            private readonly WeightWrapper pclass;
            private readonly var scorer;
            private readonly LeafReaderContext context;
            public AnonymousScorerSupplier(WeightWrapper pclass, var scorer, LeafReaderContext context)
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
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir);
        w.AddDocument(new Org.Apache.Lucene.Document.Document());
        IndexReader reader = w.GetReader();
        w.Dispose();
        IndexSearcher searcher = NewSearcher(reader);
        LeafReaderContext leaf = searcher.GetIndexReader().Leaves()[0];
        AtomicBoolean scorerCalled = new AtomicBoolean();
        AtomicBoolean bulkScorerCalled = new AtomicBoolean();
        LRUQueryCache cache = new LRUQueryCache(1, long.MaxValue, ((context) => true), Float.POSITIVE_INFINITY);
        // test that the bulk scorer is propagated when a scorer should not be cached
        Weight weight = searcher.CreateWeight(new MatchAllDocsQuery(), ScoreMode.COMPLETE_NO_SCORES, 1);
        weight = new WeightWrapper(weight, scorerCalled, bulkScorerCalled);
        weight = cache.DoCache(weight, NEVER_CACHE);
        weight.BulkScorer(leaf);
        AssertTrue(bulkScorerCalled.Get());
        AssertFalse(scorerCalled.Get());
        AssertEquals(0, cache.GetCacheCount());
        searcher.GetIndexReader().Dispose();
        dir.Dispose();
    }

    public virtual void TestEvictEmptySegmentCache()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir);
        w.AddDocument(new Org.Apache.Lucene.Document.Document());
        Org.Apache.Lucene.Index.DirectoryReader reader = w.GetReader();
        IndexSearcher searcher = NewSearcher(reader);
        LRUQueryCache queryCache = new AnonymousLRUQueryCache1(2, 100000, ((context) => true), Float.POSITIVE_INFINITY);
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
    }

    private sealed class AnonymousLRUQueryCache1 : LRUQueryCache
    {
        protected override void OnDocIdSetEviction(object readerCoreKey, int numEntries, long sumRamBytesUsed)
        {
            base.OnDocIdSetEviction(readerCoreKey, numEntries, sumRamBytesUsed);
            AssertTrue(numEntries > 0);
        }
    }

    public virtual void TestMinSegmentSizePredicate()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriterConfig iwc = new Org.Apache.Lucene.Index.IndexWriterConfig().SetMergePolicy(NoMergePolicy.INSTANCE);
        Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, iwc);
        Action<int> newSegment = ((numDocs) =>
        {
            try
            {
                for (int i = 0; i < numDocs; i++)
                {
                    w.AddDocument(new Org.Apache.Lucene.Document.Document());
                }

                w.Flush();
            }
            catch (System.IO.IOException e)
            {
                throw new System.IO.IOException(e);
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

        Org.Apache.Lucene.Index.DirectoryReader reader = DirectoryReader.Open(w);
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
        public DummyDirectoryReader(Org.Apache.Lucene.Index.DirectoryReader @in) : base(@in, new AnonymousOrgApacheLuceneIndexFilterDirectoryReaderSubReaderWrapper())
        {
        }

        private sealed class AnonymousFilterLeafReader : FilterLeafReader
        {
            public override CacheHelper GetCoreCacheHelper()
            {
                return null;
            }

            public override CacheHelper GetReaderCacheHelper()
            {
                return null;
            }
        }

        private sealed class AnonymousOrgApacheLuceneIndexFilterDirectoryReaderSubReaderWrapper : Org.Apache.Lucene.Index.FilterDirectoryReader.SubReaderWrapper
        {
            public override LeafReader Wrap(LeafReader reader)
            {
                return new AnonymousFilterLeafReader(reader);
            }
        }

        protected override Org.Apache.Lucene.Index.DirectoryReader DoWrapDirectoryReader(Org.Apache.Lucene.Index.DirectoryReader @in)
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
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig().SetMergePolicy(NoMergePolicy.INSTANCE);
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir, iwc);
        w.AddDocument(new Org.Apache.Lucene.Document.Document());
        Org.Apache.Lucene.Index.DirectoryReader reader = new DummyDirectoryReader(w.GetReader());
        IndexSearcher searcher = NewSearcher(reader);
        searcher.SetQueryCachingPolicy(ALWAYS_CACHE);
        // don't cache if the reader does not expose a cache helper
        AssertNull(reader.Leaves()[0].Reader().GetCoreCacheHelper());
        LRUQueryCache cache = new LRUQueryCache(2, 10000, ((context) => true), Float.POSITIVE_INFINITY);
        searcher.SetQueryCache(cache);
        AssertEquals(0, searcher.Count(new DummyQuery()));
        AssertEquals(0, cache.GetCacheCount());
        reader.Dispose();
        w.Dispose();
        dir.Dispose();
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

        public override bool Equals(object obj)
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
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig().SetMergePolicy(NoMergePolicy.INSTANCE);
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir, iwc);
        w.AddDocument(new Org.Apache.Lucene.Document.Document());
        Org.Apache.Lucene.Index.DirectoryReader reader = w.GetReader();
        IndexSearcher searcher = NewSearcher(reader);
        searcher.SetQueryCachingPolicy(ALWAYS_CACHE);
        LRUQueryCache cache = new LRUQueryCache(2, 10000, ((context) => true), Float.POSITIVE_INFINITY);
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
    }

    private class DummyQuery2 : Query
    {
        private readonly AtomicBoolean scorerCreated;
        internal DummyQuery2(AtomicBoolean scorerCreated)
        {
            this.scorerCreated = scorerCreated;
        }

        public override Weight CreateWeight(IndexSearcher searcher, ScoreMode scoreMode, float boost)
        {
            return new AnonymousConstantScoreWeight2(this, boost, boost, scoreMode);
        }

        private sealed class AnonymousScorerSupplier1 : ScorerSupplier
        {
            public override Scorer Get(long leadCost)
            {
                this.pclass.scorerCreated.Set(true);
                return scorer;
            }

            public override long Cost()
            {
                return 1;
            }

            private readonly AnonymousConstantScoreWeight2 pclass;
            private readonly var scorer;
            public AnonymousScorerSupplier1(AnonymousConstantScoreWeight2 pclass, var scorer)
            {
                this.pclass = pclass;
                this.scorer = scorer;
            }
        }

        private sealed class AnonymousConstantScoreWeight2 : ConstantScoreWeight
        {
            public override bool IsCacheable(LeafReaderContext ctx)
            {
                return true;
            }

            public override ScorerSupplier ScorerSupplier(LeafReaderContext context)
            {
                var scorer = new ConstantScoreScorer(boost, scoreMode, DocIdSetIterator.All(1));
                return new AnonymousScorerSupplier1(this, scorer);
            }

            private readonly Org.Apache.Lucene.Search.Query query;
            private readonly float boost;
            private readonly float boost;
            private readonly ScoreMode scoreMode;
            public AnonymousConstantScoreWeight2(Org.Apache.Lucene.Search.Query query, float boost, float boost, ScoreMode scoreMode) : base(query, boost)
            {
                this.boost = boost;
                this.boost = boost;
                this.scoreMode = scoreMode;
            }
        }

        public override void Visit(QueryVisitor visitor)
        {
        }

        public override bool Equals(object other)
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
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig().SetMergePolicy(NoMergePolicy.INSTANCE);
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir, iwc);
        w.AddDocument(new Org.Apache.Lucene.Document.Document());
        Org.Apache.Lucene.Index.DirectoryReader reader = w.GetReader();
        IndexSearcher searcher = NewSearcher(reader);
        searcher.SetQueryCachingPolicy(NEVER_CACHE);
        LRUQueryCache cache = new LRUQueryCache(1, 1000);
        searcher.SetQueryCache(cache);
        AtomicBoolean scorerCreated = new AtomicBoolean(false);
        Query query = new DummyQuery2(scorerCreated);
        Weight weight = searcher.CreateWeight(searcher.Rewrite(query), ScoreMode.COMPLETE_NO_SCORES, 1);
        ScorerSupplier supplier = weight.ScorerSupplier(searcher.GetIndexReader().Leaves()[0]);
        AssertFalse(scorerCreated.Get());
        supplier[Random().NextLong() & 0x7FFFFFFFFFFFFFFFL];
        AssertTrue(scorerCreated.Get());
        reader.Dispose();
        w.Dispose();
        dir.Dispose();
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

        public override bool Equals(object obj)
        {
            return SameClassAs(obj);
        }

        public override int GetHashCode()
        {
            return 0;
        }

        public override Weight CreateWeight(IndexSearcher searcher, ScoreMode scoreMode, float boost)
        {
            return new AnonymousConstantScoreWeight3(this, 1, this);
        }

        private sealed class AnonymousScorerSupplier2 : ScorerSupplier
        {
            public override Scorer Get(long leadCost)
            {
                this.pclass.scorerCreatedCount.IncrementAndGet();
                return new ConstantScoreScorer(1, scoreMode, DocIdSetIterator.All(context.Reader().MaxDoc()));
            }

            public override long Cost()
            {
                return context.Reader().MaxDoc();
            }

            private readonly AnonymousConstantScoreWeight3 pclass;
            private readonly LeafReaderContext context;
            public AnonymousScorerSupplier2(AnonymousConstantScoreWeight3 pclass, LeafReaderContext context)
            {
                this.pclass = pclass;
                this.context = context;
            }
        }

        private sealed class AnonymousConstantScoreWeight3 : ConstantScoreWeight
        {
            public override ScorerSupplier ScorerSupplier(LeafReaderContext context)
            {
                return new AnonymousScorerSupplier2(this, context);
            }

            public override bool IsCacheable(LeafReaderContext ctx)
            {
                return DocValues.IsCacheable(ctx, this.pclass.field);
            }

            private readonly Org.Apache.Lucene.Search.Query query;
            private readonly float score;
            private readonly DVCacheQuery pclass;
            public AnonymousConstantScoreWeight3(Org.Apache.Lucene.Search.Query query, float score, DVCacheQuery pclass) : base(query, score)
            {
                this.pclass = pclass;
            }
        }

        public override void Visit(QueryVisitor visitor)
        {
        }
    }

    public virtual void TestDocValuesUpdatesDontBreakCache()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig().SetMergePolicy(NoMergePolicy.INSTANCE);
        Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, iwc);
        w.AddDocument(new Org.Apache.Lucene.Document.Document());
        w.Commit();
        Org.Apache.Lucene.Index.DirectoryReader reader = DirectoryReader.Open(w);
        // IMPORTANT:
        // Don't use newSearcher(), because that will sometimes use an ExecutorService, and
        // we need to be single threaded to ensure that LRUQueryCache doesn't skip the cache
        // due to thread contention
        IndexSearcher searcher = new AssertingIndexSearcher(Random(), reader);
        searcher.SetQueryCachingPolicy(ALWAYS_CACHE);
        LRUQueryCache cache = new LRUQueryCache(1, 10000, ((context) => true), Float.POSITIVE_INFINITY);
        searcher.SetQueryCache(cache);
        DVCacheQuery query = new DVCacheQuery("field");
        AssertEquals(1, searcher.Count(query));
        AssertEquals(1, query.scorerCreatedCount.Get());
        AssertEquals(1, searcher.Count(query));
        // should be cached
        AssertEquals(1, query.scorerCreatedCount.Get());
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new NumericDocValuesField("field", 1));
        doc.Add(NewTextField("text", "text", Store.NO));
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
    }

    public virtual void TestQueryCacheSoftUpdate()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig().SetSoftDeletesField("soft_delete");
        Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, iwc);
        LRUQueryCache queryCache = new LRUQueryCache(10, 1000 * 1000, ((ctx) => true), Float.POSITIVE_INFINITY);
        IndexSearcher.SetDefaultQueryCache(queryCache);
        IndexSearcher.SetDefaultQueryCachingPolicy(ALWAYS_CACHE);
        SearcherManager sm = new SearcherManager(w, new SearcherFactory());
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new StringField("id", "1", org.apache.lucene.document.Field.Store.YES));
        w.AddDocument(doc);
        doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new StringField("id", "2", org.apache.lucene.document.Field.Store.YES));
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
            Org.Apache.Lucene.Document.Document tombstone = new Org.Apache.Lucene.Document.Document();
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
        AssertEquals(0, queryCache.GetCacheSize());
        AssertEquals(1, queryCache.GetEvictionCount());
        sm.Dispose();
        w.Dispose();
        dir.Dispose();
    }

    public virtual void TestBulkScorerLocking()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig().SetMergePolicy(NoMergePolicy.INSTANCE).SetMaxBufferedDocs(-1);
        Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, iwc);
        int numDocs = AtLeast(10);
        Org.Apache.Lucene.Document.Document emptyDoc = new Org.Apache.Lucene.Document.Document();
        for (int d = 0; d < numDocs; ++d)
        {
            for (int i = Random().NextInt(5000); i >= 0; --i)
            {
                w.AddDocument(emptyDoc);
            }

            Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
            foreach (string value in DummyArrays.AsList("foo", "bar", "baz"))
            {
                if (Random().NextBoolean())
                {
                    doc.Add(new StringField("field", value, Store.NO));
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

        Org.Apache.Lucene.Index.DirectoryReader reader = DirectoryReader.Open(w);
        Org.Apache.Lucene.Index.DirectoryReader noCacheReader = new DummyDirectoryReader(reader);
        LRUQueryCache cache = new LRUQueryCache(1, 100000, ((context) => true), Float.POSITIVE_INFINITY);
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
                throw new Exception(e);
            }
        }));
        t.Start();
        t.Join();
    }

    public virtual void TestSkipCachingForRangeQuery()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir);
        Org.Apache.Lucene.Document.Document doc1 = new Org.Apache.Lucene.Document.Document();
        doc1.Add(new StringField("name", "tom", Store.YES));
        doc1.Add(new LongPoint("age", 15));
        doc1.Add(new SortedNumericDocValuesField("age", 15));
        Org.Apache.Lucene.Document.Document doc2 = new Org.Apache.Lucene.Document.Document();
        doc2.Add(new StringField("name", "alice", Store.YES));
        doc2.Add(new LongPoint("age", 20));
        doc2.Add(new SortedNumericDocValuesField("age", 20));
        w.AddDocuments(Arrays.AsList(doc1, doc2));
        IndexReader reader = w.GetReader();
        IndexSearcher searcher = NewSearcher(reader);
        searcher.SetQueryCachingPolicy(ALWAYS_CACHE);
        w.Dispose();
        // lead cost is 1, cost of subQuery1 is 1, cost of subQuery2 is 2
        BooleanQuery.Builder bq = new BooleanQuery.Builder();
        TermQuery subQuery1 = new TermQuery(new Term("name", "tom"));
        IndexOrDocValuesQuery subQuery2 = new IndexOrDocValuesQuery(LongPoint.NewRangeQuery("age", 10, 30), SortedNumericDocValuesField.NewSlowRangeQuery("age", 10, 30));
        BooleanQuery query = bq.Add(subQuery1, Occur.FILTER).Add(subQuery2, Occur.FILTER).Build();
        HashSet<Query> cacheSet = new HashSet();
        // only term query is cached
        LRUQueryCache partCache = new LRUQueryCache(1000000, 10000000, ((context) => true), 1);
        searcher.SetQueryCache(partCache);
        searcher.Search(query, 1);
        cacheSet.Add(subQuery1);
        AssertEquals(cacheSet, new HashSet(partCache.CachedQueries()));
        // both queries are cached
        LRUQueryCache allCache = new LRUQueryCache(1000000, 10000000, ((context) => true), Float.POSITIVE_INFINITY);
        searcher.SetQueryCache(allCache);
        searcher.Search(query, 1);
        cacheSet.Add(subQuery2);
        AssertEquals(cacheSet, new HashSet(allCache.CachedQueries()));
        reader.Dispose();
        dir.Dispose();
    }

    public virtual void TestCountDelegation()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir);
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new StringField("foo", "bar", Store.NO));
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
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir);
        Org.Apache.Lucene.Document.Document doc1 = new Org.Apache.Lucene.Document.Document();
        doc1.Add(new StringField("name", "tom", Store.YES));
        doc1.Add(new StringField("hobby", "movie", Store.YES));
        Org.Apache.Lucene.Document.Document doc2 = new Org.Apache.Lucene.Document.Document();
        doc2.Add(new StringField("name", "alice", Store.YES));
        doc2.Add(new StringField("hobby", "book", Store.YES));
        Org.Apache.Lucene.Document.Document doc3 = new Org.Apache.Lucene.Document.Document();
        doc3.Add(new StringField("name", "alice", Store.YES));
        doc3.Add(new StringField("hobby", "movie", Store.YES));
        w.AddDocuments(Arrays.AsList(doc1, doc2, doc3));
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
        HashSet<Query> cacheSet = new HashSet();
        // both queries are not cached
        LRUQueryCache partCache = new LRUQueryCache(1000000, 10000000, ((context) => true), 1);
        searcher.SetQueryCache(partCache);
        searcher.Search(query, 1);
        AssertEquals(cacheSet, new HashSet(partCache.CachedQueries()));
        // only subQuery1 is cached
        LRUQueryCache allCache = new LRUQueryCache(1000000, 10000000, ((context) => true), Float.POSITIVE_INFINITY);
        searcher.SetQueryCache(allCache);
        searcher.Search(query, 1);
        cacheSet.Add(subQuery1);
        AssertEquals(cacheSet, new HashSet(allCache.CachedQueries()));
        reader.Dispose();
        dir.Dispose();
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
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir, NewIndexWriterConfig().SetMergePolicy(NoMergePolicy.INSTANCE));
        Org.Apache.Lucene.Document.Document doc1 = new Org.Apache.Lucene.Document.Document();
        doc1.Add(new TextField("words", "tom ran", Store.NO));
        Org.Apache.Lucene.Document.Document doc2 = new Org.Apache.Lucene.Document.Document();
        doc2.Add(new TextField("words", "alice ran", Store.NO));
        doc2.Add(new StringField("f", "a", Store.NO));
        Org.Apache.Lucene.Document.Document doc3 = new Org.Apache.Lucene.Document.Document();
        doc3.Add(new TextField("words", "alice ran", Store.NO));
        doc3.Add(new StringField("f", "b", Store.NO));
        w.AddDocuments(Arrays.AsList(doc1, doc2, doc3));
        using (IndexReader reader = w.GetReader())
        {
            IndexSearcher searcher = NewSearcher(reader);
            searcher.SetQueryCachingPolicy(ALWAYS_CACHE);
            LRUQueryCache allCache = new LRUQueryCache(1000000, 10000000, ((context) => true), Float.POSITIVE_INFINITY);
            searcher.SetQueryCache(allCache);
            Weight weight = searcher.CreateWeight(query, ScoreMode.COMPLETE_NO_SCORES, 1);
            LeafReaderContext context = GetOnlyLeafReader(reader).GetContext();
            // We don't have a fast count before the cache is filled
            AssertEquals(-1, weight.Count(context));
            // Fetch the scorer to populate the cache
            weight.Scorer(context);
            AssertEquals(List.Of(query), allCache.CachedQueries());
            // Now we *do* have a fast count
            AssertEquals(2, weight.Count(context));
        }

        w.DeleteDocuments(new TermQuery(new Term("f", new BytesRef("b"))));
        using (IndexReader reader = w.GetReader())
        {
            IndexSearcher searcher = NewSearcher(reader);
            searcher.SetQueryCachingPolicy(ALWAYS_CACHE);
            LRUQueryCache allCache = new LRUQueryCache(1000000, 10000000, ((context) => true), Float.POSITIVE_INFINITY);
            searcher.SetQueryCache(allCache);
            Weight weight = searcher.CreateWeight(query, ScoreMode.COMPLETE_NO_SCORES, 1);
            LeafReaderContext context = GetOnlyLeafReader(reader).GetContext();
            // We don't have a fast count before the cache is filled
            AssertEquals(-1, weight.Count(context));
            // Fetch the scorer to populate the cache
            weight.Scorer(context);
            AssertEquals(List.Of(query), allCache.CachedQueries());
            // We still don't have a fast count because we have deleted documents
            AssertEquals(-1, weight.Count(context));
        }

        w.Dispose();
        dir.Dispose();
    }
}