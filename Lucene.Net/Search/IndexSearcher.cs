using Org.Apache.Lucene.Index;
using Org.Apache.Lucene.Search.Similarities;
using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Util;
using Org.Apache.Lucene.Util.Automaton;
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
public class IndexSearcher
{
    internal static int maxClauseCount = 1024;
    private static QueryCache DEFAULT_QUERY_CACHE;
    private static QueryCachingPolicy DEFAULT_CACHING_POLICY = new UsageTrackingQueryCachingPolicy();
    private QueryTimeout queryTimeout = null;
    // partialResult may be set on one of the threads of the executor. It may be correct to not make
    // this variable volatile since joining these threads should ensure a happens-before relationship
    // that guarantees that writes become visible on the main thread, but making the variable volatile
    // shouldn't hurt either.
    private volatile bool partialResult = false;
    static IndexSearcher()
    {
        int maxCachedQueries = 1000;
        // min of 32MB or 5% of the heap size
        long maxRamBytesUsed = Math.Min(1L << 25, Runtime.GetRuntime().MaxMemory() / 20);
        DEFAULT_QUERY_CACHE = new LRUQueryCache(maxCachedQueries, maxRamBytesUsed);
    }

    /// <summary>
    /// By default, we count hits accurately up to 1000. This makes sure that we don't spend most time
    /// on computing hit counts
    /// </summary>
    private static readonly int TOTAL_HITS_THRESHOLD = 1000;
    /// <summary>
    /// Thresholds for index slice allocation logic. To change the default, extend <code> IndexSearcher
    /// </code> and use custom values
    /// </summary>
    private static readonly int MAX_DOCS_PER_SLICE = 250000;
    private static readonly int MAX_SEGMENTS_PER_SLICE = 5;
    // package private for testing!
    internal readonly IndexReader reader;
    // NOTE: these members might change in incompatible ways
    // in the next release
    protected readonly IndexReaderContext readerContext;
    protected readonly IList<LeafReaderContext> leafContexts;
    /// <summary>
    /// Used with executor - LeafSlice supplier where each slice holds a set of leafs executed within
    /// one thread. We are caching it instead of creating it eagerly to avoid calling a protected
    /// method from constructor, which is a bad practice. Always non-null, regardless of whether an
    /// executor is provided or not.
    /// </summary>
    private readonly Func<LeafSlice[]> leafSlicesSupplier;
    // Used internally for load balancing threads executing for the query
    private readonly TaskExecutor taskExecutor;
    // the default Similarity
    private static readonly Similarity defaultSimilarity = new BM25Similarity();
    private QueryCache queryCache = DEFAULT_QUERY_CACHE;
    private QueryCachingPolicy queryCachingPolicy = DEFAULT_CACHING_POLICY;
    /// <summary>
    /// Expert: returns a default Similarity instance. In general, this method is only called to
    /// initialize searchers and writers. User code and query implementations should respect {@link
    /// IndexSearcher#getSimilarity()}.
    /// </summary>
    /// <remarks>@lucene.internal</remarks>
    public static Similarity GetDefaultSimilarity()
    {
        return defaultSimilarity;
    }

    /// <summary>
    /// Expert: returns leaf contexts associated with this searcher. This is an internal method exposed
    /// for tests only.
    /// </summary>
    /// <remarks>@lucene.internal</remarks>
    public virtual IList<LeafReaderContext> GetLeafContexts()
    {
        return leafContexts;
    }

    /// <summary>
    /// Expert: Get the default {@link QueryCache} or {@code null} if the cache is disabled.
    /// </summary>
    /// <remarks>@lucene.internal</remarks>
    public static QueryCache GetDefaultQueryCache()
    {
        return DEFAULT_QUERY_CACHE;
    }

    /// <summary>
    /// Expert: set the default {@link QueryCache} instance.
    /// </summary>
    /// <remarks>@lucene.internal</remarks>
    public static void SetDefaultQueryCache(QueryCache defaultQueryCache)
    {
        DEFAULT_QUERY_CACHE = defaultQueryCache;
    }

    /// <summary>
    /// Expert: Get the default {@link QueryCachingPolicy}.
    /// </summary>
    /// <remarks>@lucene.internal</remarks>
    public static QueryCachingPolicy GetDefaultQueryCachingPolicy()
    {
        return DEFAULT_CACHING_POLICY;
    }

    /// <summary>
    /// Expert: set the default {@link QueryCachingPolicy} instance.
    /// </summary>
    /// <remarks>@lucene.internal</remarks>
    public static void SetDefaultQueryCachingPolicy(QueryCachingPolicy defaultQueryCachingPolicy)
    {
        DEFAULT_CACHING_POLICY = defaultQueryCachingPolicy;
    }

    /// <summary>
    /// The Similarity implementation used by this searcher.
    /// </summary>
    private Similarity similarity = defaultSimilarity;
    /// <summary>
    /// Creates a searcher searching the provided index.
    /// </summary>
    public IndexSearcher(IndexReader r) : this(r, null)
    {
    }

    /// <summary>
    /// Runs searches for each segment separately, using the provided Executor. NOTE: if you are using
    /// {@link NIOFSDirectory}, do not use the shutdownNow method of ExecutorService as this uses
    /// Thread.interrupt under-the-hood which can silently close file descriptors (see <a href=
    ///"https://issues.apache.org/jira/browse/LUCENE-2239">LUCENE-2239</a>).
    /// </summary>
    /// <remarks>@lucene.experimental</remarks>
    public IndexSearcher(IndexReader r, Executor executor) : this(r.GetContext(), executor)
    {
    }

    /// <summary>
    /// Creates a searcher searching the provided top-level {@link IndexReaderContext}.
    /// 
    /// <p>Given a non-<code>null</code> {@link Executor} this method runs searches for each segment
    /// separately, using the provided Executor. NOTE: if you are using {@link NIOFSDirectory}, do not
    /// use the shutdownNow method of ExecutorService as this uses Thread.interrupt under-the-hood
    /// which can silently close file descriptors (see <a href=
    ///"https://issues.apache.org/jira/browse/LUCENE-2239">LUCENE-2239</a>).
    /// </summary>
    /// <remarks>
    /// @seeIndexReaderContext
    /// @seeIndexReader#getContext()
    /// @lucene.experimental
    /// </remarks>
    public IndexSearcher(IndexReaderContext context, Executor executor)
    {
        if (!(context.isTopLevel))
            Debug.Fail("IndexSearcher's ReaderContext must be topLevel for reader " + context.Reader());
        reader = context.Reader();
        this.taskExecutor = executor == null ? new TaskExecutor(Runnable.Run()) : new TaskExecutor(executor);
        this.readerContext = context;
        leafContexts = context.Leaves();
        Func<IList<LeafReaderContext>, LeafSlice[]> slicesProvider = executor == null ? ((leaves) => leaves.IsEmpty() ? new LeafSlice[0] : new LeafSlice[]
        {
            new LeafSlice(new List(leaves.Stream().Map(LeafReaderContextPartition.CreateForEntireSegment()).ToList()))
        }

        ) : this.Slices();
        leafSlicesSupplier = new CachingLeafSlicesSupplier(slicesProvider, leafContexts);
    }

    /// <summary>
    /// Creates a searcher searching the provided top-level {@link IndexReaderContext}.
    /// </summary>
    /// <remarks>
    /// @seeIndexReaderContext
    /// @seeIndexReader#getContext()
    /// @lucene.experimental
    /// </remarks>
    public IndexSearcher(IndexReaderContext context) : this(context, null)
    {
    }

    /// <summary>
    /// Return the maximum number of clauses permitted, 1024 by default. Attempts to add more than the
    /// permitted number of clauses cause {@link TooManyClauses} to be thrown.
    /// </summary>
    /// <remarks>@see#setMaxClauseCount(int)</remarks>
    public static int GetMaxClauseCount()
    {
        return maxClauseCount;
    }

    /// <summary>
    /// Set the maximum number of clauses permitted per Query. Default value is 1024.
    /// </summary>
    public static void SetMaxClauseCount(int value)
    {
        if (value < 1)
        {
            throw new ArgumentException("maxClauseCount must be >= 1");
        }

        maxClauseCount = value;
    }

    /// <summary>
    /// Set the {@link QueryCache} to use when scores are not needed. A value of {@code null} indicates
    /// that query matches should never be cached. This method should be called <b>before</b> starting
    /// using this {@link IndexSearcher}.
    /// 
    /// <p>NOTE: When using a query cache, queries should not be modified after they have been passed
    /// to IndexSearcher.
    /// </summary>
    /// <remarks>
    /// @seeQueryCache
    /// @lucene.experimental
    /// </remarks>
    public virtual void SetQueryCache(QueryCache queryCache)
    {
        this.queryCache = queryCache;
    }

    /// <summary>
    /// Return the query cache of this {@link IndexSearcher}. This will be either the {@link
    /// #getDefaultQueryCache() default query cache} or the query cache that was last set through
    /// {@link #setQueryCache(QueryCache)}. A return value of {@code null} indicates that caching is
    /// disabled.
    /// </summary>
    /// <remarks>@lucene.experimental</remarks>
    public virtual QueryCache GetQueryCache()
    {
        return queryCache;
    }

    /// <summary>
    /// Set the {@link QueryCachingPolicy} to use for query caching. This method should be called
    /// <b>before</b> starting using this {@link IndexSearcher}.
    /// </summary>
    /// <remarks>
    /// @seeQueryCachingPolicy
    /// @lucene.experimental
    /// </remarks>
    public virtual void SetQueryCachingPolicy(QueryCachingPolicy queryCachingPolicy)
    {
        this.queryCachingPolicy = Objects.RequireNonNull(queryCachingPolicy);
    }

    /// <summary>
    /// Return the query cache of this {@link IndexSearcher}. This will be either the {@link
    /// #getDefaultQueryCachingPolicy() default policy} or the policy that was last set through {@link
    /// #setQueryCachingPolicy(QueryCachingPolicy)}.
    /// </summary>
    /// <remarks>@lucene.experimental</remarks>
    public virtual QueryCachingPolicy GetQueryCachingPolicy()
    {
        return queryCachingPolicy;
    }

    /// <summary>
    /// Expert: Creates an array of leaf slices each holding a subset of the given leaves. Each {@link
    /// LeafSlice} is executed in a single thread. By default, segments with more than
    /// MAX_DOCS_PER_SLICE will get their own thread.
    /// 
    /// <p>It is possible to leverage intra-segment concurrency by splitting segments into multiple
    /// partitions. Such behaviour is not enabled by default as there is still a performance penalty
    /// for queries that require segment-level computation ahead of time, such as points/range queries.
    /// This is an implementation limitation that we expect to improve in future releases, see <a 
    ///href="https://github.com/apache/lucene/issues/13745">the corresponding github issue</a>.
    /// </summary>
    protected virtual LeafSlice[] Slices(IList<LeafReaderContext> leaves)
    {
        return Slices(leaves, MAX_DOCS_PER_SLICE, MAX_SEGMENTS_PER_SLICE, false);
    }

    /// <summary>
    /// Static method to segregate LeafReaderContexts amongst multiple slices. Creates slices according
    /// to the provided max number of documents per slice and max number of segments per slice. Splits
    /// segments into partitions when the last argument is true.
    /// </summary>
    /// <param name = "leaves">the leaves to slice</param>
    /// <param name = "maxDocsPerSlice">the maximum number of documents in a single slice</param>
    /// <param name = "maxSegmentsPerSlice">the maximum number of segments in a single slice</param>
    /// <param name = "allowSegmentPartitions">whether segments may be split into partitions according to the
    ///     provided maxDocsPerSlice argument. When <code>true</code>, if a segment holds more
    ///     documents than the provided max docs per slice, it is split into equal size partitions that
    ///     each gets its own slice assigned.</param>
    /// <returns>the array of slices</returns>
    public static LeafSlice[] Slices(IList<LeafReaderContext> leaves, int maxDocsPerSlice, int maxSegmentsPerSlice, bool allowSegmentPartitions)
    {
        // Make a copy so we can sort:
        IList<LeafReaderContext> sortedLeaves = new List(leaves);
        // Sort by maxDoc, descending:
        sortedLeaves.Sort(Collections.ReverseOrder(Comparator.ComparingInt(((l) => l.Reader().MaxDoc()))));
        if (allowSegmentPartitions)
        {
            IList<IList<LeafReaderContextPartition>> groupedLeafPartitions = new List();
            int currentSliceNumDocs = 0;
            IList<LeafReaderContextPartition> group = null;
            foreach (LeafReaderContext ctx in sortedLeaves)
            {
                if (ctx.Reader().MaxDoc() > maxDocsPerSlice)
                {
                    if (!(group == null))
                        Debug.Fail("group==null");
                    // if the segment does not fit in a single slice, we split it into maximum 5 partitions of
                    // equal size
                    int numSlices = Math.Min(5, Math.CeilDiv(ctx.Reader().MaxDoc(), maxDocsPerSlice));
                    int numDocs = ctx.Reader().MaxDoc() / numSlices;
                    int maxDocId = numDocs;
                    int minDocId = 0;
                    for (int i = 0; i < numSlices - 1; i++)
                    {
                        groupedLeafPartitions.Add(Collections.SingletonList(LeafReaderContextPartition.CreateFromAndTo(ctx, minDocId, maxDocId)));
                        minDocId = maxDocId;
                        maxDocId += numDocs;
                    }

                    // the last slice gets all the remaining docs
                    groupedLeafPartitions.Add(Collections.SingletonList(LeafReaderContextPartition.CreateFromAndTo(ctx, minDocId, ctx.Reader().MaxDoc())));
                }
                else
                {
                    if (group == null)
                    {
                        group = new List();
                        groupedLeafPartitions.Add(group);
                    }

                    group.Add(LeafReaderContextPartition.CreateForEntireSegment(ctx));
                    currentSliceNumDocs += ctx.Reader().MaxDoc();
                    // We only split a segment when it does not fit entirely in a slice. We don't partition
                    // the
                    // segment that makes the current slice (which holds multiple segments) go over
                    // maxDocsPerSlice. This means that a slice either contains multiple entire segments, or a
                    // single partition of a segment.
                    if (group.Count >= maxSegmentsPerSlice || currentSliceNumDocs > maxDocsPerSlice)
                    {
                        group = null;
                        currentSliceNumDocs = 0;
                    }
                }
            }

            LeafSlice[] slices = new LeafSlice[groupedLeafPartitions.Count];
            int upto = 0;
            foreach (IList<LeafReaderContextPartition> currentGroup in groupedLeafPartitions)
            {
                slices[upto] = new LeafSlice(currentGroup);
                ++upto;
            }

            return slices;
        }

        IList<IList<LeafReaderContext>> groupedLeaves = new List();
        long docSum = 0;
        IList<LeafReaderContext> group = null;
        foreach (LeafReaderContext ctx in sortedLeaves)
        {
            if (ctx.Reader().MaxDoc() > maxDocsPerSlice)
            {
                if (!(group == null))
                    Debug.Fail("group==null");
                groupedLeaves.Add(Collections.SingletonList(ctx));
            }
            else
            {
                if (group == null)
                {
                    group = new List();
                    group.Add(ctx);
                    groupedLeaves.Add(group);
                }
                else
                {
                    group.Add(ctx);
                }

                docSum += ctx.Reader().MaxDoc();
                if (group.Count >= maxSegmentsPerSlice || docSum > maxDocsPerSlice)
                {
                    group = null;
                    docSum = 0;
                }
            }
        }

        LeafSlice[] slices = new LeafSlice[groupedLeaves.Count];
        int upto = 0;
        foreach (IList<LeafReaderContext> currentLeaf in groupedLeaves)
        {
            slices[upto] = new LeafSlice(new List(currentLeaf.Stream().Map(LeafReaderContextPartition.CreateForEntireSegment()).ToList()));
            ++upto;
        }

        return slices;
    }

    /// <summary>
    /// Return the {@link IndexReader} this searches.
    /// </summary>
    public virtual IndexReader GetIndexReader()
    {
        return reader;
    }

    /// <summary>
    /// Returns a {@link StoredFields} reader for the stored fields of this index.
    /// 
    /// <p>Sugar for <code>.getIndexReader().storedFields()</code>
    /// 
    /// <p>This call never returns {@code null}, even if no stored fields were indexed. The returned
    /// instance should only be used by a single thread.
    /// 
    /// <p>Example:
    /// 
    /// <pre class="prettyprint">
    /// TopDocs hits = searcher.search(query, 10);
    /// StoredFields storedFields = searcher.storedFields();
    /// for (ScoreDoc hit : hits.scoreDocs) {
    ///   Document doc = storedFields.document(hit.doc);
    /// }
    /// </pre>
    /// </summary>
    /// <exception cref = "IOException">If there is a low-level IO error</exception>
    /// <remarks>@seeIndexReader#storedFields()</remarks>
    public virtual StoredFields StoredFields()
    {
        return reader.StoredFields();
    }

    /// <summary>
    /// Expert: Set the Similarity implementation used by this IndexSearcher.
    /// </summary>
    public virtual void SetSimilarity(Similarity similarity)
    {
        this.similarity = similarity;
    }

    /// <summary>
    /// Expert: Get the {@link Similarity} to use to compute scores. This returns the {@link
    /// Similarity} that has been set through {@link #setSimilarity(Similarity)} or the default {@link
    /// Similarity} if none has been set explicitly.
    /// </summary>
    public virtual Similarity GetSimilarity()
    {
        return similarity;
    }

    /// <summary>
    /// Count how many documents match the given query. May be faster than counting number of hits by
    /// collecting all matches, as the number of hits is retrieved from the index statistics when
    /// possible.
    /// </summary>
    public virtual int Count(Query query)
    {
        // Rewrite query before optimization check
        query = Rewrite(new ConstantScoreQuery(query));
        if (query is ConstantScoreQuery csq)
        {
            query = csq.GetQuery();
        }

        // Check if two clause disjunction optimization applies
        if (query is BooleanQuery booleanQuery && this.reader.HasDeletions() == false && booleanQuery.IsTwoClausePureDisjunctionWithTerms())
        {
            Query[] queries = booleanQuery.RewriteTwoClauseDisjunctionWithTermsForCount(this);
            int countTerm1 = Count(queries[0]);
            int countTerm2 = Count(queries[1]);
            if (countTerm1 == 0 || countTerm2 == 0)
            {
                return Math.Max(countTerm1, countTerm2); // Only apply optimization if the intersection is significantly smaller than the union
            }
            else if ((double)(Math.Min(countTerm1, countTerm2)) / Math.Max(countTerm1, countTerm2) < 0.1)
            {
                return countTerm1 + countTerm2 - Count(queries[2]);
            }
        }

        return Search(new ConstantScoreQuery(query), new TotalHitCountCollectorManager(GetSlices()));
    }

    /// <summary>
    /// Returns the leaf slices used for concurrent searching. Override {@link #slices(List)} to
    /// customize how slices are created.
    /// </summary>
    /// <remarks>@lucene.experimental</remarks>
    public LeafSlice[] GetSlices()
    {
        return leafSlicesSupplier.Get();
    }

    /// <summary>
    /// Finds the top <code>n</code> hits for <code>query</code> where all results are after a previous
    /// result (<code>after</code>).
    /// 
    /// <p>By passing the bottom result from a previous page as <code>after</code>, this method can be
    /// used for efficient 'deep-paging' across potentially large result sets.
    /// </summary>
    /// <exception cref = "TooManyClauses">If a query would exceed {@link IndexSearcher#getMaxClauseCount()}
    ///     clauses.</exception>
    public virtual TopDocs SearchAfter(ScoreDoc after, Query query, int numHits)
    {
        int limit = Math.Max(1, reader.MaxDoc());
        if (after != null && after.doc >= limit)
        {
            throw new ArgumentException("after.doc exceeds the number of documents in the reader: after.doc=" + after.doc + " limit=" + limit);
        }

        int cappedNumHits = Math.Min(numHits, limit);
        bool supportsConcurrency = GetSlices().Length > 1;
        CollectorManager<TopScoreDocCollector, TopDocs> manager = new TopScoreDocCollectorManager(cappedNumHits, after, TOTAL_HITS_THRESHOLD, supportsConcurrency);
        return Search(query, manager);
    }

    /// <summary>
    /// Get the configured {@link QueryTimeout} for all searches that run through this {@link
    /// IndexSearcher}, or {@code null} if not set.
    /// </summary>
    public virtual QueryTimeout GetTimeout()
    {
        return this.queryTimeout;
    }

    /// <summary>
    /// Set a {@link QueryTimeout} for all searches that run through this {@link IndexSearcher}.
    /// </summary>
    public virtual void SetTimeout(QueryTimeout queryTimeout)
    {
        this.queryTimeout = queryTimeout;
    }

    /// <summary>
    /// Finds the top <code>n</code> hits for <code>query</code>.
    /// </summary>
    /// <exception cref = "TooManyClauses">If a query would exceed {@link IndexSearcher#getMaxClauseCount()}
    ///     clauses.</exception>
    public virtual TopDocs Search(Query query, int n)
    {
        return SearchAfter(null, query, n);
    }

    /// <summary>
    /// Lower-level search API.
    /// 
    /// <p>{@link LeafCollector#collect(int)} is called for every matching document.
    /// </summary>
    /// <exception cref = "TooManyClauses">If a query would exceed {@link IndexSearcher#getMaxClauseCount()}
    ///     clauses.</exception>
    /// <remarks>
    /// @deprecatedThis method is being deprecated in favor of {@link IndexSearcher#search(Query,
    ///     CollectorManager)} due to its support for concurrency in IndexSearcher
    /// </remarks>
    [Obsolete("Obsolete")]
    public virtual void Search(Query query, Collector collector)
    {
        query = Rewrite(query, collector.ScoreMode().NeedsScores());
        Weight weight = CreateWeight(query, collector.ScoreMode(), 1);
        collector.SetWeight(weight);
        foreach (LeafReaderContext ctx in leafContexts)
        {
            // search each subreader
            SearchLeaf(ctx, 0, DocIdSetIterator.NO_MORE_DOCS, weight, collector);
        }
    }

    /// <summary>
    /// Returns true if any search hit the {@link #setTimeout(QueryTimeout) timeout}.
    /// </summary>
    public virtual bool TimedOut()
    {
        return partialResult;
    }

    /// <summary>
    /// Search implementation with arbitrary sorting, plus control over whether hit scores and max
    /// score should be computed. Finds the top <code>n</code> hits for <code>query</code>, and sorting
    /// the hits by the criteria in <code>sort</code>. If <code>doDocScores</code> is <code>true</code>
    /// then the score of each hit will be computed and returned. If <code>doMaxScore</code> is <code>
    /// true</code> then the maximum score over all collected hits will be computed.
    /// </summary>
    /// <exception cref = "TooManyClauses">If a query would exceed {@link IndexSearcher#getMaxClauseCount()}
    ///     clauses.</exception>
    public virtual TopFieldDocs Search(Query query, int n, Sort sort, bool doDocScores)
    {
        return SearchAfter(null, query, n, sort, doDocScores);
    }

    /// <summary>
    /// Search implementation with arbitrary sorting.
    /// </summary>
    /// <param name = "query">The query to search for</param>
    /// <param name = "n">Return only the top n results</param>
    /// <param name = "sort">The {@link org.apache.lucene.search.Sort} object</param>
    /// <returns>The top docs, sorted according to the supplied {@link org.apache.lucene.search.Sort}
    ///     instance</returns>
    /// <exception cref = "IOException">if there is a low-level I/O error</exception>
    public virtual TopFieldDocs Search(Query query, int n, Sort sort)
    {
        return SearchAfter(null, query, n, sort, false);
    }

    /// <summary>
    /// Finds the top <code>n</code> hits for <code>query</code> where all results are after a previous
    /// result (<code>after</code>).
    /// 
    /// <p>By passing the bottom result from a previous page as <code>after</code>, this method can be
    /// used for efficient 'deep-paging' across potentially large result sets.
    /// </summary>
    /// <exception cref = "TooManyClauses">If a query would exceed {@link IndexSearcher#getMaxClauseCount()}
    ///     clauses.</exception>
    public virtual TopDocs SearchAfter(ScoreDoc after, Query query, int n, Sort sort)
    {
        return SearchAfter(after, query, n, sort, false);
    }

    /// <summary>
    /// Finds the top <code>n</code> hits for <code>query</code> where all results are after a previous
    /// result (<code>after</code>), allowing control over whether hit scores and max score should be
    /// computed.
    /// 
    /// <p>By passing the bottom result from a previous page as <code>after</code>, this method can be
    /// used for efficient 'deep-paging' across potentially large result sets. If <code>doDocScores
    /// </code> is <code>true</code> then the score of each hit will be computed and returned. If
    /// <code>doMaxScore</code> is <code>true</code> then the maximum score over all collected hits
    /// will be computed.
    /// </summary>
    /// <exception cref = "TooManyClauses">If a query would exceed {@link IndexSearcher#getMaxClauseCount()}
    ///     clauses.</exception>
    public virtual TopFieldDocs SearchAfter(ScoreDoc after, Query query, int numHits, Sort sort, bool doDocScores)
    {
        if (after != null && !(after is FieldDoc))
        {
            // TODO: if we fix type safety of TopFieldDocs we can
            // remove this
            throw new ArgumentException("after must be a FieldDoc; got " + after);
        }

        return SearchAfter((FieldDoc)(after), query, numHits, sort, doDocScores);
    }

    private TopFieldDocs SearchAfter(FieldDoc after, Query query, int numHits, Sort sort, bool doDocScores)
    {
        int limit = Math.Max(1, reader.MaxDoc());
        if (after != null && after.doc >= limit)
        {
            throw new ArgumentException("after.doc exceeds the number of documents in the reader: after.doc=" + after.doc + " limit=" + limit);
        }

        int cappedNumHits = Math.Min(numHits, limit);
        Sort rewrittenSort = sort.Rewrite(this);
        LeafSlice[] leafSlices = GetSlices();
        bool supportsConcurrency = leafSlices.Length > 1;
        CollectorManager<TopFieldCollector, TopFieldDocs> manager = new TopFieldCollectorManager(rewrittenSort, cappedNumHits, after, TOTAL_HITS_THRESHOLD, supportsConcurrency);
        TopFieldDocs topDocs = Search(query, manager);
        if (doDocScores)
        {
            TopFieldCollector.PopulateScores(topDocs.scoreDocs, this, query);
        }

        return topDocs;
    }

    /// <summary>
    /// Lower-level search API. Search all leaves using the given {@link CollectorManager}. In contrast
    /// to {@link #search(Query, Collector)}, this method will use the searcher's {@link Executor} in
    /// order to parallelize execution of the collection on the configured {@link #getSlices()}.
    /// </summary>
    /// <remarks>
    /// @seeCollectorManager
    /// @lucene.experimental
    /// </remarks>
    public virtual T Search<C, T>(Query query, CollectorManager<C, T> collectorManager)
        where C : Collector
    {
        C firstCollector = collectorManager.NewCollector();
        query = Rewrite(query, firstCollector.ScoreMode().NeedsScores());
        Weight weight = CreateWeight(query, firstCollector.ScoreMode(), 1);
        return Search(weight, collectorManager, firstCollector);
    }

    private T Search<C, T>(Weight weight, CollectorManager<C, T> collectorManager, C firstCollector)
        where C : Collector
    {
        LeafSlice[] leafSlices = GetSlices();
        if (leafSlices.Length == 0)
        {
            // there are no segments, nothing to offload to the executor, but we do need to call reduce to
            // create some kind of empty result
            if (!(leafContexts.IsEmpty()))
                Debug.Fail("leafContexts.IsEmpty()");
            return collectorManager.Reduce(Collections.SingletonList(firstCollector));
        }
        else
        {
            IList<C> collectors = new List(leafSlices.Length);
            collectors.Add(firstCollector);
            ScoreMode scoreMode = firstCollector.ScoreMode();
            for (int i = 1; i < leafSlices.Length; ++i)
            {
                C collector = collectorManager.NewCollector();
                collectors.Add(collector);
                if (scoreMode != collector.ScoreMode())
                {
                    throw new InvalidOperationException("CollectorManager does not always produce collectors with the same score mode");
                }
            }

            IList<Callable<C>> listTasks = new List(leafSlices.Length);
            for (int i = 0; i < leafSlices.Length; ++i)
            {
                LeafReaderContextPartition[] leaves = leafSlices[i].partitions;
                C collector = collectors[i];
                listTasks.Add((() =>
                {
                    Search(leaves, weight, collector);
                    return collector;
                }));
            }

            IList<C> results = taskExecutor.InvokeAll(listTasks);
            return collectorManager.Reduce(results);
        }
    }

    /// <summary>
    /// Lower-level search API.
    /// 
    /// <p>{@link #searchLeaf(LeafReaderContext, int, int, Weight, Collector)} is called for every leaf
    /// partition. <br>
    /// 
    /// <p>NOTE: this method executes the searches on all given leaf partitions exclusively. To search
    /// across all the searchers leaves use {@link #leafContexts}.
    /// </summary>
    /// <param name = "partitions">the leaf partitions to execute the searches on</param>
    /// <param name = "weight">to match documents</param>
    /// <param name = "collector">to receive hits</param>
    /// <exception cref = "TooManyClauses">If a query would exceed {@link IndexSearcher#getMaxClauseCount()}
    ///     clauses.</exception>
    protected virtual void Search(LeafReaderContextPartition[] partitions, Weight weight, Collector collector)
    {
        collector.SetWeight(weight);
        foreach (LeafReaderContextPartition partition in partitions)
        {
            // search each subreader partition
            SearchLeaf(partition.ctx, partition.minDocId, partition.maxDocId, weight, collector);
        }
    }

    /// <summary>
    /// Lower-level search API
    /// 
    /// <p>{@link LeafCollector#collect(int)} is called for every document. <br>
    /// </summary>
    /// <param name = "ctx">the leaf to execute the search against</param>
    /// <param name = "minDocId">the lower bound of the doc id range to search</param>
    /// <param name = "maxDocId">the upper bound of the doc id range to search</param>
    /// <param name = "weight">to match document</param>
    /// <param name = "collector">to receive hits</param>
    /// <exception cref = "TooManyClauses">If a query would exceed {@link IndexSearcher#getMaxClauseCount()}
    ///     clauses.</exception>
    protected virtual void SearchLeaf(LeafReaderContext ctx, int minDocId, int maxDocId, Weight weight, Collector collector)
    {
        LeafCollector leafCollector;
        try
        {
            leafCollector = collector.GetLeafCollector(ctx);
        }
        catch (CollectionTerminatedException e)
        {
            // there is no doc of interest in this reader context
            // continue with the following leaf
            return;
        }

        ScorerSupplier scorerSupplier = weight.ScorerSupplier(ctx);
        if (scorerSupplier != null)
        {
            scorerSupplier.SetTopLevelScoringClause();
            BulkScorer scorer = scorerSupplier.BulkScorer();
            if (queryTimeout != null)
            {
                scorer = new TimeLimitingBulkScorer(scorer, queryTimeout);
            }

            try
            {
                scorer.Score(leafCollector, ctx.Reader().GetLiveDocs(), minDocId, maxDocId);
            }
            catch (CollectionTerminatedException e)
            {
            }
            catch (TimeLimitingBulkScorer.TimeExceededException e)
            {
                partialResult = true;
            }
        }

        // Note: this is called if collection ran successfully, including the above special cases of
        // CollectionTerminatedException and TimeExceededException, but no other exception.
        leafCollector.Finish();
    }

    /// <summary>
    /// Expert: called to re-write queries into primitive queries.
    /// </summary>
    /// <exception cref = "TooManyClauses">If a query would exceed {@link IndexSearcher#getMaxClauseCount()}
    ///     clauses.</exception>
    public virtual Query Rewrite(Query original)
    {
        Query query = original;
        for (Query rewrittenQuery = query.Rewrite(this); rewrittenQuery != query; rewrittenQuery = query.Rewrite(this))
        {
            query = rewrittenQuery;
        }

        query.Visit(GetNumClausesCheckVisitor());
        return query;
    }

    private Query Rewrite(Query original, bool needsScores)
    {
        if (needsScores)
        {
            return Rewrite(original);
        }
        else
        {
            // Take advantage of the few extra rewrite rules of ConstantScoreQuery.
            return Rewrite(new ConstantScoreQuery(original));
        }
    }

    /// <summary>
    /// Returns a QueryVisitor which recursively checks the total number of clauses that a query and
    /// its children cumulatively have and validates that the total number does not exceed the
    /// specified limit. Throws {@link TooManyNestedClauses} if the limit is exceeded.
    /// </summary>
    private static QueryVisitor GetNumClausesCheckVisitor()
    {
        return new AnonymousQueryVisitor();
    }

    private sealed class AnonymousQueryVisitor : QueryVisitor
    {
        internal int numClauses;
        public override QueryVisitor GetSubVisitor(BooleanClause.Occur occur, Query parent)
        {
            // Return this instance even for MUST_NOT and not an empty QueryVisitor
            return this;
        }

        public override void VisitLeaf(Query query)
        {
            if (numClauses > maxClauseCount)
            {
                throw new TooManyNestedClauses();
            }

            ++numClauses;
        }

        public override void ConsumeTerms(Query query, params Term[] terms)
        {
            if (numClauses > maxClauseCount)
            {
                throw new TooManyNestedClauses();
            }

            ++numClauses;
        }

        public override void ConsumeTermsMatching(Query query, string field, Func<ByteRunAutomaton> automaton)
        {
            if (numClauses > maxClauseCount)
            {
                throw new TooManyNestedClauses();
            }

            ++numClauses;
        }
    }

    /// <summary>
    /// Returns an Explanation that describes how <code>doc</code> scored against <code>query</code>.
    /// 
    /// <p>This is intended to be used in developing Similarity implementations, and, for good
    /// performance, should not be displayed with every hit. Computing an explanation is as expensive
    /// as executing the query over the entire index.
    /// </summary>
    public virtual Explanation Explain(Query query, int doc)
    {
        query = Rewrite(query);
        return Explain(CreateWeight(query, ScoreMode.COMPLETE, 1), doc);
    }

    /// <summary>
    /// Expert: low-level implementation method Returns an Explanation that describes how <code>doc
    /// </code> scored against <code>weight</code>.
    /// 
    /// <p>This is intended to be used in developing Similarity implementations, and, for good
    /// performance, should not be displayed with every hit. Computing an explanation is as expensive
    /// as executing the query over the entire index.
    /// 
    /// <p>Applications should call {@link IndexSearcher#explain(Query, int)}.
    /// </summary>
    /// <exception cref = "TooManyClauses">If a query would exceed {@link IndexSearcher#getMaxClauseCount()}
    ///     clauses.</exception>
    protected virtual Explanation Explain(Weight weight, int doc)
    {
        int n = ReaderUtil.SubIndex(doc, leafContexts);
        LeafReaderContext ctx = leafContexts[n];
        int deBasedDoc = doc - ctx.docBase;
        Bits liveDocs = ctx.Reader().GetLiveDocs();
        if (liveDocs != null && liveDocs[deBasedDoc] == false)
        {
            return Explanation.NoMatch("Document " + doc + " is deleted");
        }

        return weight.Explain(ctx, deBasedDoc);
    }

    /// <summary>
    /// Creates a {@link Weight} for the given query, potentially adding caching if possible and
    /// configured.
    /// </summary>
    /// <remarks>@lucene.experimental</remarks>
    public virtual Weight CreateWeight(Query query, ScoreMode scoreMode, float boost)
    {
        QueryCache queryCache = this.queryCache;
        Weight weight = query.CreateWeight(this, scoreMode, boost);
        if (scoreMode.NeedsScores() == false && queryCache != null)
        {
            weight = queryCache.DoCache(weight, queryCachingPolicy);
        }

        return weight;
    }

    /// <summary>
    /// Returns this searcher's top-level {@link IndexReaderContext}.
    /// </summary>
    /// <remarks>@seeIndexReader#getContext()</remarks>
     /* sugar for #getReader().getTopReaderContext() */
    public virtual IndexReaderContext GetTopReaderContext()
    {
        return readerContext;
    }

    /// <summary>
    /// A class holding a subset of the {@link IndexSearcher}s leaf contexts to be executed within a
    /// single thread. A leaf slice holds references to one or more {@link LeafReaderContextPartition}
    /// instances. Each partition targets a specific doc id range of a {@link LeafReaderContext}.
    /// </summary>
    /// <remarks>@lucene.experimental</remarks>
    public class LeafSlice
    {
        /// <summary>
        /// The leaves that make up this slice.
        /// </summary>
        /// <remarks>@lucene.experimental</remarks>
        public readonly LeafReaderContextPartition[] partitions;
        private readonly int maxDocs;
        public LeafSlice(IList<LeafReaderContextPartition> leafReaderContextPartitions)
        {
            IComparer<LeafReaderContextPartition> docBaseComparator = Comparator.ComparingInt(((l) => l.ctx.docBase));
            IComparer<LeafReaderContextPartition> minDocIdComparator = Comparator.ComparingInt(((l) => l.minDocId));
            leafReaderContextPartitions.Sort(docBaseComparator.ThenComparing(minDocIdComparator));
            this.partitions = leafReaderContextPartitions.ToArray(new LeafReaderContextPartition[0]);
            this.maxDocs = DummyArrays.Stream(partitions).Map(((leafPartition) => leafPartition.maxDocs)).Reduce(@int.Sum()).Get();
        }

        /// <summary>
        /// Returns the total number of docs that a slice targets, by summing the number of docs that
        /// each of its leaf context partitions targets.
        /// </summary>
        public virtual int GetMaxDocs()
        {
            return maxDocs;
        }
    }

    /// <summary>
    /// Holds information about a specific leaf context and the corresponding range of doc ids to
    /// search within. Used to optionally search across partitions of the same segment concurrently.
    /// 
    /// <p>A partition instance can be created via {@link #createForEntireSegment(LeafReaderContext)},
    /// in which case it will target the entire provided {@link LeafReaderContext}. A true partition of
    /// a segment can be created via {@link #createFromAndTo(LeafReaderContext, int, int)} providing
    /// the minimum doc id (including) to search as well as the max doc id (excluding).
    /// </summary>
    /// <remarks>@lucene.experimental</remarks>
    public sealed class LeafReaderContextPartition
    {
        public readonly int minDocId;
        public readonly int maxDocId;
        public readonly LeafReaderContext ctx;
        // we keep track of maxDocs separately because we use NO_MORE_DOCS as upper bound when targeting
        // the entire segment. We use this only in tests.
        private readonly int maxDocs;
        private LeafReaderContextPartition(LeafReaderContext leafReaderContext, int minDocId, int maxDocId, int maxDocs)
        {
            if (minDocId >= maxDocId)
            {
                throw new ArgumentException("minDocId is greater than or equal to maxDocId: [" + minDocId + "] > [" + maxDocId + "]");
            }

            if (minDocId < 0)
            {
                throw new ArgumentException("minDocId is lower than 0: [" + minDocId + "]");
            }

            if (minDocId >= leafReaderContext.Reader().MaxDoc())
            {
                throw new ArgumentException("minDocId is greater than than maxDoc: [" + minDocId + "] > [" + leafReaderContext.Reader().MaxDoc() + "]");
            }

            this.ctx = leafReaderContext;
            this.minDocId = minDocId;
            this.maxDocId = maxDocId;
            this.maxDocs = maxDocs;
        }

        /// <summary>
        /// Creates a partition of the provided leaf context that targets the entire segment
        /// </summary>
        public static LeafReaderContextPartition CreateForEntireSegment(LeafReaderContext ctx)
        {
            return new LeafReaderContextPartition(ctx, 0, DocIdSetIterator.NO_MORE_DOCS, ctx.Reader().MaxDoc());
        }

        /// <summary>
        /// Creates a partition of the provided leaf context that targets a subset of the entire segment,
        /// starting from and including the min doc id provided, until and not including the provided max
        /// doc id
        /// </summary>
        public static LeafReaderContextPartition CreateFromAndTo(LeafReaderContext ctx, int minDocId, int maxDocId)
        {
            if (!(maxDocId != DocIdSetIterator.NO_MORE_DOCS))
                Debug.Fail("maxDocId!=DocIdSetIterator.NO_MORE_DOCS");
            return new LeafReaderContextPartition(ctx, minDocId, maxDocId, maxDocId - minDocId);
        }
    }

    public override string ToString()
    {
        return "IndexSearcher(" + reader + "; taskExecutor=" + taskExecutor + ")";
    }

    /// <summary>
    /// Returns {@link TermStatistics} for a term.
    /// 
    /// <p>This can be overridden for example, to return a term's statistics across a distributed
    /// collection.
    /// </summary>
    /// <param name = "docFreq">The document frequency of the term. It must be greater or equal to 1.</param>
    /// <param name = "totalTermFreq">The total term frequency.</param>
    /// <returns>A {@link TermStatistics} (never null).</returns>
    /// <remarks>@lucene.experimental</remarks>
    public virtual TermStatistics TermStatistics(Term term, int docFreq, long totalTermFreq)
    {
        // This constructor will throw an exception if docFreq <= 0.
        return new TermStatistics(term.Bytes(), docFreq, totalTermFreq);
    }

    /// <summary>
    /// Returns {@link CollectionStatistics} for a field, or {@code null} if the field does not exist
    /// (has no indexed terms)
    /// 
    /// <p>This can be overridden for example, to return a field's statistics across a distributed
    /// collection.
    /// </summary>
    /// <remarks>@lucene.experimental</remarks>
    public virtual CollectionStatistics CollectionStatistics(string field)
    {
        if (!(field != null))
            Debug.Fail("field!=null");
        long docCount = 0;
        long sumTotalTermFreq = 0;
        long sumDocFreq = 0;
        foreach (LeafReaderContext leaf in reader.Leaves())
        {
            Terms terms = Terms.GetTerms(leaf.Reader(), field);
            docCount += terms.GetDocCount();
            sumTotalTermFreq += terms.GetSumTotalTermFreq();
            sumDocFreq += terms.GetSumDocFreq();
        }

        if (docCount == 0)
        {
            return null;
        }

        return new CollectionStatistics(field, reader.MaxDoc(), docCount, sumTotalTermFreq, sumDocFreq);
    }

    /// <summary>
    /// Returns the {@link TaskExecutor} that this searcher relies on to execute concurrent operations
    /// </summary>
    /// <returns>the task executor</returns>
    public virtual TaskExecutor GetTaskExecutor()
    {
        return taskExecutor;
    }

    /// <summary>
    /// Thrown when an attempt is made to add more than {@link #getMaxClauseCount()} clauses. This
    /// typically happens if a PrefixQuery, FuzzyQuery, WildcardQuery, or TermRangeQuery is expanded to
    /// many terms during search.
    /// </summary>
    public class TooManyClauses : Exception
    {
        private readonly int maxClauseCount;
        public TooManyClauses(string msg) : base(msg)
        {
            this.maxClauseCount = IndexSearcher.GetMaxClauseCount();
        }

        public TooManyClauses() : this("maxClauseCount is set to " + IndexSearcher.GetMaxClauseCount())
        {
        }

        /// <summary>
        /// The value of {@link IndexSearcher#getMaxClauseCount()} when this Exception was created
        /// </summary>
        public virtual int GetMaxClauseCount()
        {
            return maxClauseCount;
        }
    }

    /// <summary>
    /// Thrown when a client attempts to execute a Query that has more than {@link
    /// #getMaxClauseCount()} total clauses cumulatively in all of its children.
    /// </summary>
    /// <remarks>@see#rewrite</remarks>
    public class TooManyNestedClauses : TooManyClauses
    {
        public TooManyNestedClauses() : base("Query contains too many nested clauses; maxClauseCount is set to " + IndexSearcher.GetMaxClauseCount())
        {
        }
    }

    /// <summary>
    /// Supplier for {@link LeafSlice} slices which computes and caches the value on first invocation
    /// and returns cached value on subsequent invocation. If the passed in provider for slice
    /// computation throws exception then same will be passed to the caller of this supplier on each
    /// invocation. If the provider returns null then {@link NullPointerException} will be thrown to
    /// the caller.
    /// 
    /// <p>NOTE: To provide thread safe caching mechanism this class is implementing the (subtle) <a 
    ///href="https://shipilev.net/blog/2014/safe-public-construction/">double-checked locking
    /// idiom</a>
    /// </summary>
    private class CachingLeafSlicesSupplier : Func<LeafSlice[]>
    {
        private volatile LeafSlice[] leafSlices;
        private readonly Func<IList<LeafReaderContext>, LeafSlice[]> sliceProvider;
        private readonly IList<LeafReaderContext> leaves;
        private CachingLeafSlicesSupplier(Func<IList<LeafReaderContext>, LeafSlice[]> provider, IList<LeafReaderContext> leaves)
        {
            this.sliceProvider = Objects.RequireNonNull(provider, "leaf slice provider cannot be null");
            this.leaves = Objects.RequireNonNull(leaves, "list of LeafReaderContext cannot be null");
        }

        public virtual LeafSlice[] Get()
        {
            if (leafSlices == null)
            {
                lock (this)
                {
                    if (leafSlices == null)
                    {
                        leafSlices = Objects.RequireNonNull(sliceProvider.Apply(leaves), "slices computed by the provider is null");
                        /*
                         * Enforce that there aren't multiple leaf partitions within the same leaf slice pointing to the
                         * same leaf context. It is a requirement that {@link Collector#getLeafCollector(LeafReaderContext)}
                         * gets called once per leaf context. Also, it does not make sense to partition a segment to then search
                         * those partitions as part of the same slice, because the goal of partitioning is parallel searching
                         * which happens at the slice level.
                         */
                        foreach (LeafSlice leafSlice in leafSlices)
                        {
                            HashSet<LeafReaderContext> distinctLeaves = new HashSet();
                            foreach (LeafReaderContextPartition leafPartition in leafSlice.partitions)
                            {
                                distinctLeaves.Add(leafPartition.ctx);
                            }

                            if (leafSlice.partitions.Length != distinctLeaves.Count)
                            {
                                throw new InvalidOperationException("The same slice targets multiple leaf partitions of the same leaf reader context. A physical segment should rather get partitioned to be searched concurrently from as many slices as the number of leaf partitions it is split into.");
                            }
                        }
                    }
                }
            }

            return leafSlices;
        }
    }
}