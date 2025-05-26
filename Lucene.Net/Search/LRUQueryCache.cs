using static Org.Apache.Lucene.Util.RamUsageEstimator;
using Org.Apache.Lucene.Index;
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
public class LRUQueryCache : QueryCache, Accountable
{
    private readonly int maxSize;
    private readonly long maxRamBytesUsed;
    private readonly Predicate<LeafReaderContext> leavesToCache;
    // maps queries that are contained in the cache to a singleton so that this
    // cache does not store several copies of the same query
    private readonly Dictionary<Query, Query> uniqueQueries;
    // The contract between this set and the per-leaf caches is that per-leaf caches
    // are only allowed to store sub-sets of the queries that are contained in
    // mostRecentlyUsedQueries. This is why write operations are performed under a lock
    private readonly HashSet<Query> mostRecentlyUsedQueries;
    private readonly Dictionary<IndexReader.CacheKey, LeafCache> cache;
    private readonly ReentrantReadWriteLock.ReadLock readLock;
    private readonly ReentrantReadWriteLock.WriteLock writeLock;
    private readonly float skipCacheFactor;
    private readonly LongAdder hitCount;
    private readonly LongAdder missCount;
    // these variables are volatile so that we do not need to sync reads
    // but increments need to be performed under the lock
    private volatile long ramBytesUsed;
    private volatile long cacheCount;
    private volatile long cacheSize;
    /// <summary>
    /// Expert: Create a new instance that will cache at most <code>maxSize</code> queries with at most
    /// <code>maxRamBytesUsed</code> bytes of memory, only on leaves that satisfy {@code
    /// leavesToCache}.
    /// 
    /// <p>Also, clauses whose cost is {@code skipCacheFactor} times more than the cost of the
    /// top-level query will not be cached in order to not slow down queries too much.
    /// </summary>
    public LRUQueryCache(int maxSize, long maxRamBytesUsed, Predicate<LeafReaderContext> leavesToCache, float skipCacheFactor)
    {
        this.maxSize = maxSize;
        this.maxRamBytesUsed = maxRamBytesUsed;
        this.leavesToCache = leavesToCache;
        if (skipCacheFactor >= 1 == false)
        {
            // NaN >= 1 evaluates false
            throw new ArgumentException("skipCacheFactor must be no less than 1, get " + skipCacheFactor);
        }

        this.skipCacheFactor = skipCacheFactor;
        uniqueQueries = Collections.SynchronizedMap(new LinkedHashMap(16, 0.75F, true));
        mostRecentlyUsedQueries = uniqueQueries.KeySet();
        cache = new IdentityHashMap();
        ReentrantReadWriteLock @lock = new ReentrantReadWriteLock();
        writeLock = @lock.WriteLock();
        readLock = @lock.ReadLock();
        ramBytesUsed = 0;
        hitCount = new LongAdder();
        missCount = new LongAdder();
    }

    /// <summary>
    /// Create a new instance that will cache at most <code>maxSize</code> queries with at most <code>
    /// maxRamBytesUsed</code> bytes of memory. Queries will only be cached on leaves that have more
    /// than 10k documents and have more than half of the average documents per leave of the index.
    /// This should guarantee that all leaves from the upper {@link TieredMergePolicy tier} will be
    /// cached. Only clauses whose cost is at most 100x the cost of the top-level query will be cached
    /// in order to not hurt latency too much because of caching.
    /// </summary>
    public LRUQueryCache(int maxSize, long maxRamBytesUsed) : this(maxSize, maxRamBytesUsed, new MinSegmentSizePredicate(10000), 10)
    {
    }

    // pkg-private for testing
    internal class MinSegmentSizePredicate : Predicate<LeafReaderContext>
    {
        private readonly int minSize;
        internal MinSegmentSizePredicate(int minSize)
        {
            this.minSize = minSize;
        }

        public virtual bool Test(LeafReaderContext context)
        {
            int maxDoc = context.Reader().MaxDoc();
            if (maxDoc < minSize)
            {
                return false;
            }

            IndexReaderContext topLevelContext = ReaderUtil.GetTopLevelContext(context);
            int averageTotalDocs = topLevelContext.Reader().MaxDoc() / topLevelContext.Leaves().Count;
            return maxDoc * 2 > averageTotalDocs;
        }
    }

    /// <summary>
    /// Expert: callback when there is a cache hit on a given query. Implementing this method is
    /// typically useful in order to compute more fine-grained statistics about the query cache.
    /// </summary>
    /// <remarks>
    /// @see#onMiss
    /// @lucene.experimental
    /// </remarks>
    protected virtual void OnHit(object readerCoreKey, Query query)
    {
        hitCount.Add(1);
    }

    /// <summary>
    /// Expert: callback when there is a cache miss on a given query.
    /// </summary>
    /// <remarks>
    /// @see#onHit
    /// @lucene.experimental
    /// </remarks>
    protected virtual void OnMiss(object readerCoreKey, Query query)
    {
        if (!(query != null))
            Debug.Fail("query!=null");
        missCount.Add(1);
    }

    /// <summary>
    /// Expert: callback when a query is added to this cache. Implementing this method is typically
    /// useful in order to compute more fine-grained statistics about the query cache.
    /// </summary>
    /// <remarks>
    /// @see#onQueryEviction
    /// @lucene.experimental
    /// </remarks>
    protected virtual void OnQueryCache(Query query, long ramBytesUsed)
    {
        if (!(writeLock.IsHeldByCurrentThread()))
            Debug.Fail("writeLock.IsHeldByCurrentThread()");
        this.ramBytesUsed += ramBytesUsed;
    }

    /// <summary>
    /// Expert: callback when a query is evicted from this cache.
    /// </summary>
    /// <remarks>
    /// @see#onQueryCache
    /// @lucene.experimental
    /// </remarks>
    protected virtual void OnQueryEviction(Query query, long ramBytesUsed)
    {
        if (!(writeLock.IsHeldByCurrentThread()))
            Debug.Fail("writeLock.IsHeldByCurrentThread()");
        this.ramBytesUsed -= ramBytesUsed;
    }

    /// <summary>
    /// Expert: callback when a {@link DocIdSet} is added to this cache. Implementing this method is
    /// typically useful in order to compute more fine-grained statistics about the query cache.
    /// </summary>
    /// <remarks>
    /// @see#onDocIdSetEviction
    /// @lucene.experimental
    /// </remarks>
    protected virtual void OnDocIdSetCache(object readerCoreKey, long ramBytesUsed)
    {
        if (!(writeLock.IsHeldByCurrentThread()))
            Debug.Fail("writeLock.IsHeldByCurrentThread()");
        cacheSize += 1;
        cacheCount += 1;
        this.ramBytesUsed += ramBytesUsed;
    }

    /// <summary>
    /// Expert: callback when one or more {@link DocIdSet}s are removed from this cache.
    /// </summary>
    /// <remarks>
    /// @see#onDocIdSetCache
    /// @lucene.experimental
    /// </remarks>
    protected virtual void OnDocIdSetEviction(object readerCoreKey, int numEntries, long sumRamBytesUsed)
    {
        if (!(writeLock.IsHeldByCurrentThread()))
            Debug.Fail("writeLock.IsHeldByCurrentThread()");
        this.ramBytesUsed -= sumRamBytesUsed;
        cacheSize -= numEntries;
    }

    /// <summary>
    /// Expert: callback when the cache is completely cleared.
    /// </summary>
    /// <remarks>@lucene.experimental</remarks>
    protected virtual void OnClear()
    {
        if (!(writeLock.IsHeldByCurrentThread()))
            Debug.Fail("writeLock.IsHeldByCurrentThread()");
        ramBytesUsed = 0;
        cacheSize = 0;
    }

    /// <summary>
    /// Whether evictions are required.
    /// </summary>
    internal virtual bool RequiresEviction()
    {
        if (!(writeLock.IsHeldByCurrentThread()))
            Debug.Fail("writeLock.IsHeldByCurrentThread()");
        int size = mostRecentlyUsedQueries.Count;
        if (size == 0)
        {
            return false;
        }
        else
        {
            return size > maxSize || RamBytesUsed() > maxRamBytesUsed;
        }
    }

    internal virtual CacheAndCount Get(Query key, IndexReader.CacheHelper cacheHelper)
    {
        if (!(key is BoostQuery == false))
            Debug.Fail("keyisBoostQuery==false");
        if (!(key is ConstantScoreQuery == false))
            Debug.Fail("keyisConstantScoreQuery==false");
        IndexReader.CacheKey readerKey = cacheHelper.GetKey();
        LeafCache leafCache = cache[readerKey];
        if (leafCache == null)
        {
            OnMiss(readerKey, key);
            return null;
        }

        // this get call moves the query to the most-recently-used position
        Query singleton = uniqueQueries[key];
        if (singleton == null)
        {
            OnMiss(readerKey, key);
            return null;
        }

        CacheAndCount cached = leafCache[singleton];
        if (cached == null)
        {
            OnMiss(readerKey, singleton);
        }
        else
        {
            OnHit(readerKey, singleton);
        }

        return cached;
    }

    private void PutIfAbsent(Query query, CacheAndCount cached, IndexReader.CacheHelper cacheHelper)
    {
        if (!(query is BoostQuery == false))
            Debug.Fail("queryisBoostQuery==false");
        if (!(query is ConstantScoreQuery == false))
            Debug.Fail("queryisConstantScoreQuery==false");
        // under a lock to make sure that mostRecentlyUsedQueries and cache remain sync'ed
        writeLock.Lock();
        try
        {
            Query singleton = uniqueQueries.PutIfAbsent(query, query);
            if (singleton == null)
            {
                OnQueryCache(query, GetRamBytesUsed(query));
            }
            else
            {
                query = singleton;
            }

            IndexReader.CacheKey key = cacheHelper.GetKey();
            LeafCache leafCache = cache[key];
            if (leafCache == null)
            {
                leafCache = new LeafCache(key);
                LeafCache previous = cache.Put(key, leafCache);
                ramBytesUsed += HASHTABLE_RAM_BYTES_PER_ENTRY;
                if (!(previous == null))
                    Debug.Fail("previous==null");
                // we just created a new leaf cache, need to register a close listener
                cacheHelper.AddClosedListener(this.ClearCoreCacheKey());
            }

            leafCache.PutIfAbsent(query, cached);
            EvictIfNecessary();
        }
        finally
        {
            writeLock.Unlock();
        }
    }

    private void EvictIfNecessary()
    {
        if (!(writeLock.IsHeldByCurrentThread()))
            Debug.Fail("writeLock.IsHeldByCurrentThread()");
        // under a lock to make sure that mostRecentlyUsedQueries and cache keep sync'ed
        if (RequiresEviction())
        {
            IEnumerator<Query> iterator = mostRecentlyUsedQueries.GetEnumerator();
            do
            {
                Query query = iterator.Next();
                int size = mostRecentlyUsedQueries.Count;
                iterator.Remove();
                if (size == mostRecentlyUsedQueries.Count)
                {
                    // size did not decrease, because the hash of the query changed since it has been
                    // put into the cache
                    throw new ConcurrentModificationException("Removal from the cache failed! This " + "is probably due to a query which has been modified after having been put into " + " the cache or a badly implemented clone(). Query class: [" + query.GetType() + "], query: [" + query + "]");
                }

                OnEviction(query);
            }
            while (iterator.HasNext() && RequiresEviction());
        }
    }

    /// <summary>
    /// Remove all cache entries for the given core cache key.
    /// </summary>
    public virtual void ClearCoreCacheKey(object coreKey)
    {
        writeLock.Lock();
        try
        {
            LeafCache leafCache = cache.Remove(coreKey);
            if (leafCache != null)
            {
                ramBytesUsed -= HASHTABLE_RAM_BYTES_PER_ENTRY;
                int numEntries = leafCache.cache.Count;
                if (numEntries > 0)
                {
                    OnDocIdSetEviction(coreKey, numEntries, leafCache.ramBytesUsed);
                }
                else
                {
                    if (!(numEntries == 0))
                        Debug.Fail("numEntries==0");
                    if (!(leafCache.ramBytesUsed == 0))
                        Debug.Fail("leafCache.ramBytesUsed==0");
                }
            }
        }
        finally
        {
            writeLock.Unlock();
        }
    }

    /// <summary>
    /// Remove all cache entries for the given query.
    /// </summary>
    public virtual void ClearQuery(Query query)
    {
        writeLock.Lock();
        try
        {
            Query singleton = uniqueQueries.Remove(query);
            if (singleton != null)
            {
                OnEviction(singleton);
            }
        }
        finally
        {
            writeLock.Unlock();
        }
    }

    private void OnEviction(Query singleton)
    {
        if (!(writeLock.IsHeldByCurrentThread()))
            Debug.Fail("writeLock.IsHeldByCurrentThread()");
        OnQueryEviction(singleton, GetRamBytesUsed(singleton));
        foreach (LeafCache leafCache in cache.Values())
        {
            leafCache.Remove(singleton);
        }
    }

    /// <summary>
    /// Clear the content of this cache.
    /// </summary>
    public virtual void Clear()
    {
        writeLock.Lock();
        try
        {
            cache.Clear();
            // Note that this also clears the uniqueQueries map since mostRecentlyUsedQueries is the
            // uniqueQueries.keySet view:
            mostRecentlyUsedQueries.Clear();
            OnClear();
        }
        finally
        {
            writeLock.Unlock();
        }
    }

    private static long GetRamBytesUsed(Query query)
    {
        return LINKED_HASHTABLE_RAM_BYTES_PER_ENTRY + (query is Accountable accountableQuery ? accountableQuery.RamBytesUsed() : QUERY_DEFAULT_RAM_BYTES_USED);
    }

    // pkg-private for testing
    internal virtual void AssertConsistent()
    {
        writeLock.Lock();
        try
        {
            if (RequiresEviction())
            {
                throw new InvalidOperationException("requires evictions: size=" + mostRecentlyUsedQueries.Count + ", maxSize=" + maxSize + ", ramBytesUsed=" + RamBytesUsed() + ", maxRamBytesUsed=" + maxRamBytesUsed);
            }

            foreach (LeafCache leafCache in cache.Values())
            {
                HashSet<Query> keys = Collections.NewSetFromMap(new IdentityHashMap());
                keys.AddAll(leafCache.cache.KeySet());
                keys.RemoveAll(mostRecentlyUsedQueries);
                if (!keys.IsEmpty())
                {
                    throw new InvalidOperationException("One leaf cache contains more keys than the top-level cache: " + keys);
                }
            }

            long recomputedRamBytesUsed = HASHTABLE_RAM_BYTES_PER_ENTRY * cache.Count;
            foreach (Query query in mostRecentlyUsedQueries)
            {
                recomputedRamBytesUsed += GetRamBytesUsed(query);
            }

            foreach (LeafCache leafCache in cache.Values())
            {
                recomputedRamBytesUsed += HASHTABLE_RAM_BYTES_PER_ENTRY * leafCache.cache.Count;
                foreach (CacheAndCount cached in leafCache.cache.Values())
                {
                    recomputedRamBytesUsed += cached.RamBytesUsed();
                }
            }

            if (recomputedRamBytesUsed != ramBytesUsed)
            {
                throw new InvalidOperationException("ramBytesUsed mismatch : " + ramBytesUsed + " != " + recomputedRamBytesUsed);
            }

            long recomputedCacheSize = 0;
            foreach (LeafCache leafCache in cache.Values())
            {
                recomputedCacheSize += leafCache.cache.Count;
            }

            if (recomputedCacheSize != GetCacheSize())
            {
                throw new InvalidOperationException("cacheSize mismatch : " + GetCacheSize() + " != " + recomputedCacheSize);
            }
        }
        finally
        {
            writeLock.Unlock();
        }
    }

    // pkg-private for testing
    // return the list of cached queries in LRU order
    internal virtual IList<Query> CachedQueries()
    {
        readLock.Lock();
        try
        {
            return new List(mostRecentlyUsedQueries);
        }
        finally
        {
            readLock.Unlock();
        }
    }

    public virtual Weight DoCache(Weight weight, QueryCachingPolicy policy)
    {
        while (weight is CachingWrapperWeight)
        {
            weight = ((CachingWrapperWeight)(weight)).@in;
        }

        return new CachingWrapperWeight(weight, policy);
    }

    public virtual long RamBytesUsed()
    {
        return ramBytesUsed;
    }

    public virtual Collection<Accountable> GetChildResources()
    {
        writeLock.Lock();
        try
        {
            return Accountables.NamedAccountables("segment", cache);
        }
        finally
        {
            writeLock.Unlock();
        }
    }

    /// <summary>
    /// Default cache implementation: uses {@link RoaringDocIdSet} for sets that have a density &lt; 1%
    /// and a {@link BitDocIdSet} over a {@link FixedBitSet} otherwise.
    /// </summary>
    protected virtual CacheAndCount CacheImpl(BulkScorer scorer, int maxDoc)
    {
        if (scorer.Cost() * 100 >= maxDoc)
        {
            // FixedBitSet is faster for dense sets and will enable the random-access
            // optimization in ConjunctionDISI
            return CacheIntoBitSet(scorer, maxDoc);
        }
        else
        {
            return CacheIntoRoaringDocIdSet(scorer, maxDoc);
        }
    }

    private static CacheAndCount CacheIntoBitSet(BulkScorer scorer, int maxDoc)
    {
        FixedBitSet bitSet = new FixedBitSet(maxDoc);
        int[] count = new int[1];
        scorer.Score(new AnonymousLeafCollector(), null, 0, DocIdSetIterator.NO_MORE_DOCS);
        return new CacheAndCount(new BitDocIdSet(bitSet, count[0]), count[0]);
    }

    private sealed class AnonymousLeafCollector : LeafCollector
    {
        public void SetScorer(Scorable scorer)
        {
        }

        public void Collect(int doc)
        {
            count[0]++;
            bitSet.Set(doc);
        }
    }

    private static CacheAndCount CacheIntoRoaringDocIdSet(BulkScorer scorer, int maxDoc)
    {
        RoaringDocIdSet.Builder builder = new RoaringDocIdSet.Builder(maxDoc);
        scorer.Score(new AnonymousLeafCollector1(), null, 0, DocIdSetIterator.NO_MORE_DOCS);
        RoaringDocIdSet cache = builder.Build();
        return new CacheAndCount(cache, cache.Cardinality());
    }

    private sealed class AnonymousLeafCollector1 : LeafCollector
    {
        public void SetScorer(Scorable scorer)
        {
        }

        public void Collect(int doc)
        {
            builder.Add(doc);
        }
    }

    /// <summary>
    /// Return the total number of times that a {@link Query} has been looked up in this {@link
    /// QueryCache}. Note that this number is incremented once per segment so running a cached query
    /// only once will increment this counter by the number of segments that are wrapped by the
    /// searcher. Note that by definition, {@link #getTotalCount()} is the sum of {@link
    /// #getHitCount()} and {@link #getMissCount()}.
    /// </summary>
    /// <remarks>
    /// @see#getHitCount()
    /// @see#getMissCount()
    /// </remarks>
    public long GetTotalCount()
    {
        return GetHitCount() + GetMissCount();
    }

    /// <summary>
    /// Over the {@link #getTotalCount() total} number of times that a query has been looked up, return
    /// how many times a cached {@link DocIdSet} has been found and returned.
    /// </summary>
    /// <remarks>
    /// @see#getTotalCount()
    /// @see#getMissCount()
    /// </remarks>
    public long GetHitCount()
    {
        return hitCount.Sum();
    }

    /// <summary>
    /// Over the {@link #getTotalCount() total} number of times that a query has been looked up, return
    /// how many times this query was not contained in the cache.
    /// </summary>
    /// <remarks>
    /// @see#getTotalCount()
    /// @see#getHitCount()
    /// </remarks>
    public long GetMissCount()
    {
        return missCount.Sum();
    }

    /// <summary>
    /// Return the total number of {@link DocIdSet}s which are currently stored in the cache.
    /// </summary>
    /// <remarks>
    /// @see#getCacheCount()
    /// @see#getEvictionCount()
    /// </remarks>
    public long GetCacheSize()
    {
        return cacheSize;
    }

    /// <summary>
    /// Return the total number of cache entries that have been generated and put in the cache. It is
    /// highly desirable to have a {@link #getHitCount() hit count} that is much higher than the {@link
    /// #getCacheCount() cache count} as the opposite would indicate that the query cache makes efforts
    /// in order to cache queries but then they do not get reused.
    /// </summary>
    /// <remarks>
    /// @see#getCacheSize()
    /// @see#getEvictionCount()
    /// </remarks>
    public long GetCacheCount()
    {
        return cacheCount;
    }

    /// <summary>
    /// Return the number of cache entries that have been removed from the cache either in order to
    /// stay under the maximum configured size/ram usage, or because a segment has been closed. High
    /// numbers of evictions might mean that queries are not reused or that the {@link
    /// QueryCachingPolicy caching policy} caches too aggressively on NRT segments which get merged
    /// early.
    /// </summary>
    /// <remarks>
    /// @see#getCacheCount()
    /// @see#getCacheSize()
    /// </remarks>
    public long GetEvictionCount()
    {
        return GetCacheCount() - GetCacheSize();
    }

    // this class is not thread-safe, everything but ramBytesUsed needs to be called under a lock
    private class LeafCache : Accountable
    {
        private readonly object key;
        private readonly Dictionary<Query, CacheAndCount> cache;
        private volatile long ramBytesUsed;
        internal LeafCache(object key)
        {
            this.key = key;
            cache = new IdentityHashMap();
            ramBytesUsed = 0;
        }

        private void OnDocIdSetCache(long ramBytesUsed)
        {
            if (!(this.pclass.writeLock.IsHeldByCurrentThread()))
                Debug.Fail("writeLock.IsHeldByCurrentThread()");
            this.ramBytesUsed += ramBytesUsed;
            this.OnDocIdSetCache(key, ramBytesUsed);
        }

        private void OnDocIdSetEviction(long ramBytesUsed)
        {
            if (!(this.pclass.writeLock.IsHeldByCurrentThread()))
                Debug.Fail("writeLock.IsHeldByCurrentThread()");
            this.ramBytesUsed -= ramBytesUsed;
            this.OnDocIdSetEviction(key, 1, ramBytesUsed);
        }

        internal virtual CacheAndCount Get(Query query)
        {
            if (!(query is BoostQuery == false))
                Debug.Fail("queryisBoostQuery==false");
            if (!(query is ConstantScoreQuery == false))
                Debug.Fail("queryisConstantScoreQuery==false");
            return cache[query];
        }

        internal virtual void PutIfAbsent(Query query, CacheAndCount cached)
        {
            if (!(this.pclass.writeLock.IsHeldByCurrentThread()))
                Debug.Fail("writeLock.IsHeldByCurrentThread()");
            if (!(query is BoostQuery == false))
                Debug.Fail("queryisBoostQuery==false");
            if (!(query is ConstantScoreQuery == false))
                Debug.Fail("queryisConstantScoreQuery==false");
            if (cache.PutIfAbsent(query, cached) == null)
            {
                // the set was actually put
                OnDocIdSetCache(HASHTABLE_RAM_BYTES_PER_ENTRY + cached.RamBytesUsed());
            }
        }

        internal virtual void Remove(Query query)
        {
            if (!(this.pclass.writeLock.IsHeldByCurrentThread()))
                Debug.Fail("writeLock.IsHeldByCurrentThread()");
            if (!(query is BoostQuery == false))
                Debug.Fail("queryisBoostQuery==false");
            if (!(query is ConstantScoreQuery == false))
                Debug.Fail("queryisConstantScoreQuery==false");
            CacheAndCount removed = cache.Remove(query);
            if (removed != null)
            {
                OnDocIdSetEviction(HASHTABLE_RAM_BYTES_PER_ENTRY + removed.RamBytesUsed());
            }
        }

        public virtual long RamBytesUsed()
        {
            return ramBytesUsed;
        }

        private readonly LRUQueryCache pclass;
        public Org.Apache.Lucene.Search.LRUQueryCache.CacheAndCount this[Org.Apache.Lucene.Search.Query query]
        {
            get
            {
                return Get(query);
            }
        }
    }

    private class CachingWrapperWeight : ConstantScoreWeight
    {
        private readonly Weight @in;
        private readonly QueryCachingPolicy policy;
        // we use an AtomicBoolean because Weight.scorer may be called from multiple
        // threads when IndexSearcher is created with threads
        private readonly AtomicBoolean used;
        internal CachingWrapperWeight(Weight @in, QueryCachingPolicy policy) : base(@in.GetQuery(), 1F)
        {
            this.@in = @in;
            this.policy = policy;
            used = new AtomicBoolean(false);
        }

        public override Matches Matches(LeafReaderContext context, int doc)
        {
            return @in.Matches(context, doc);
        }

        private bool CacheEntryHasReasonableWorstCaseSize(int maxDoc)
        {
            // The worst-case (dense) is a bit set which needs one bit per document
            long worstCaseRamUsage = maxDoc / 8;
            long totalRamAvailable = this.pclass.maxRamBytesUsed;
            // Imagine the worst-case that a cache entry is large than the size of
            // the cache: not only will this entry be trashed immediately but it
            // will also evict all current entries from the cache. For this reason
            // we only cache on an IndexReader if we have available room for
            // 5 different filters on this reader to avoid excessive trashing
            return worstCaseRamUsage * 5 < totalRamAvailable;
        }

        /// <summary>
        /// Check whether this segment is eligible for caching, regardless of the query.
        /// </summary>
        private bool ShouldCache(LeafReaderContext context)
        {
            return CacheEntryHasReasonableWorstCaseSize(ReaderUtil.GetTopLevelContext(context).Reader().MaxDoc()) && this.pclass.leavesToCache.Test(context);
        }

        public override ScorerSupplier ScorerSupplier(LeafReaderContext context)
        {
            if (used.CompareAndSet(false, true))
            {
                policy.OnUse(GetQuery());
            }

            if (@in.IsCacheable(context) == false)
            {
                // this segment is not suitable for caching
                return @in.ScorerSupplier(context);
            }

            // Short-circuit: Check whether this segment is eligible for caching
            // before we take a lock because of #get
            if (ShouldCache(context) == false)
            {
                return @in.ScorerSupplier(context);
            }

            IndexReader.CacheHelper cacheHelper = context.Reader().GetCoreCacheHelper();
            if (cacheHelper == null)
            {
                // this reader has no cache helper
                return @in.ScorerSupplier(context);
            }

            // If the lock is already busy, prefer using the uncached version than waiting
            if (this.pclass.readLock.TryLock() == false)
            {
                return @in.ScorerSupplier(context);
            }

            CacheAndCount cached;
            try
            {
                cached = this.pclass.Get(@in.GetQuery(), cacheHelper);
            }
            finally
            {
                this.pclass.readLock.Unlock();
            }

            if (cached == null)
            {
                if (policy.ShouldCache(@in.GetQuery()))
                {
                    ScorerSupplier supplier = @in.ScorerSupplier(context);
                    if (supplier == null)
                    {
                        this.pclass.PutIfAbsent(@in.GetQuery(), CacheAndCount.EMPTY, cacheHelper);
                        return null;
                    }

                    long cost = supplier.Cost();
                    return new AnonymousScorerSupplier(this, cost, supplier, context, cacheHelper);
                }
                else
                {
                    return @in.ScorerSupplier(context);
                }
            }

            if (!(cached != null))
                Debug.Fail("cached!=null");
            if (cached == CacheAndCount.EMPTY)
            {
                return null;
            }

            DocIdSetIterator disi = cached.GetEnumerator();
            if (disi == null)
            {
                return null;
            }

            return new AnonymousScorerSupplier1(disi);
        }

        private sealed class AnonymousScorerSupplier : ScorerSupplier
        {
            public override Scorer Get(long leadCost)
            {
                // skip cache operation which would slow query down too much
                if (cost / this.pclass.pclass.skipCacheFactor > leadCost)
                {
                    return supplier[leadCost];
                }

                CacheAndCount cached = CacheImpl(supplier.BulkScorer(), context.Reader().MaxDoc());
                PutIfAbsent(this.pclass.@in.GetQuery(), cached, cacheHelper);
                DocIdSetIterator disi = cached.GetEnumerator();
                if (disi == null)
                {
                    // docIdSet.iterator() is allowed to return null when empty but we want a non-null
                    // iterator here
                    disi = DocIdSetIterator.Empty();
                }

                return new ConstantScoreScorer(0F, ScoreMode.COMPLETE_NO_SCORES, disi);
            }

            public override long Cost()
            {
                return cost;
            }

            private readonly CachingWrapperWeight pclass;
            private readonly long cost;
            private readonly ScorerSupplier supplier;
            private readonly LeafReaderContext context;
            private readonly IndexReader.CacheHelper cacheHelper;
            public AnonymousScorerSupplier(CachingWrapperWeight pclass, long cost, ScorerSupplier supplier, LeafReaderContext context, IndexReader.CacheHelper cacheHelper)
            {
                this.pclass = pclass;
                this.cost = cost;
                this.supplier = supplier;
                this.context = context;
                this.cacheHelper = cacheHelper;
            }
        }

        private sealed class AnonymousScorerSupplier1 : ScorerSupplier
        {
            public override Scorer Get(long LeadCost)
            {
                return new ConstantScoreScorer(0F, ScoreMode.COMPLETE_NO_SCORES, disi);
            }

            public override long Cost()
            {
                return disi.Cost();
            }

            private readonly DocIdSetIterator disi;
            public AnonymousScorerSupplier1(DocIdSetIterator disi)
            {
                this.disi = disi;
            }
        }

        public override int Count(LeafReaderContext context)
        {
            // Our cache won't have an accurate count if there are deletions
            if (context.Reader().HasDeletions())
            {
                return @in.Count(context);
            }

            // Otherwise check if the count is in the cache
            if (used.CompareAndSet(false, true))
            {
                policy.OnUse(GetQuery());
            }

            if (@in.IsCacheable(context) == false)
            {
                // this segment is not suitable for caching
                return @in.Count(context);
            }

            // Short-circuit: Check whether this segment is eligible for caching
            // before we take a lock because of #get
            if (ShouldCache(context) == false)
            {
                return @in.Count(context);
            }

            IndexReader.CacheHelper cacheHelper = context.Reader().GetCoreCacheHelper();
            if (cacheHelper == null)
            {
                // this reader has no cacheHelper
                return @in.Count(context);
            }

            // If the lock is already busy, prefer using the uncached version than waiting
            if (this.pclass.readLock.TryLock() == false)
            {
                return @in.Count(context);
            }

            CacheAndCount cached;
            try
            {
                cached = this.pclass.Get(@in.GetQuery(), cacheHelper);
            }
            finally
            {
                this.pclass.readLock.Unlock();
            }

            if (cached != null)
            {
                // cached
                return cached.Count();
            }

            // Not cached, check if the wrapped weight can count quickly then use that
            return @in.Count(context);
        }

        public override bool IsCacheable(LeafReaderContext ctx)
        {
            return @in.IsCacheable(ctx);
        }

        private readonly LRUQueryCache pclass;
        private readonly LRUQueryCache pclass;
    }

    /// <summary>
    /// Cache of doc ids with a count.
    /// </summary>
    protected class CacheAndCount : Accountable
    {
        protected static readonly CacheAndCount EMPTY = new CacheAndCount(DocIdSet.EMPTY, 0);
        private static readonly long BASE_RAM_BYTES_USED = RamUsageEstimator.ShallowSizeOfInstance(typeof(CacheAndCount));
        private readonly DocIdSet cache;
        private readonly int count;
        public CacheAndCount(DocIdSet cache, int count)
        {
            this.cache = cache;
            this.count = count;
        }

        public virtual DocIdSetIterator GetEnumerator()
        {
            return cache.GetEnumerator();
        }

        public virtual int Count()
        {
            return count;
        }

        public virtual long RamBytesUsed()
        {
            return BASE_RAM_BYTES_USED + cache.RamBytesUsed();
        }
    }
}