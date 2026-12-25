using System.Collections.Concurrent;
using Lucene.Index;
using Lucene.Util;
using static Lucene.Util.RamUsageEstimator;

namespace Lucene.Search;

/// <summary>
/// <para>
/// A <see cref="IQueryCache"/> that evicts queries using a LRU (least-recently-used) eviction policy in
/// order to remain under a given maximum size and number of bytes used.
/// </para>
/// <para>
/// This class is thread-safe.
/// </para>
/// <para>
/// Internally, the cache is split into multiple partitions to reduce lock contention. Each cache
/// entry is keyed by a composite of (segment, query), and entries are routed to a partition by the
/// query alone, so all entries for a given query reside in the same partition. Each partition
/// enforces its share of the maximum size and RAM budget and evicts its own least-recently-used
/// entries.
/// </para>
/// <para>
/// Each cache entry holds the matching documents of one segment, so this cache works best with
/// <see cref="IQueryCachingPolicy">caching policies</see> that only cache on "large" segments, and it is
/// advised to not share this cache across too many indices.
/// </para>
/// <para>
/// <see cref="IndexSearcher"/> does not use a query cache by default. Enabling one is typically done
/// like this:
/// </para>
/// <code>
///   final int maxNumberOfCachedQueries = 256;
///   final long maxRamBytesUsed = 50 * 1024L * 1024L; // 50MB
///   // these cache and policy instances can be shared across several queries and readers
///   // it is fine to eg. store them into static variables
///   final QueryCache queryCache = new LRUQueryCache(maxNumberOfCachedQueries, maxRamBytesUsed);
///   final QueryCachingPolicy defaultCachingPolicy = new UsageTrackingQueryCachingPolicy();
///   indexSearcher.setQueryCache(queryCache);
///   indexSearcher.setQueryCachingPolicy(defaultCachingPolicy);
/// </code>
/// <para>
/// This cache exposes some global statistics (hit count, miss count, number of cache entries, total number of DocIdSets that have ever been cached, number of evicted entries). In case you would like to have more fine-grained
/// statistics, such as per-index or per-query-class statistics, it is possible to override various
/// callbacks: <c>OnHit</c>, <c>OnMiss</c>, <c>OnQueryCache</c>, <c>OnQueryEviction</c>,
/// <c>OnDocIdSetCache</c>, <c>OnDocIdSetEviction</c> and <c>OnClear</c>. <c>OnQueryCache</c>
/// and <c>OnQueryEviction</c> fire once per distinct query, while <c>OnDocIdSetCache</c> and
/// <c>OnDocIdSetEviction</c> fire once per (segment, query) entry. It is better to not perform
/// heavy computations in these methods though since they are called synchronously and under a lock.
/// </para>
/// <para>
/// Stale cache entries (from closed segments or cleared queries) are not removed inline during
/// cache operations. Instead, cleanup is performed either automatically by a background thread or
/// manually by the caller:
/// </para>
/// <list type="bullet">
/// <item><description>To enable automatic background cleanup, pass a <see cref="Lucene.Search.LRUQueryCache.CacheCleanUpParameters"/> with a <c>java.util.concurrent.ScheduledThreadPoolExecutor</c> to the constructor. The cache will
///       schedule periodic cleanup at the configured interval. The cache implements <see cref="IDisposable"/> and must be closed to shut down the background scheduler.</description></item>
/// <item><description>If no <see cref="Lucene.Search.LRUQueryCache.CacheCleanUpParameters"/> is provided (or it is <c>null</c>), the caller is
///       responsible for invoking <c>CleanUp()</c> periodically to remove stale entries.</description></item>
/// </list>
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
/// <seealso cref="IQueryCachingPolicy"/>
public class LRUQueryCache : IQueryCache, IAccountable, IDisposable
{
    private readonly long maxRamBytesUsed;
    private readonly Predicate<LeafReaderContext> leavesToCache;
    private volatile float skipCacheFactor;
    private readonly LongAdder hitCount;
    private readonly LongAdder missCount;
    private readonly int numberOfPartitions;
    private readonly LRUQueryCachePartition[] lruQueryCachePartition;
    private readonly ConcurrentDictionary<IndexReader.CacheKey, bool> registeredClosedListeners = new ConcurrentDictionary<IndexReader.CacheKey, bool>();
    private readonly HashSet<IndexReader.CacheKey> keysToClean = Collections.NewSetFromMap(new ConcurrentDictionary<IndexReader.CacheKey, object>());
    private readonly HashSet<Query> queriesToClean = Collections.NewSetFromMap(new ConcurrentDictionary<Query, object>());
    private readonly ScheduledThreadPoolExecutor scheduler;

    private static readonly int DEFAULT_NUMBER_OF_PARTITIONS = 16;

    /// <summary>
    /// <para>
    /// Expert: Create a new instance that will cache at most <c>maxSize</c> cache entries (each
    /// entry being a segment-query pair) with at most <c>maxRamBytesUsed</c> bytes of memory,
    /// only on leaves that satisfy <c>leavesToCache</c>. The cache is split into 16 partitions, or
    /// into the largest power of two that is at most <c>maxSize</c> if <c>maxSize</c> is smaller.
    /// <c>maxSize</c> must be positive. To turn caching off, use <see cref="IndexSearcher.SetQueryCache(IQueryCache)"/> with <c>null</c> instead.
    /// </para>
    /// <para>
    /// Also, clauses whose cost is <c>skipCacheFactor</c> times more than the cost of the
    /// top-level query will not be cached in order to not slow down queries too much.
    /// </para>
    /// </summary>
    public LRUQueryCache(int maxSize, long maxRamBytesUsed, Predicate<LeafReaderContext> leavesToCache, float skipCacheFactor) : this(maxSize, maxRamBytesUsed, leavesToCache, skipCacheFactor, DefaultNumberOfPartitions(maxSize), null)
    {
    }

    // The default number of partitions, capped so that every partition can hold at least one entry.
    private static int DefaultNumberOfPartitions(int maxSize)
    {
        return Integer.HighestOneBit(Math.Clamp(maxSize, 1, DEFAULT_NUMBER_OF_PARTITIONS));
    }

    /// <summary>
    /// <para>
    /// Expert: Create a new instance that will cache at most <c>maxSize</c> cache entries (each
    /// entry being a segment-query pair) with at most <c>maxRamBytesUsed</c> bytes of memory,
    /// only on leaves that satisfy <c>leavesToCache</c>. The cache is internally split into <c>numberOfPartitions</c> partitions to reduce lock contention. <c>maxSize</c> must be positive. To
    /// turn caching off, use <see cref="IndexSearcher.SetQueryCache(IQueryCache)"/> with <c>null</c>
    /// instead. <c>numberOfPartitions</c> must be a power of two and no greater than <c>maxSize</c>,
    /// and <c>maxSize</c> and <c>maxRamBytesUsed</c> are divided evenly across partitions.
    /// </para>
    /// <para>
    /// Also, clauses whose cost is <c>skipCacheFactor</c> times more than the cost of the
    /// top-level query will not be cached in order to not slow down queries too much.
    /// </para>
    /// <para>
    /// If <c>cacheCleanUpParameters</c> is provided with a <c>java.util.concurrent.ScheduledThreadPoolExecutor</c>, stale cache entries (from closed segments or
    /// cleared queries) will be removed automatically by a background thread at the configured
    /// interval. When using background cleanup, this cache must be <see cref="Dispose()">closed</see> to shut
    /// down the scheduler. If <c>cacheCleanUpParameters</c> is <c>null</c>, the caller must invoke
    /// <see cref="CleanUp()"/> manually to remove stale entries.
    /// </para>
    /// </summary>
    public LRUQueryCache(int maxSize, long maxRamBytesUsed, Predicate<LeafReaderContext> leavesToCache, float skipCacheFactor, int numberOfPartitions, CacheCleanUpParameters cacheCleanUpParameters)
    {
        // A cache with maxSize=0 would build every entry and then evict it right away. If you don't
        // want caching, turn the cache off instead.
        if (maxSize <= 0)
        {
            throw new ArgumentException("maxSize must be positive, got " + maxSize + ". To disable query caching, use IndexSearcher#setQueryCache(null) instead.");
        }

        if (numberOfPartitions <= 0 || Integer.BitCount(numberOfPartitions) != 1)
        {
            throw new ArgumentException("numberOfPartitions must be a positive power of two, got " + numberOfPartitions);
        }

        if (maxSize < numberOfPartitions)
        {
            throw new ArgumentException("maxSize must be at least numberOfPartitions so that every partition can hold an entry," + " got maxSize=" + maxSize + ", numberOfPartitions=" + numberOfPartitions);
        }

        this.maxRamBytesUsed = maxRamBytesUsed;
        this.leavesToCache = leavesToCache;
        if (skipCacheFactor >= 1 == false)
        {
            // NaN >= 1 evaluates false
            throw new ArgumentException("skipCacheFactor must be no less than 1, get " + skipCacheFactor);
        }

        this.skipCacheFactor = skipCacheFactor;
        hitCount = new LongAdder();
        missCount = new LongAdder();
        this.numberOfPartitions = numberOfPartitions;
        this.lruQueryCachePartition = new LRUQueryCachePartition[numberOfPartitions];
        int maxSizePerPartition = maxSize / this.numberOfPartitions;
        long maxRamBytesUsedPerPartition = maxRamBytesUsed / this.numberOfPartitions;
        for (int i = 0; i < numberOfPartitions; i++)
        {
            lruQueryCachePartition[i] = new LRUQueryCachePartition(maxSizePerPartition, maxRamBytesUsedPerPartition, this);
        }

        if (cacheCleanUpParameters != null && cacheCleanUpParameters.GetScheduledThreadPoolExecutor().IsPresent())
        {
            this.scheduler = cacheCleanUpParameters.GetScheduledThreadPoolExecutor().Get();
            this.scheduler.ScheduleWithFixedDelay(this.CleanUp, cacheCleanUpParameters.GetScheduleDelayMs(), cacheCleanUpParameters.GetScheduleDelayMs(), TimeUnit.MILLISECONDS);
        }
        else
        {
            // The caller prefer to manually clean up cache
            this.scheduler = null;
        }
    }

    public virtual LRUQueryCachePartition[] GetLruQueryCacheSegments()
    {
        return this.lruQueryCachePartition;
    }

    internal virtual IEnumerable<QueryCacheKey> Keys()
    {
        IList<IEnumerable<QueryCacheKey>> queryCacheKeyList = new List<IEnumerable<QueryCacheKey>>();
        for (int i = 0; i < this.numberOfPartitions; i++)
        {
            queryCacheKeyList.Add(this.lruQueryCachePartition[i].Keys());
        }

        return queryCacheKeyList.Stream().FlatMap((iterable) => StreamSupport.Stream(iterable.Spliterator(), false)).Collect<List<QueryCacheKey>>(Collectors.ToList<QueryCacheKey>());
    }

    /// <summary>
    /// Get the skip cache factor
    /// </summary>
    /// <returns>#setSkipCacheFactor</returns>
    public virtual float GetSkipCacheFactor()
    {
        return skipCacheFactor;
    }

    /// <summary>
    /// This setter enables the skipCacheFactor to be updated dynamically.
    /// </summary>
    /// <param name="skipCacheFactor">clauses whose cost is <c>skipCacheFactor</c> times more than the cost
    ///     of the top-level query will not be cached in order to not slow down queries too much.</param>
    public virtual void SetSkipCacheFactor(float skipCacheFactor)
    {
        this.skipCacheFactor = skipCacheFactor;
    }

    /// <summary>
    /// Create a new instance that will cache at most <c>maxSize</c> cache entries (each entry
    /// being a segment-query pair) with at most <c>maxRamBytesUsed</c> bytes of memory. Items
    /// will only be cached on leaves that have more than 10k documents and have more than half of the
    /// average documents per leave of the index. This should guarantee that all leaves from the upper
    /// <see cref="TieredMergePolicy">tier</see> will be cached. Only clauses whose cost is at most 100x the cost
    /// of the top-level query will be cached in order to not hurt latency too much because of caching.
    /// <c>maxSize</c> must be positive. To turn caching off, use <see cref="IndexSearcher.SetQueryCache(IQueryCache)"/> with <c>null</c> instead.
    /// </summary>
    public LRUQueryCache(int maxSize, long maxRamBytesUsed) : this(maxSize, maxRamBytesUsed, new MinSegmentSizePredicate(10000).Test, 10)
    {
    }

    // pkg-private for testing
    internal virtual Dictionary<QueryCacheKey, QueryMetadata> GetUniqueQueries()
    {
        Dictionary<QueryCacheKey, QueryMetadata> map = new Dictionary<QueryCacheKey, QueryMetadata>();
        for (int i = 0; i < this.numberOfPartitions; i++)
        {
            map.PutAll(this.lruQueryCachePartition[i].GetUniqueCacheKeys());
        }

        return map;
    }

    /// <summary>
    /// Shuts down the background cleanup scheduler, if one was configured via <see cref="CacheCleanUpParameters"/>. This method should be called when the cache is no longer needed to
    /// prevent the background thread from running indefinitely. If no background scheduler was
    /// configured, this method is a no-op.
    /// </summary>
    public virtual void Dispose()
    {
        if (this.scheduler != null)
        {
            this.scheduler.Shutdown();
        }
    }

    // pkg-private for testing
    internal class MinSegmentSizePredicate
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
    /// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
    /// <seealso cref="OnMiss"/>
    protected virtual void OnHit(object readerCoreKey, Query query)
    {
        hitCount.Add(1);
    }

    /// <summary>
    /// Expert: callback when there is a cache miss on a given query.
    /// </summary>
    /// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
    /// <seealso cref="OnHit"/>
    protected virtual void OnMiss(object readerCoreKey, Query query)
    {
        if (Asserts.Enabled && !(query != null))
            throw new InvalidOperationException("query!=null");
        missCount.Add(1);
    }

    /// <summary>
    /// <para>
    /// Expert: callback when a query is first cached. Fires once per distinct query (on its first
    /// <c>(segment, query)</c> entry), with the RAM used by the query itself, so subclasses can track
    /// unique cached queries without their own deduplication.
    /// </para>
    /// <para>
    /// This method is purely a notification hook for subclasses. Internal bookkeeping (RAM
    /// accounting, size tracking) is handled by the cache partitions.
    /// </para>
    /// </summary>
    /// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
    /// <seealso cref="OnQueryEviction"/>
    protected virtual void OnQueryCache(Query query, long ramBytesUsed)
    {
    }

    /// <summary>
    /// <para>
    /// Expert: callback when a query's last cache entry is evicted. Fires once per distinct query
    /// (when its final <c>(segment, query)</c> entry goes), with the RAM reclaimed for the query
    /// itself.
    /// </para>
    /// <para>
    /// This method is purely a notification hook for subclasses. Internal bookkeeping (RAM
    /// accounting, size tracking) is handled by the cache partitions.
    /// </para>
    /// </summary>
    /// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
    /// <seealso cref="OnQueryCache"/>
    protected virtual void OnQueryEviction(Query query, long ramBytesUsed)
    {
    }

    /// <summary>
    /// Expert: callback when a <see cref="DocIdSet"/> is cached for a <c>(segment, query)</c> entry. Fires
    /// once per entry (i.e. once per segment for a given query), with the RAM used by the doc-id set
    /// plus this entry's overhead.
    /// </summary>
    /// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
    /// <seealso cref="OnDocIdSetEviction"/>
    protected virtual void OnDocIdSetCache(object readerCoreKey, long ramBytesUsed)
    {
    }

    /// <summary>
    /// Expert: callback when a <see cref="DocIdSet"/> is removed from a <c>(segment, query)</c> entry.
    /// Fires once per entry evicted.
    /// </summary>
    /// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
    /// <seealso cref="OnDocIdSetCache"/>
    protected virtual void OnDocIdSetEviction(object readerCoreKey, int numEntries, long sumRamBytesUsed)
    {
    }

    /// <summary>
    /// Expert: callback when the cache is completely cleared.
    /// </summary>
    /// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
    protected virtual void OnClear()
    {
    }

    public virtual CacheAndCount Get(Query key, IndexReader.ICacheHelper cacheHelper)
    {
        if (Asserts.Enabled && !(key is BoostQuery == false))
            throw new InvalidOperationException("keyisBoostQuery==false");
        if (Asserts.Enabled && !(key is ConstantScoreQuery == false))
            throw new InvalidOperationException("keyisConstantScoreQuery==false");
        IndexReader.CacheKey readerKey = cacheHelper.GetKey();
        int queryHash = key.GetHashCode();
        QueryCacheKey queryCacheKey = new QueryCacheKey(readerKey, key, queryHash);
        int partitionNumber = queryHash & (this.numberOfPartitions - 1);
        return this.lruQueryCachePartition[partitionNumber].Get(queryCacheKey, key, cacheHelper);
    }

    public virtual void PutIfAbsent(Query query, CacheAndCount cached, IndexReader.ICacheHelper cacheHelper)
    {
        if (Asserts.Enabled && !(query is BoostQuery == false))
            throw new InvalidOperationException("queryisBoostQuery==false");
        if (Asserts.Enabled && !(query is ConstantScoreQuery == false))
            throw new InvalidOperationException("queryisConstantScoreQuery==false");
        IndexReader.CacheKey key = cacheHelper.GetKey();
        // This saves computing the hash twice for the cache lookup and the routing.
        int queryHash = query.GetHashCode();
        QueryCacheKey queryCacheKey = new QueryCacheKey(key, query, queryHash);
        int partitionNumber = queryHash & (this.numberOfPartitions - 1);
        this.lruQueryCachePartition[partitionNumber].PutIfAbsent(queryCacheKey, query, queryHash, cacheHelper, cached);
    }

    /// <summary>
    /// Remove all cache entries for the given core cache key.
    /// </summary>
    public virtual void ClearCoreCacheKey(IndexReader.CacheKey coreKey)
    {
        this.registeredClosedListeners.RemoveAt<IndexReader.CacheKey, bool>(coreKey);
        lock (keysToClean)
        {
            keysToClean.Add(coreKey);
        }
    }

    /// <summary>
    /// Remove all cache entries for the given query.
    /// </summary>
    public virtual void ClearQuery(Query query)
    {
        for (int i = 0; i < numberOfPartitions; i++)
        {
            this.lruQueryCachePartition[i].ClearQuery(query);
        }
    }

    /// <summary>
    /// Clear the content of this cache.
    /// </summary>
    public virtual void Clear()
    {
        for (int i = 0; i < this.numberOfPartitions; i++)
        {
            this.lruQueryCachePartition[i].Clear();
        }

        OnClear();
    }

    // Deep RAM cost of the query object itself. This is accounted once per distinct query in a
    // partition (see LRUQueryCachePartition#uniqueQueries), not once per (segment, query) cache
    // entry, because a query cached across N segments is a single shared Query instance on the heap.
    private static long QueryRamBytesUsed(Query query)
    {
        // Here 32 represents a rough shallow size for a query object
        return RamUsageEstimator.SizeOf(query, 32);
    }

    // pkg-private for testing
    internal virtual void AssertConsistent()
    {
        long recomputedCacheSize = 0;
        for (int i = 0; i < this.numberOfPartitions; i++)
        {
            this.lruQueryCachePartition[i].writeLock.Lock();
            try
            {
                if (this.lruQueryCachePartition[i].RequiresEviction())
                {
                    throw new InvalidOperationException("requires evictions: size=" + this.lruQueryCachePartition[i].mostRecentlyUsedCacheKeys.Count + ", maxSize=" + this.lruQueryCachePartition[i].maxSize + ", ramBytesUsed=" + RamBytesUsed() + ", maxRamBytesUsed=" + this.lruQueryCachePartition[i].maxRamBytesUsed);
                }

                HashSet<QueryCacheKey> keys = Collections.NewSetFromMap(new IdentityHashMap<QueryCacheKey, object>());
                foreach (QueryCacheKey queryCacheKey in this.lruQueryCachePartition[i].Keys())
                {
                    keys.Add(queryCacheKey);
                }

                keys.RemoveAll(this.lruQueryCachePartition[i].mostRecentlyUsedCacheKeys);
                if (!keys.IsEmpty())
                {
                    throw new InvalidOperationException("The key set entry for the cache does not match with mostRecentlyUsedQueries set for partition: " + i);
                }

                long recomputedRamBytesUsed = 0;
                recomputedRamBytesUsed = HASHTABLE_RAM_BYTES_PER_ENTRY * this.lruQueryCachePartition[i].cache.Count;
                foreach (QueryCacheKey queryCacheKey in this.lruQueryCachePartition[i].mostRecentlyUsedCacheKeys)
                {
                    recomputedRamBytesUsed += queryCacheKey.RamBytesUsed();
                }

                foreach (CacheAndCount cached in this.lruQueryCachePartition[i].cache.Values())
                {
                    recomputedRamBytesUsed += cached.RamBytesUsed();
                }

                // Query objects are accounted once per distinct query, not per entry.
                foreach (LRUQueryCachePartition.QueryRef @ref in this.lruQueryCachePartition[i].uniqueQueries.Values)
                {
                    recomputedRamBytesUsed += @ref.queryBytes;
                }

                if (recomputedRamBytesUsed != Interlocked.Read(ref this.lruQueryCachePartition[i].ramBytesUsed))
                {
                    throw new InvalidOperationException("ramBytesUsed mismatch : " + Interlocked.Read(ref this.lruQueryCachePartition[i].ramBytesUsed) + " != " + recomputedRamBytesUsed + " for partition: " + i);
                }

                recomputedCacheSize += this.lruQueryCachePartition[i].cache.Count;
            }
            finally
            {
                this.lruQueryCachePartition[i].writeLock.Unlock();
            }
        }

        if (recomputedCacheSize != GetCacheSize())
        {
            throw new InvalidOperationException("cacheSize mismatch : " + GetCacheSize() + " != " + recomputedCacheSize);
        }
    }

    // package-private for testing only; returns the list of unique
    // cached queries in LRU order.
    internal virtual IList<Query> CachedQueries()
    {
        HashSet<Query> dedup = new HashSet<Query>();
        IList<Query> list = new List<Query>();
        for (int i = 0; i < this.numberOfPartitions; i++)
        {
            IList<QueryCacheKey> segmentQueryList = lruQueryCachePartition[i].CachedQueries();
            foreach (QueryCacheKey queryCacheKey in segmentQueryList)
            {
                if (dedup.Add(queryCacheKey.query))
                {
                    list.Add(queryCacheKey.query);
                }
            }
        }

        return list;
    }

    public virtual Weight DoCache(Weight weight, IQueryCachingPolicy policy)
    {
        while (weight is CachingWrapperWeight cww)
        {
            weight = cww.@in;
        }

        return new CachingWrapperWeight(weight, policy, this);
    }

    public virtual long RamBytesUsed()
    {
        long ramBytesUsed = 0;
        for (int i = 0; i < this.numberOfPartitions; i++)
        {
            ramBytesUsed += Interlocked.Read(ref this.lruQueryCachePartition[i].ramBytesUsed);
        }

        return Interlocked.Read(ref ramBytesUsed);
    }

    public virtual ICollection<IAccountable> GetChildResources()
    {
        IList<IAccountable> accountables = new List<IAccountable>();
        for (int i = 0; i < this.numberOfPartitions; i++)
        {
            accountables.AddAll(lruQueryCachePartition[i].GetChildResources());
        }

        return accountables;
    }

    /// <summary>
    /// Default cache implementation: uses <see cref="RoaringDocIdSet"/> for sets that have a density &lt; 1%
    /// and a <see cref="BitDocIdSet"/> over a <see cref="FixedBitSet"/> otherwise.
    /// </summary>
    protected internal virtual CacheAndCount CacheImpl(BulkScorer scorer, int maxDoc)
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

    /// <summary>
    /// <para>
    /// Populates the cache for the given scorer and leaf reader context.
    /// </para>
    /// <para>
    /// Subclasses can override this method to implement custom caching strategies, such as
    /// deferring cache population to a background thread or skipping it when other threads are already
    /// populating the cache. This can be useful for intra-segment searches.
    /// </para>
    /// </summary>
    /// <returns>the cached result if available; otherwise <c>null</c></returns>
    protected virtual CacheAndCount TryPopulateCache(IndexReader.ICacheHelper cacheKey, Weight weight, ScorerSupplier scorerSupplier, LeafReaderContext context)
    {
        CacheAndCount cached = CacheImpl(scorerSupplier.BulkScorer(), context.Reader().MaxDoc());
        PutIfAbsent(weight.GetQuery(), cached, cacheKey);
        return cached;
    }

    private static CacheAndCount CacheIntoBitSet(BulkScorer scorer, int maxDoc)
    {
        FixedBitSet bitSet = new FixedBitSet(maxDoc);
        scorer.Score(new AnonymousLeafCollector(bitSet), null, 0, DocIdSetIterator.NO_MORE_DOCS);
        int count = bitSet.Cardinality();
        return new CacheAndCount(new BitDocIdSet(bitSet, count), count);
    }

    private sealed class AnonymousLeafCollector : ILeafCollector
    {
        private FixedBitSet bitSet;

        public AnonymousLeafCollector(FixedBitSet bitSet)
        {
            this.bitSet = bitSet;
        }

        public void SetScorer(Scorable scorer)
        {
        }

        public void Collect(int doc)
        {
            bitSet.Set(doc);
        }

        public void CollectRange(int min, int max)
        {
            bitSet.Set(min, max);
        }

        public void Collect(DocIdStream stream)
        {
            stream.IntoBitSet(DocIdSetIterator.NO_MORE_DOCS, bitSet, 0);
        }
    }

    private static CacheAndCount CacheIntoRoaringDocIdSet(BulkScorer scorer, int maxDoc)
    {
        RoaringDocIdSet.Builder builder = new RoaringDocIdSet.Builder(maxDoc);
        scorer.Score(new AnonymousLeafCollector1(builder), null, 0, DocIdSetIterator.NO_MORE_DOCS);
        RoaringDocIdSet cache = builder.Build();
        return new CacheAndCount(cache, cache.Cardinality());
    }

    private sealed class AnonymousLeafCollector1 : ILeafCollector
    {
        private RoaringDocIdSet.Builder builder;

        public AnonymousLeafCollector1(RoaringDocIdSet.Builder builder)
        {
            this.builder = builder;
        }

        public void SetScorer(Scorable scorer)
        {
        }

        public void Collect(int doc)
        {
            builder.Add(doc);
        }

        public void CollectRange(int min, int max)
        {
            builder.Add(min, max);
        }

        public void Collect(DocIdStream stream)
        {
            stream.ForEach((v) => builder.Add(v));
        }
    }

    /// <summary>
    /// Return the total number of times that a <see cref="Query"/> has been looked up in this <see cref="IQueryCache"/>. Note that this number is incremented once per segment so running a cached query
    /// only once will increment this counter by the number of segments that are wrapped by the
    /// searcher. Note that by definition, <see cref="GetTotalCount()"/> is the sum of <see cref="GetHitCount()"/> and <see cref="GetMissCount()"/>.
    /// </summary>
    /// <seealso cref="GetHitCount()"/>
    /// <seealso cref="GetMissCount()"/>
    public long GetTotalCount()
    {
        return GetHitCount() + GetMissCount();
    }

    /// <summary>
    /// Over the <see cref="GetTotalCount()">total</see> number of times that a query has been looked up, return
    /// how many times a cached <see cref="DocIdSet"/> has been found and returned.
    /// </summary>
    /// <seealso cref="GetTotalCount()"/>
    /// <seealso cref="GetMissCount()"/>
    public long GetHitCount()
    {
        return hitCount.Sum();
    }

    /// <summary>
    /// Over the <see cref="GetTotalCount()">total</see> number of times that a query has been looked up, return
    /// how many times this query was not contained in the cache.
    /// </summary>
    /// <seealso cref="GetTotalCount()"/>
    /// <seealso cref="GetHitCount()"/>
    public long GetMissCount()
    {
        return missCount.Sum();
    }

    /// <summary>
    /// Return the total number of cache entries (segment-query pairs) currently stored in the cache,
    /// across all partitions.
    /// </summary>
    /// <seealso cref="GetCacheCount()"/>
    /// <seealso cref="GetEvictionCount()"/>
    public long GetCacheSize()
    {
        long cacheSize = 0;
        for (int i = 0; i < this.numberOfPartitions; i++)
        {
            cacheSize += Interlocked.Read(ref this.lruQueryCachePartition[i].cacheSize);
        }
        return cacheSize;
    }

    /// <summary>
    /// Return the total number of cache entries that have been generated and put in the cache. It is
    /// highly desirable to have a <see cref="GetHitCount()">hit count</see> that is much higher than the <see cref="GetCacheCount()">cache count</see> as the opposite would indicate that the query cache makes efforts
    /// in order to cache queries but then they do not get reused.
    /// </summary>
    /// <seealso cref="GetCacheSize()"/>
    /// <seealso cref="GetEvictionCount()"/>
    public long GetCacheCount()
    {
        long cacheCount = 0;
        for (int i = 0; i < this.numberOfPartitions; i++)
        {
            cacheCount += Interlocked.Read(ref this.lruQueryCachePartition[i].cacheCount);
        }
        return cacheCount;
    }

    /// <summary>
    /// Return the number of cache entries that have been removed from the cache either in order to
    /// stay under the maximum configured size/ram usage, or because a segment has been closed. High
    /// numbers of evictions might mean that queries are not reused or that the <see cref="IQueryCachingPolicy">caching policy</see> caches too aggressively on NRT segments which get merged
    /// early.
    /// </summary>
    /// <seealso cref="GetCacheCount()"/>
    /// <seealso cref="GetCacheSize()"/>
    public long GetEvictionCount()
    {
        return GetCacheCount() - GetCacheSize();
    }

    // pkg-private for testing
    internal record QueryMetadata(Query query, long queryRamBytesUsed)
    {
    }

    private class CachingWrapperWeight : ConstantScoreWeight
    {
        internal readonly Weight @in;
        private readonly IQueryCachingPolicy policy;
        // we use an AtomicBoolean because Weight.scorer may be called from multiple
        // threads when IndexSearcher is created with threads
        private readonly AtomicBoolean used;
        internal CachingWrapperWeight(Weight @in, IQueryCachingPolicy policy, LRUQueryCache pclass) : base(@in.GetQuery(), 1F)
        {
            this.pclass = pclass;
            this.@in = @in;
            this.policy = policy;
            used = new AtomicBoolean(false);
        }

        public override IMatches Matches(LeafReaderContext context, int doc)
        {
            return @in.Matches(context, doc);
        }

        private bool CacheEntryHasReasonableWorstCaseSize(int maxDoc)
        {
            // The worst-case (dense) is a bit set which needs one bit per document
            long worstCaseRamUsage = maxDoc / 8;
            // Imagine the worst-case that a cache entry is large than the size of
            // the cache: not only will this entry be trashed immediately but it
            // will also evict all current entries from the cache. For this reason
            // we only cache on an IndexReader if we have available room for
            // 5 different filters on this reader to avoid excessive trashing
            return worstCaseRamUsage * 5 < (this.pclass.maxRamBytesUsed / this.pclass.numberOfPartitions);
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

            IndexReader.ICacheHelper cacheHelper = context.Reader().GetCoreCacheHelper();
            if (cacheHelper == null)
            {
                // this reader has no cache helper
                return @in.ScorerSupplier(context);
            }

            CacheAndCount cached;
            cached = this.pclass.Get(@in.GetQuery(), cacheHelper);
            int maxDoc = context.Reader().MaxDoc();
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
                    return new AnonymousConstantScoreScorerSupplier(0F, ScoreMode.COMPLETE_NO_SCORES, maxDoc, this, cost, supplier, cacheHelper, context);
                }
                else
                {
                    return @in.ScorerSupplier(context);
                }
            }

            if (Asserts.Enabled && !(cached != null))
                throw new InvalidOperationException("cached!=null");
            if (cached == CacheAndCount.EMPTY)
            {
                return null;
            }

            DocIdSetIterator disi = cached.GetEnumerator();
            if (disi == null)
            {
                return null;
            }

            return ConstantScoreScorerSupplier.FromIterator(disi, 0F, ScoreMode.COMPLETE_NO_SCORES, maxDoc);
        }

        private sealed class AnonymousConstantScoreScorerSupplier : ConstantScoreScorerSupplier
        {
            public override DocIdSetIterator GetEnumerator(long leadCost)
            {
                // skip cache operation which would slow query down too much
                if (cost / this.pclass.pclass.skipCacheFactor > leadCost)
                {
                    return supplier[leadCost].GetEnumerator();
                }

                CacheAndCount cached = this.pclass.pclass.TryPopulateCache(cacheHelper, this.pclass.@in, supplier, context);
                // cache is not available, use uncached iterator
                if (cached == null)
                {
                    return supplier[leadCost].GetEnumerator();
                }

                DocIdSetIterator disi = cached.GetEnumerator();
                if (disi == null)
                {
                    // docIdSet.iterator() is allowed to return null when empty but we want a non-null
                    // iterator here
                    disi = DocIdSetIterator.Empty();
                }

                return disi;
            }

            public override long Cost()
            {
                return cost;
            }

            private readonly CachingWrapperWeight pclass;
            private readonly long cost;
            private readonly ScorerSupplier supplier;
            private readonly IndexReader.ICacheHelper cacheHelper;
            private readonly LeafReaderContext context;
            public AnonymousConstantScoreScorerSupplier(float score, ScoreMode scoreMode, int maxDoc, CachingWrapperWeight pclass, long cost, ScorerSupplier supplier, IndexReader.ICacheHelper cacheHelper, LeafReaderContext context) : base(score, scoreMode, maxDoc)
            {
                this.pclass = pclass;
                this.cost = cost;
                this.supplier = supplier;
                this.cacheHelper = cacheHelper;
                this.context = context;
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

            IndexReader.ICacheHelper cacheHelper = context.Reader().GetCoreCacheHelper();
            if (cacheHelper == null)
            {
                // this reader has no cacheHelper
                return @in.Count(context);
            }

            CacheAndCount cached;
            cached = this.pclass.Get(@in.GetQuery(), cacheHelper);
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
    }

    /// <summary>
    /// Partition within a cache.
    /// </summary>
    public class LRUQueryCachePartition
    {
        internal readonly ReentrantReadWriteLock.ReadLock readLock;
        internal readonly ReentrantReadWriteLock.WriteLock writeLock;
        internal readonly ISet<QueryCacheKey> mostRecentlyUsedCacheKeys;
        // Ordered from least to most recently used. Reads reorder it, so they lock it besides holding the read lock.
        private readonly LinkedDictionary<QueryCacheKey, QueryMetadata> uniqueCacheKeys;
        internal int maxSize;
        internal readonly long maxRamBytesUsed;
        internal /*volatile*/ long ramBytesUsed;
        internal /*volatile*/ long cacheCount;
        internal /*volatile*/ long cacheSize;
        internal readonly Dictionary<QueryCacheKey, LRUQueryCache.CacheAndCount> cache;
        // Distinct queries held by this partition, keyed by value. Because routing is by query alone,
        // every (segment, query) entry for a given query lands in this partition, so this map sees all
        // of them. It canonicalizes queries to a single shared instance and reference-counts how many
        // cache entries use each one, so the query object is accounted exactly once. Any mutation
        // operations happen under the write lock.
        internal readonly Dictionary<Query, QueryRef> uniqueQueries;
        internal LRUQueryCachePartition(int maxSize, long maxRamBytesUsed, LRUQueryCache pclass)
        {
            this.pclass = pclass;
            ReentrantReadWriteLock @lock = new ReentrantReadWriteLock();
            writeLock = @lock.GetWriteLock();
            readLock = @lock.GetReadLock();
            uniqueCacheKeys = new LinkedDictionary<QueryCacheKey, QueryMetadata>();
            mostRecentlyUsedCacheKeys = uniqueCacheKeys.KeySet();
            this.maxSize = maxSize;
            this.maxRamBytesUsed = maxRamBytesUsed;
            cache = new Dictionary<QueryCacheKey, LRUQueryCache.CacheAndCount>();
            uniqueQueries = new Dictionary<Query, QueryRef>();
            Interlocked.Exchange(ref this.ramBytesUsed, 0);
        }

        /// <summary>
        /// Canonical instance of a query held by this partition, plus a reference count of the cache
        /// entries (one per segment) that use it and the RAM cost of the query object.
        /// </summary>
        internal sealed class QueryRef
        {
            internal readonly Query canonical;
            internal readonly long queryBytes;
            internal int refCount;
            internal QueryRef(Query canonical, long queryBytes)
            {
                this.canonical = canonical;
                this.queryBytes = queryBytes;
            }
        }

        /// <summary>
        /// Resolve <c>query</c> to this partition's canonical instance for that value, incrementing its
        /// reference count (creating the entry on the first reference). Does not touch <c>RamBytesUsed</c>; callers add the query bytes to it on the first reference (when the returned
        /// ref's count is 1). Must be called under the write lock. Returns the <see cref="QueryRef"/>.
        /// </summary>
        private QueryRef AcquireQuery(Query query)
        {
            if (Asserts.Enabled && !writeLock.IsHeldByCurrentThread())
                throw new InvalidOperationException("writeLock.IsHeldByCurrentThread()");
            if (!uniqueQueries.TryGetValue(query, out QueryRef @ref))
            {
                @ref = new QueryRef(query, QueryRamBytesUsed(query));
                uniqueQueries.Add(query, @ref);
            }

            @ref.refCount++;
            return @ref;
        }

        /// <summary>
        /// Drops one reference to <c>query</c>. If that was the last one, the query is removed and we
        /// hand back its <see cref="QueryRef"/> so the caller can subtract its bytes from <c>RamBytesUsed</c>. Otherwise we return null. We signal "last reference" with a non-null ref and
        /// not with the byte count, because an <see cref="IAccountable"/> query can report 0 bytes. Call this
        /// under the write lock.
        /// </summary>
        private QueryRef ReleaseQuery(Query query)
        {
            if (Asserts.Enabled && !writeLock.IsHeldByCurrentThread())
                throw new InvalidOperationException("writeLock.IsHeldByCurrentThread()");
            if (!uniqueQueries.TryGetValue(query, out QueryRef @ref))
            {
                return null;
            }

            if (--@ref.refCount == 0)
            {
                uniqueQueries.Remove(query);
                return @ref;
            }

            return null;
        }

        /// <summary>
        /// How many bytes one (segment, query) entry costs: its key overhead, its slot in the cache map,
        /// and the cached doc-id set. Both <c>putIfAbsent</c> and <c>remove</c> use this, so the bytes
        /// we add and subtract always match up.
        /// </summary>
        private static long EntryBytes(long perEntryBytes, CacheAndCount cached)
        {
            return perEntryBytes + HASHTABLE_RAM_BYTES_PER_ENTRY + cached.RamBytesUsed();
        }

        internal virtual void SetMaxSize(int maxSize)
        {
            this.maxSize = maxSize;
        }

        // Package private for testing
        internal virtual ISet<QueryCacheKey> Keys()
        {
            readLock.Lock();
            try
            {
                return new HashSet<QueryCacheKey>(cache.KeySet());
            }
            finally
            {
                readLock.Unlock();
            }
        }

        internal virtual IDictionary<QueryCacheKey, QueryMetadata> GetUniqueCacheKeys()
        {
            return uniqueCacheKeys;
        }

        internal virtual void OnQueryCache(QueryCacheKey queryCacheKey, long ramBytesUsed)
        {
            Interlocked.Add(ref this.ramBytesUsed, ramBytesUsed);
            this.pclass.OnQueryCache(queryCacheKey.query, ramBytesUsed);
        }

        internal virtual void OnQueryEviction(QueryCacheKey queryCacheKey, long ramBytesUsed)
        {
            Interlocked.Add(ref this.ramBytesUsed, -ramBytesUsed);
            this.pclass.OnQueryEviction(queryCacheKey.query, ramBytesUsed);
        }

        protected virtual void OnDocIdSetCache(object readerCoreKey, long ramBytesUsed)
        {
            Interlocked.Add(ref cacheSize, 1);
            Interlocked.Add(ref cacheCount, 1);
            Interlocked.Add(ref this.ramBytesUsed, ramBytesUsed);
            this.pclass.OnDocIdSetCache(readerCoreKey, ramBytesUsed);
        }

        protected virtual void OnDocIdSetEviction(object readerCoreKey, int numEntries, long sumRamBytesUsed)
        {
            Interlocked.Add(ref this.ramBytesUsed, -sumRamBytesUsed);
            Interlocked.Add(ref cacheSize, -numEntries);
            this.pclass.OnDocIdSetEviction(readerCoreKey, numEntries, sumRamBytesUsed);
        }

        internal virtual LRUQueryCache.CacheAndCount Get(QueryCacheKey queryCacheKey, Query key, IndexReader.ICacheHelper cacheHelper)
        {
            if (Asserts.Enabled && !(key is BoostQuery == false))
                throw new InvalidOperationException("keyisBoostQuery==false");
            if (Asserts.Enabled && !(key is ConstantScoreQuery == false))
                throw new InvalidOperationException("keyisConstantScoreQuery==false");
            readLock.Lock();
            try
            {
                IndexReader.CacheKey readerKey = cacheHelper.GetKey();
                LRUQueryCache.CacheAndCount cached = cache.GetValueOrDefault(queryCacheKey);
                QueryMetadata record;
                lock (uniqueCacheKeys)
                {
                    if (uniqueCacheKeys.TryGetValue(queryCacheKey, out record))
                    {
                        uniqueCacheKeys.Remove(queryCacheKey);
                        uniqueCacheKeys.Add(queryCacheKey, record);
                    }
                }

                if (record == null || record.query == null)
                {
                    this.pclass.OnMiss(readerKey, key);
                    return null;
                }

                if (cached == null)
                {
                    this.pclass.OnMiss(readerKey, record.query);
                }
                else
                {
                    this.pclass.OnHit(readerKey, record.query);
                }

                return cached;
            }
            finally
            {
                readLock.Unlock();
            }
        }

        internal virtual void PutIfAbsent(QueryCacheKey queryCacheKey, Query query, int queryHash, IndexReader.ICacheHelper cacheHelper, LRUQueryCache.CacheAndCount cached)
        {
            if (Asserts.Enabled && !(query is BoostQuery == false))
                throw new InvalidOperationException("queryisBoostQuery==false");
            if (Asserts.Enabled && !(query is ConstantScoreQuery == false))
                throw new InvalidOperationException("queryisConstantScoreQuery==false");
            // Pre-calculate values outside lock. perEntryBytes is the query-independent per-entry
            // overhead. The query object is accounted separately, once per distinct query.
            long perEntryBytes = queryCacheKey.RamBytesUsed();
            IndexReader.CacheKey cacheKey = cacheHelper.GetKey();
            long entryBytes = EntryBytes(perEntryBytes, cached);
            writeLock.Lock();
            try
            {
                // Entry already cached: skip canonicalization and the reference count.
                if (cache.ContainsKey(queryCacheKey))
                {
                    return;
                }

                // Absent: canonicalize the query to this partition's shared instance and store the entry
                // under it, so every segment's entry for this query references a single Query object. We
                // only acquire a reference on this path, so there is nothing to undo.
                QueryRef @ref = AcquireQuery(query);
                bool firstReference = @ref.refCount == 1;
                Query canonical = @ref.canonical;
                QueryCacheKey key = ReferenceEquals(canonical, queryCacheKey.query) ? queryCacheKey : new QueryCacheKey(cacheKey, canonical, queryHash);
                cache.Add(key, cached);
                // The query is accounted once per distinct query (on its first reference). The per-entry
                // overhead and the cached doc-id set are accounted per (segment, query) entry.
                QueryMetadata metadata = new QueryMetadata(canonical, perEntryBytes);
                uniqueCacheKeys.PutIfAbsent(key, metadata);
                if (firstReference)
                {
                    OnQueryCache(key, @ref.queryBytes);
                }

                OnDocIdSetCache(cacheKey, entryBytes);
                EvictIfNecessary();
            }
            finally
            {
                writeLock.Unlock();
            }

            if (this.pclass.registeredClosedListeners.TryAdd(cacheKey, true))
            {
                // we just created a new leaf cache, need to register a close listener
                cacheHelper.AddClosedListener(this.pclass.ClearCoreCacheKey);
            }
        }

        protected virtual void OnClear()
        {
            if (Asserts.Enabled && !writeLock.IsHeldByCurrentThread())
                throw new InvalidOperationException("writeLock.IsHeldByCurrentThread()");
            Interlocked.Exchange(ref this.ramBytesUsed, 0);
            Interlocked.Exchange(ref this.cacheSize, 0);
        }

        internal virtual void Remove(QueryCacheKey queryCacheKey)
        {
            Remove(queryCacheKey, -1);
        }

        /// <summary>
        /// Remove a cache entry. <c>knownPerEntryBytes</c> &gt;= 0 means the caller already removed the
        /// <c>uniqueCacheKeys</c> entry (e.g. eviction) and passes its per-entry overhead; otherwise it
        /// is removed here. The query's reference count is dropped, and the query bytes are subtracted
        /// from <c>RamBytesUsed</c> when its last entry goes.
        /// </summary>
        private void Remove(QueryCacheKey queryCacheKey, long knownPerEntryBytes)
        {
            writeLock.Lock();
            try
            {
                CacheAndCount cacheAndCount = cache.RemoveAt(queryCacheKey);

                long perEntryBytes;
                bool tracked;
                if (knownPerEntryBytes >= 0)
                {
                    perEntryBytes = knownPerEntryBytes;
                    tracked = true;
                }
                else
                {
                    QueryMetadata queryMetadata = uniqueCacheKeys.RemoveAt(queryCacheKey);
                    tracked = queryMetadata != null && queryMetadata.query != null;
                    perEntryBytes = tracked ? queryMetadata.queryRamBytesUsed : 0;
                }

                // Per (segment, query) entry: the cached doc-id set plus this entry's overhead.

                long entryBytes = 0;
                if (cacheAndCount != null)
                {
                    entryBytes = EntryBytes(perEntryBytes, cacheAndCount);
                    OnDocIdSetEviction(queryCacheKey.cacheKey, 1, entryBytes);
                }

                // Once per distinct query: reclaim the query bytes when its last entry goes.
                QueryRef released = tracked ? ReleaseQuery(queryCacheKey.query) : null;
                if (released != null)
                {
                    OnQueryEviction(queryCacheKey, released.queryBytes);
                }
            }
            finally
            {
                writeLock.Unlock();
            }
        }

        public virtual void Clear()
        {
            writeLock.Lock();
            try
            {
                cache.Clear();
                // Note that this also clears the uniqueCacheKeys map since mostRecentlyUsedCacheKeys is the
                // uniqueCacheKeys.keySet view:
                mostRecentlyUsedCacheKeys.Clear();
                uniqueQueries.Clear();
                OnClear();
            }
            finally
            {
                writeLock.Unlock();
            }
        }

        internal virtual ICollection<IAccountable> GetChildResources()
        {
            writeLock.Lock();
            try
            {
                return Accountables.NamedAccountables<QueryCacheKey, CacheAndCount>("segment", cache);
            }
            finally
            {
                writeLock.Unlock();
            }
        }

        internal virtual bool RequiresEviction()
        {
            int size = mostRecentlyUsedCacheKeys.Count;
            if (size == 0)
            {
                return false;
            }
            else
            {
                return size > maxSize || Interlocked.Read(ref this.ramBytesUsed) > maxRamBytesUsed;
            }
        }

        private void EvictIfNecessary()
        {
            if (Asserts.Enabled && !writeLock.IsHeldByCurrentThread())
                throw new InvalidOperationException("writeLock.IsHeldByCurrentThread()");
            // under a lock to make sure that mostRecentlyUsedCacheKeys and cache keep sync'ed
            if (RequiresEviction())
            {
                do
                {
                    KeyValuePair<QueryCacheKey, QueryMetadata> entry = uniqueCacheKeys.First();
                    if (!uniqueCacheKeys.Remove(entry.Key))
                    {
                        // the hash of the query changed since it has been put into the cache
                        throw new ConcurrentModificationException("Removal from the cache failed! This " + "is probably due to a query which has been modified after having been put into " + " the cache or a badly implemented clone(). Query class: [" + entry.Key.GetType() + "], query: [" + entry.Key + "]");
                    }

                    Remove(entry.Key, entry.Value.queryRamBytesUsed);
                }
                while (RequiresEviction());
            }
        }

        public virtual void ClearQuery(Query query)
        {
            writeLock.Lock();
            try
            {
                lock (this.pclass.queriesToClean)
                {
                    this.pclass.queriesToClean.Add(query);
                }
            }
            finally
            {
                writeLock.Unlock();
            }
        }

        internal virtual IList<QueryCacheKey> CachedQueries()
        {
            readLock.Lock();
            try
            {
                lock (uniqueCacheKeys)
                {
                    return new List<QueryCacheKey>(mostRecentlyUsedCacheKeys);
                }
            }
            finally
            {
                readLock.Unlock();
            }
        }

        private readonly LRUQueryCache pclass;
    }

    internal virtual int GetPartitionNumber(QueryCacheKey queryCacheKey)
    {
        return GetPartitionNumber(queryCacheKey.query);
    }

    // Route to a partition by the query alone (not the segment), so that every (segment, query) entry
    // for a given query lands in the same partition. This lets each partition maintain a complete,
    // cache-wide view of the queries it holds (see uniqueQueries), which is what makes per-partition
    // query canonicalization and count-once RAM accounting correct.
    private int GetPartitionNumber(Query query)
    {
        return query.GetHashCode() & (this.numberOfPartitions - 1);
    }

    /// <summary>
    /// Cache of doc ids with a count.
    /// </summary>
    public class CacheAndCount : IAccountable
    {
        internal static readonly CacheAndCount EMPTY = new CacheAndCount(DocIdSet.EMPTY, 0);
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

    internal class QueryCacheKey : IAccountable
    {
        private static readonly long BASE_RAM_BYTES_USED = RamUsageEstimator.ShallowSizeOfInstance(typeof(QueryCacheKey));
        internal IndexReader.CacheKey cacheKey;
        internal Query query;
        private readonly int hash;
        internal QueryCacheKey(IndexReader.CacheKey cacheKey, Query query) : this(cacheKey, query, query.GetHashCode())
        {
        }

        // Variant that reuses an already-computed query.hashCode() to avoid recomputing it (query
        // hashing, e.g. murmur over term bytes, is a hot cost on get/putIfAbsent).
        internal QueryCacheKey(IndexReader.CacheKey cacheKey, Query query, int queryHash)
        {
            this.cacheKey = cacheKey;
            this.query = query;
            this.hash = 31 * JavaSystem.IdentityHashCode(cacheKey) + queryHash;
        }

        public override int GetHashCode()
        {
            return hash;
        }

        public override bool Equals(object o)
        {
            if (this == o)
                return true;
            if (o == null || GetType() != o.GetType())
                return false;
            QueryCacheKey queryCacheKey = (QueryCacheKey)o;
            if (!Objects.Equals(cacheKey, queryCacheKey.cacheKey))
                return false;
            if (!Objects.Equals(query, queryCacheKey.query))
                return false;
            return true;
        }

        public virtual long RamBytesUsed()
        {
            // Per-entry overhead only: the QueryCacheKey object plus its slot in the uniqueCacheKeys
            // LinkedHashMap. The query object is accounted separately, once per distinct query.
            return BASE_RAM_BYTES_USED + LINKED_HASHTABLE_RAM_BYTES_PER_ENTRY;
        }
    }

    /// <summary>
    /// <para>
    /// Configuration for automatic background cache cleanup. When provided to the <see cref="Lucene.Search.LRUQueryCache"/> constructor, a background thread will periodically invoke <see cref="CleanUp()"/> to
    /// remove stale entries from closed segments or cleared queries.
    /// </para>
    /// <para>
    /// The <c>scheduleDelayMs</c> parameter controls the fixed delay in milliseconds between
    /// successive cleanup runs. The <c>scheduledThreadPoolExecutor</c> is the executor used to
    /// schedule cleanup tasks. If the executor is <c>null</c>, no background cleanup is performed and
    /// the caller must invoke <see cref="CleanUp()"/> manually.
    /// </para>
    /// </summary>
    public class CacheCleanUpParameters
    {
        // 1 minute
        private long scheduleDelayMs = 60 * 1000;
        private readonly Optional<ScheduledThreadPoolExecutor> scheduledThreadPoolExecutor;
        public CacheCleanUpParameters(long scheduleDelayMs, ScheduledThreadPoolExecutor scheduledThreadPoolExecutor)
        {
            this.scheduledThreadPoolExecutor = Optional<ScheduledThreadPoolExecutor>.OfNullable(scheduledThreadPoolExecutor);
            this.scheduleDelayMs = scheduleDelayMs;
        }

        public virtual long GetScheduleDelayMs()
        {
            return scheduleDelayMs;
        }

        public virtual Optional<ScheduledThreadPoolExecutor> GetScheduledThreadPoolExecutor()
        {
            return scheduledThreadPoolExecutor;
        }
    }

    /// <summary>
    /// <para>
    /// Removes stale cache entries that have been marked for cleanup, such as entries belonging to
    /// closed segments or explicitly cleared queries. This method is safe to call concurrently.
    /// </para>
    /// <para>
    /// If a <see cref="CacheCleanUpParameters"/> with a <c>java.util.concurrent.ScheduledThreadPoolExecutor</c> was provided at construction time, this
    /// method is invoked automatically at the configured interval and does not need to be called
    /// manually. Otherwise, the caller should invoke this method periodically to prevent stale entries
    /// from accumulating and consuming memory.
    /// </para>
    /// </summary>
    public virtual void CleanUp()
    {
        lock (this)
        {
            ISet<IndexReader.CacheKey> keysToCleanCopy;
            lock (keysToClean)
            {
                keysToCleanCopy = Set.CopyOf(keysToClean);
                keysToClean.Clear();
            }

            ISet<Query> queriesToCleanCopy;
            lock (queriesToClean)
            {
                queriesToCleanCopy = Set.CopyOf(queriesToClean);
                queriesToClean.Clear();
            }

            // Break early if there are no stale keys to be cleaned up.
            if (keysToCleanCopy.IsEmpty() && queriesToCleanCopy.IsEmpty())
            {
                return;
            }

            foreach (QueryCacheKey queryCacheKey in Keys())
            {
                bool shouldEvict = (queryCacheKey.cacheKey != null && keysToCleanCopy.Contains(queryCacheKey.cacheKey)) || (queryCacheKey.query != null && queriesToCleanCopy.Contains(queryCacheKey.query));
                if (shouldEvict)
                {
                    int partitionNumber = GetPartitionNumber(queryCacheKey);
                    lruQueryCachePartition[partitionNumber].Remove(queryCacheKey);
                }
            }
        }
    }
}
