using Lucene.Index;
using Lucene.Search.Similarities;
using Lucene.Util;
using Lucene.Util.Automaton;

namespace Lucene.Search;

/// <summary>
/// <para>
/// Implements search over a single IndexReader.
/// </para>
/// <para>
/// Applications usually need only call the inherited <c>Search(Query, int)</c> method. For
/// performance reasons, if your index is unchanging, you should share a single IndexSearcher
/// instance across multiple searches instead of creating a new one per-search. If your index has
/// changed and you wish to see the changes reflected in searching, you should use <c>DirectoryReader.OpenIfChanged(DirectoryReader)</c> to obtain a new reader and then create a new
/// IndexSearcher from that. Also, for low-latency turnaround it's best to use a near-real-time
/// reader (<c>DirectoryReader.Open(IndexWriter)</c>). Once you have a new <see cref="IndexReader"/>, it's
/// relatively cheap to create a new IndexSearcher from it.
/// </para>
/// <para>
/// <b>NOTE</b>: The <c>Search</c> and <c>SearchAfter</c> methods are configured to only count
/// top hits accurately up to <c>1,000</c> and may return a <see cref="Lucene.Search.TotalHitsRelation">lower bound</see>
/// of the hit count if the hit count is greater than or equal to <c>1,000</c>. On queries that
/// match lots of documents, counting the number of hits may take much longer than computing the top
/// hits so this trade-off allows to get some minimal information about the hit count without slowing
/// down search too much. The <c>TopDocs.ScoreDocs</c> array is always accurate however. If this
/// behavior doesn't suit your needs, you should create collectorManagers manually with either <see cref="TopScoreDocCollectorManager"/> or <see cref="TopFieldCollectorManager"/> and call <c>Search(Query, CollectorManager)</c>.
/// </para>
/// <para>
/// <b>NOTE</b>: <c><see cref="IndexSearcher"/></c> instances are completely thread safe, meaning multiple threads can call any
/// of its methods, concurrently. If your application requires external synchronization, you should
/// <b>not</b> synchronize on the <c>IndexSearcher</c> instance; use your own (non-Lucene)
/// objects instead.
/// </para>
/// </summary>
public class IndexSearcher
{
    internal static int maxClauseCount = 1024;
    // Caching is disabled by default.
    private static IQueryCache DEFAULT_QUERY_CACHE = null;
    private static IQueryCachingPolicy DEFAULT_CACHING_POLICY = new UsageTrackingQueryCachingPolicy();
    private QueryTimeout queryTimeout = null;
    // partialResult may be set on one of the threads of the executor. It may be correct to not make
    // this variable volatile since joining these threads should ensure a happens-before relationship
    // that guarantees that writes become visible on the main thread, but making the variable volatile
    // shouldn't hurt either.
    private volatile bool partialResult = false;
    /// <summary>
    /// By default, we count hits accurately up to 1000. This makes sure that we don't spend most time
    /// on computing hit counts
    /// </summary>
    private static readonly int TOTAL_HITS_THRESHOLD = 1000;
    /// <summary>
    /// Thresholds for index slice allocation logic. To change the default, extend <c>IndexSearcher</c> and use custom values
    /// </summary>
    private static readonly int MAX_DOCS_PER_SLICE = 250000;
    private static readonly int MAX_SEGMENTS_PER_SLICE = 5;
    // package private for testing!
    internal readonly IndexReader reader;
    // NOTE: these members might change in incompatible ways
    // in the next release
    protected readonly IndexReaderContext readerContext;
    protected internal readonly IList<LeafReaderContext> leafContexts;
    private volatile LeafSlice[] leafSlices;
    // Used internally for load balancing threads executing for the query
    private readonly TaskExecutor taskExecutor;
    // the default Similarity
    private static readonly Similarity defaultSimilarity = new BM25Similarity();
    private IQueryCache queryCache = DEFAULT_QUERY_CACHE;
    private IQueryCachingPolicy queryCachingPolicy = DEFAULT_CACHING_POLICY;
    /// <summary>
    /// Expert: returns a default Similarity instance. In general, this method is only called to
    /// initialize searchers and writers. User code and query implementations should respect <see cref="Lucene.Search.IndexSearcher.GetSimilarity()"/>.
    /// </summary>
    /// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
    public static Similarity GetDefaultSimilarity()
    {
        return defaultSimilarity;
    }

    /// <summary>
    /// Expert: returns leaf contexts associated with this searcher. This is an internal method exposed
    /// for tests only.
    /// </summary>
    /// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
    public virtual IList<LeafReaderContext> GetLeafContexts()
    {
        return leafContexts;
    }

    /// <summary>
    /// Expert: Get the default <see cref="IQueryCache"/> or <c>null</c> if the cache is disabled.
    /// </summary>
    /// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
    public static IQueryCache GetDefaultQueryCache()
    {
        return DEFAULT_QUERY_CACHE;
    }

    /// <summary>
    /// Expert: set the default <see cref="IQueryCache"/> instance.
    /// </summary>
    /// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
    public static void SetDefaultQueryCache(IQueryCache defaultQueryCache)
    {
        DEFAULT_QUERY_CACHE = defaultQueryCache;
    }

    /// <summary>
    /// Expert: Get the default <see cref="IQueryCachingPolicy"/>.
    /// </summary>
    /// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
    public static IQueryCachingPolicy GetDefaultQueryCachingPolicy()
    {
        return DEFAULT_CACHING_POLICY;
    }

    /// <summary>
    /// Expert: set the default <see cref="IQueryCachingPolicy"/> instance.
    /// </summary>
    /// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
    public static void SetDefaultQueryCachingPolicy(IQueryCachingPolicy defaultQueryCachingPolicy)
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
    /// <see cref="Lucene.Store.NIOFSDirectory"/>, do not use the shutdownNow method of ExecutorService as this uses
    /// Thread.interrupt under-the-hood which can silently close file descriptors (see <see href="https://issues.apache.org/jira/browse/LUCENE-2239">LUCENE-2239</see>).
    /// </summary>
    /// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
    public IndexSearcher(IndexReader r, Executor executor) : this(r.GetContext(), executor)
    {
    }

    /// <summary>
    /// <para>
    /// Creates a searcher searching the provided top-level <see cref="IndexReaderContext"/>.
    /// </para>
    /// <para>
    /// Given a non-<c>null</c> <see cref="Executor"/> this method runs searches for each segment
    /// separately, using the provided Executor. NOTE: if you are using <see cref="Lucene.Store.NIOFSDirectory"/>, do not
    /// use the shutdownNow method of ExecutorService as this uses Thread.interrupt under-the-hood
    /// which can silently close file descriptors (see <see href="https://issues.apache.org/jira/browse/LUCENE-2239">LUCENE-2239</see>).
    /// </para>
    /// </summary>
    /// <remarks>
    /// <para>This API is experimental and might change in incompatible ways in the next release.</para>
    /// <para>See <c>IndexReader.GetContext()</c></para>
    /// </remarks>
    /// <seealso cref="IndexReaderContext"/>
    public IndexSearcher(IndexReaderContext context, Executor executor)
    {
        if (Asserts.Enabled && !context.isTopLevel)
            throw new InvalidOperationException("IndexSearcher's ReaderContext must be topLevel for reader " + context.Reader());
        reader = context.Reader();
        this.taskExecutor = executor == null ? new TaskExecutor(WrapperUtils.Create((Runnable r) => r())) : new TaskExecutor(executor);
        this.readerContext = context;
        leafContexts = context.Leaves();
        if (executor == null)
        {
            leafSlices = leafContexts.IsEmpty() ? new LeafSlice[0] : new LeafSlice[]
            {
                LeafSlice.EntireSegments(leafContexts)
            };
        }
    }

    /// <summary>
    /// Creates a searcher searching the provided top-level <see cref="IndexReaderContext"/>.
    /// </summary>
    /// <remarks>
    /// <para>This API is experimental and might change in incompatible ways in the next release.</para>
    /// <para>See <c>IndexReader.GetContext()</c></para>
    /// </remarks>
    /// <seealso cref="IndexReaderContext"/>
    public IndexSearcher(IndexReaderContext context) : this(context, null)
    {
    }

    /// <summary>
    /// Return the maximum number of clauses permitted, 1024 by default. Attempts to add more than the
    /// permitted number of clauses cause <see cref="TooManyClauses"/> to be thrown.
    /// </summary>
    /// <seealso cref="SetMaxClauseCount(int)"/>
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
    /// <para>
    /// Set the <see cref="IQueryCache"/> to use when scores are not needed. A value of <c>null</c> indicates
    /// that query matches should never be cached. This method should be called <b>before</b> starting
    /// using this <see cref="Lucene.Search.IndexSearcher"/>.
    /// </para>
    /// <para>
    /// NOTE: When using a query cache, queries should not be modified after they have been passed
    /// to IndexSearcher.
    /// </para>
    /// </summary>
    /// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
    /// <seealso cref="IQueryCache"/>
    public virtual void SetQueryCache(IQueryCache queryCache)
    {
        this.queryCache = queryCache;
    }

    /// <summary>
    /// Return the query cache of this <see cref="Lucene.Search.IndexSearcher"/>. This will be either the <see cref="GetDefaultQueryCache()">default query cache</see> or the query cache that was last set through
    /// <see cref="SetQueryCache(IQueryCache)"/>. A return value of <c>null</c> indicates that caching is
    /// disabled.
    /// </summary>
    /// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
    public virtual IQueryCache GetQueryCache()
    {
        return queryCache;
    }

    /// <summary>
    /// Set the <see cref="IQueryCachingPolicy"/> to use for query caching. This method should be called
    /// <b>before</b> starting using this <see cref="Lucene.Search.IndexSearcher"/>.
    /// </summary>
    /// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
    /// <seealso cref="IQueryCachingPolicy"/>
    public virtual void SetQueryCachingPolicy(IQueryCachingPolicy queryCachingPolicy)
    {
        this.queryCachingPolicy = Objects.RequireNonNull(queryCachingPolicy);
    }

    /// <summary>
    /// Return the query cache of this <see cref="Lucene.Search.IndexSearcher"/>. This will be either the <see cref="GetDefaultQueryCachingPolicy()">default policy</see> or the policy that was last set through <see cref="SetQueryCachingPolicy(IQueryCachingPolicy)"/>.
    /// </summary>
    /// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
    public virtual IQueryCachingPolicy GetQueryCachingPolicy()
    {
        return queryCachingPolicy;
    }

    /// <summary>
    /// <para>
    /// Expert: Creates an array of leaf slices each holding a subset of the given leaves. Each <see cref="LeafSlice"/> is executed in a single thread. By default, segments with more than
    /// MAX_DOCS_PER_SLICE will get their own thread.
    /// </para>
    /// <para>
    /// It is possible to leverage intra-segment concurrency by splitting segments into multiple
    /// partitions. Such behaviour is not enabled by default as there is still a performance penalty
    /// for queries that require segment-level computation ahead of time, such as points/range queries.
    /// This is an implementation limitation that we expect to improve in future releases, see <see href="https://github.com/apache/lucene/issues/13745">the corresponding github issue</see>.
    /// </para>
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
    /// <param name="leaves">the leaves to slice</param>
    /// <param name="maxDocsPerSlice">the maximum number of documents in a single slice</param>
    /// <param name="maxSegmentsPerSlice">the maximum number of segments in a single slice</param>
    /// <param name="allowSegmentPartitions">whether segments may be split into partitions according to the
    ///     provided maxDocsPerSlice argument. When <c>true</c>, if a segment holds more
    ///     documents than the provided max docs per slice, it is split into equal size partitions that
    ///     each gets its own slice assigned.</param>
    /// <returns>the array of slices</returns>
    public static LeafSlice[] Slices(IList<LeafReaderContext> leaves, int maxDocsPerSlice, int maxSegmentsPerSlice, bool allowSegmentPartitions)
    {
        // Make a copy so we can sort:
        IList<LeafReaderContext> sortedLeaves = new List<LeafReaderContext>(leaves);
        // Sort by maxDoc, descending:
        sortedLeaves.Sort(Collections.ReverseOrder(Comparator.ComparingInt((LeafReaderContext l) => l.Reader().MaxDoc())));
        if (allowSegmentPartitions)
        {
            return SlicesWithSegmentPartitions(maxDocsPerSlice, maxSegmentsPerSlice, sortedLeaves);
        }

        IList<IList<LeafReaderContext>> groupedLeaves = new List<IList<LeafReaderContext>>();
        long docSum = 0;
        IList<LeafReaderContext> group = null;
        foreach (LeafReaderContext ctx in sortedLeaves)
        {
            if (ctx.Reader().MaxDoc() > maxDocsPerSlice)
            {
                if (Asserts.Enabled && !(group == null))
                    throw new InvalidOperationException("group==null");
                groupedLeaves.Add(Collections.SingletonList(ctx));
            }
            else
            {
                if (group == null)
                {
                    group = new List<LeafReaderContext>();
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
            slices[upto] = LeafSlice.EntireSegments(currentLeaf);
            ++upto;
        }

        return slices;
    }

    private static LeafSlice[] SlicesWithSegmentPartitions(int maxDocsPerSlice, int maxSegmentsPerSlice, IList<LeafReaderContext> sortedLeaves)
    {
        IList<IList<LeafReaderContextPartition>> groupedLeafPartitions = new List<IList<LeafReaderContextPartition>>();
        int currentSliceNumDocs = 0;
        IList<LeafReaderContextPartition> group = null;
        foreach (LeafReaderContext ctx in sortedLeaves)
        {
            if (ctx.Reader().MaxDoc() > maxDocsPerSlice)
            {
                if (Asserts.Enabled && !(group == null))
                    throw new InvalidOperationException("group==null");
                // if the segment does not fit in a single slice, we split it into maximum 5 partitions of
                // equal size
                int numSlices = Math.Min(5, MathUtils.CeilDiv(ctx.Reader().MaxDoc(), maxDocsPerSlice));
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
                    group = new List<LeafReaderContextPartition>();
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

    /// <summary>
    /// Return the <see cref="IndexReader"/> this searches.
    /// </summary>
    public virtual IndexReader GetIndexReader()
    {
        return reader;
    }

    /// <summary>
    /// <para>
    /// Returns a <see cref="Lucene.Index.StoredFields"/> reader for the stored fields of this index.
    /// </para>
    /// <para>
    /// Sugar for <c>.getIndexReader().storedFields()</c>
    /// </para>
    /// <para>
    /// This call never returns <c>null</c>, even if no stored fields were indexed. The returned
    /// instance should only be used by a single thread.
    /// </para>
    /// <para>
    /// Example:
    /// </para>
    /// <code>
    /// TopDocs hits = searcher.search(query, 10);
    /// StoredFields storedFields = searcher.storedFields();
    /// for (ScoreDoc hit : hits.scoreDocs) {
    ///   Document doc = storedFields.document(hit.doc);
    /// }
    /// </code>
    /// </summary>
    /// <exception cref="IOException">If there is a low-level IO error</exception>
    /// <remarks>See <c>IndexReader.StoredFields()</c></remarks>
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
    /// Expert: Get the <see cref="Similarity"/> to use to compute scores. This returns the <see cref="Similarity"/> that has been set through <see cref="SetSimilarity(Similarity)"/> or the default <see cref="Similarity"/> if none has been set explicitly.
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
        // CSQ.rewrite may simplify the query -- don't need scores
        query = Rewrite(new ConstantScoreQuery(query));
        {
            // Unwrap CSQ to check for optimizations on the inner query
            Query innerQuery = query;
            if (innerQuery is ConstantScoreQuery csq)
            {
                innerQuery = csq.GetQuery();
            }

            // Check if two clause disjunction optimization applies
            if (innerQuery is BooleanQuery booleanQuery && this.reader.HasDeletions() == false && booleanQuery.IsTwoClausePureDisjunctionWithTerms())
            {
                Query[] queries = booleanQuery.RewriteTwoClauseDisjunctionWithTermsForCount(this);
                int countTerm1 = Count(queries[0]);
                int countTerm2 = Count(queries[1]);
                if (countTerm1 == 0 || countTerm2 == 0)
                {
                    return Math.Max(countTerm1, countTerm2); // Only apply optimization if the intersection is significantly smaller than the union
                }
                else if ((double)Math.Min(countTerm1, countTerm2) / Math.Max(countTerm1, countTerm2) < 0.1)
                {
                    return countTerm1 + countTerm2 - Count(queries[2]);
                }
            }
        }

        // Use the already-rewritten query directly, avoiding a redundant rewrite in search(query,
        // collector)
        var collectorManager = new TotalHitCountCollectorManager(GetSlices());
        var firstCollector = collectorManager.NewCollector();
        Weight weight = CreateWeight(query, firstCollector.ScoreMode(), 1);
        return Search(weight, collectorManager, firstCollector);
    }

    /// <summary>
    /// Returns the leaf slices used for concurrent searching. Override <see cref="Slices(IList{LeafReaderContext})"/> to
    /// customize how slices are created.
    /// </summary>
    /// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
    public LeafSlice[] GetSlices()
    {
        LeafSlice[] res = leafSlices;
        if (res == null)
        {
            res = ComputeAndCacheSlices();
        }

        return res;
    }

    private LeafSlice[] ComputeAndCacheSlices()
    {
        lock (this)
        {
            LeafSlice[] res = leafSlices;
            if (res == null)
            {
                res = Slices(leafContexts);
                /*
                 * Enforce that there aren't multiple leaf partitions within the same leaf slice pointing to the
                 * same leaf context. It is a requirement that {@link Collector#getLeafCollector(LeafReaderContext)}
                 * gets called once per leaf context. Also, it does not make sense to partition a segment to then search
                 * those partitions as part of the same slice, because the goal of partitioning is parallel searching
                 * which happens at the slice level.
                 */
                foreach (LeafSlice leafSlice in res)
                {
                    if (leafSlice.partitions.Length <= 1)
                    {
                        continue;
                    }

                    EnforceDistinctLeaves(leafSlice);
                }

                leafSlices = res;
            }

            return res;
        }
    }

    private static void EnforceDistinctLeaves(LeafSlice leafSlice)
    {
        HashSet<LeafReaderContext> distinctLeaves = new HashSet<LeafReaderContext>();
        foreach (LeafReaderContextPartition leafPartition in leafSlice.partitions)
        {
            if (distinctLeaves.Add(leafPartition.ctx) == false)
            {
                throw new InvalidOperationException("The same slice targets multiple leaf partitions of the same leaf reader context. A physical segment should rather get partitioned to be searched concurrently from as many slices as the number of leaf partitions it is split into.");
            }
        }
    }

    /// <summary>
    /// <para>
    /// Finds the top <c>n</c> hits for <c>query</c> where all results are after a previous
    /// result (<c>after</c>).
    /// </para>
    /// <para>
    /// By passing the bottom result from a previous page as <c>after</c>, this method can be
    /// used for efficient 'deep-paging' across potentially large result sets.
    /// </para>
    /// </summary>
    /// <exception cref="TooManyClauses">If a query would exceed <see cref="Lucene.Search.IndexSearcher.GetMaxClauseCount()"/>
    ///     clauses.</exception>
    public virtual TopDocs SearchAfter(ScoreDoc after, Query query, int numHits)
    {
        int limit = Math.Max(1, reader.MaxDoc());
        if (after != null && after.doc >= limit)
        {
            throw new ArgumentException("after.doc exceeds the number of documents in the reader: after.doc=" + after.doc + " limit=" + limit);
        }

        int cappedNumHits = Math.Min(numHits, limit);
        ICollectorManager<TopScoreDocCollector, TopDocs> manager = new TopScoreDocCollectorManager(cappedNumHits, after, TOTAL_HITS_THRESHOLD);
        return Search(query, manager);
    }

    /// <summary>
    /// Get the configured <see cref="QueryTimeout"/> for all searches that run through this <see cref="Lucene.Search.IndexSearcher"/>, or <c>null</c> if not set.
    /// </summary>
    public virtual QueryTimeout GetTimeout()
    {
        return this.queryTimeout;
    }

    /// <summary>
    /// Set a <see cref="QueryTimeout"/> for all searches that run through this <see cref="Lucene.Search.IndexSearcher"/>.
    /// </summary>
    public virtual void SetTimeout(QueryTimeout queryTimeout)
    {
        this.queryTimeout = queryTimeout;
    }

    /// <summary>
    /// Finds the top <c>n</c> hits for <c>query</c>.
    /// </summary>
    /// <exception cref="TooManyClauses">If a query would exceed <see cref="Lucene.Search.IndexSearcher.GetMaxClauseCount()"/>
    ///     clauses.</exception>
    public virtual TopDocs Search(Query query, int n)
    {
        return SearchAfter(null, query, n);
    }

    /// <summary>
    /// Returns true if any search hit the <see cref="SetTimeout(QueryTimeout)">timeout</see>.
    /// </summary>
    public virtual bool TimedOut()
    {
        return partialResult;
    }

    /// <summary>
    /// Search implementation with arbitrary sorting, plus control over whether hit scores and max
    /// score should be computed. Finds the top <c>n</c> hits for <c>query</c>, and sorting
    /// the hits by the criteria in <c>sort</c>. If <c>doDocScores</c> is <c>true</c>
    /// then the score of each hit will be computed and returned. If <c>doMaxScore</c> is <c>true</c> then the maximum score over all collected hits will be computed.
    /// </summary>
    /// <exception cref="TooManyClauses">If a query would exceed <see cref="Lucene.Search.IndexSearcher.GetMaxClauseCount()"/>
    ///     clauses.</exception>
    public virtual TopFieldDocs Search(Query query, int n, Sort sort, bool doDocScores)
    {
        return SearchAfter(null, query, n, sort, doDocScores);
    }

    /// <summary>
    /// Search implementation with arbitrary sorting.
    /// </summary>
    /// <param name="query">The query to search for</param>
    /// <param name="n">Return only the top n results</param>
    /// <param name="sort">The <c>lucene.search.Sort</c> object</param>
    /// <returns>The top docs, sorted according to the supplied <c>lucene.search.Sort</c>
    ///     instance</returns>
    /// <exception cref="IOException">if there is a low-level I/O error</exception>
    public virtual TopFieldDocs Search(Query query, int n, Sort sort)
    {
        return SearchAfter(null, query, n, sort, false);
    }

    /// <summary>
    /// <para>
    /// Finds the top <c>n</c> hits for <c>query</c> where all results are after a previous
    /// result (<c>after</c>).
    /// </para>
    /// <para>
    /// By passing the bottom result from a previous page as <c>after</c>, this method can be
    /// used for efficient 'deep-paging' across potentially large result sets.
    /// </para>
    /// </summary>
    /// <exception cref="TooManyClauses">If a query would exceed <see cref="Lucene.Search.IndexSearcher.GetMaxClauseCount()"/>
    ///     clauses.</exception>
    public virtual TopDocs SearchAfter(ScoreDoc after, Query query, int n, Sort sort)
    {
        return SearchAfter(after, query, n, sort, false);
    }

    /// <summary>
    /// <para>
    /// Finds the top <c>n</c> hits for <c>query</c> where all results are after a previous
    /// result (<c>after</c>), allowing control over whether hit scores and max score should be
    /// computed.
    /// </para>
    /// <para>
    /// By passing the bottom result from a previous page as <c>after</c>, this method can be
    /// used for efficient 'deep-paging' across potentially large result sets. If <c>doDocScores</c> is <c>true</c> then the score of each hit will be computed and returned. If
    /// <c>doMaxScore</c> is <c>true</c> then the maximum score over all collected hits
    /// will be computed.
    /// </para>
    /// </summary>
    /// <exception cref="TooManyClauses">If a query would exceed <see cref="Lucene.Search.IndexSearcher.GetMaxClauseCount()"/>
    ///     clauses.</exception>
    public virtual TopFieldDocs SearchAfter(ScoreDoc after, Query query, int numHits, Sort sort, bool doDocScores)
    {
        if (after != null && !(after is FieldDoc))
        {
            // TODO: if we fix type safety of TopFieldDocs we can
            // remove this
            throw new ArgumentException("after must be a FieldDoc; got " + after);
        }

        return SearchAfter((FieldDoc)after, query, numHits, sort, doDocScores);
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
        ICollectorManager<TopFieldCollector, TopFieldDocs> manager = new TopFieldCollectorManager(rewrittenSort, cappedNumHits, after, TOTAL_HITS_THRESHOLD);
        TopFieldDocs topDocs = Search(query, manager);
        if (doDocScores)
        {
            TopFieldCollector.PopulateScores(topDocs.scoreDocs, this, query);
        }

        return topDocs;
    }

    /// <summary>
    /// Lower-level search API. Search all leaves using the given <see cref="ICollectorManager{T1, T2}"/>. This method
    /// will use the searcher's <see cref="Executor"/> in order to parallelize execution of the collection on
    /// the configured <see cref="GetSlices()"/>.
    /// </summary>
    /// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
    /// <seealso cref="ICollectorManager{T1, T2}"/>
    public virtual T Search<C, T>(Query query, ICollectorManager<C, T> collectorManager)
        where C : ICollector
    {
        C firstCollector = collectorManager.NewCollector();
        query = Rewrite(query, firstCollector.ScoreMode().NeedsScores());
        Weight weight = CreateWeight(query, firstCollector.ScoreMode(), 1);
        return Search(weight, collectorManager, firstCollector);
    }

    private T Search<C, T>(Weight weight, ICollectorManager<C, T> collectorManager, C firstCollector)
        where C : ICollector
    {
        LeafSlice[] leafSlices = GetSlices();
        if (leafSlices.Length == 0)
        {
            // there are no segments, nothing to offload to the executor, but we do need to call reduce to
            // create some kind of empty result
            if (Asserts.Enabled && !leafContexts.IsEmpty())
                throw new InvalidOperationException("leafContexts.IsEmpty()");
            return collectorManager.Reduce(Collections.SingletonList(firstCollector));
        }
        else
        {
            IList<C> collectors = new List<C>(leafSlices.Length);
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

            IList<Callable<C>> listTasks = new List<Callable<C>>(leafSlices.Length);
            for (int i = 0; i < leafSlices.Length; ++i)
            {
                LeafReaderContextPartition[] leaves = leafSlices[i].partitions;
                C collector = collectors[i];
                listTasks.Add(() =>
                {
                    Search(leaves, weight, collector);
                    return collector;
                });
            }

            IList<C> results = taskExecutor.InvokeAll(listTasks);
            return collectorManager.Reduce(results);
        }
    }

    /// <summary>
    /// <para>
    /// Lower-level search API.
    /// </para>
    /// <para>
    /// <see cref="SearchLeaf(LeafReaderContext, int, int, Weight, ICollector)"/> is called for every leaf
    /// partition. <br/>
    /// </para>
    /// <para>
    /// NOTE: this method executes the searches on all given leaf partitions exclusively. To search
    /// across all the searchers leaves use <c>LeafContexts</c>.
    /// </para>
    /// </summary>
    /// <param name="partitions">the leaf partitions to execute the searches on</param>
    /// <param name="weight">to match documents</param>
    /// <param name="collector">to receive hits</param>
    /// <exception cref="TooManyClauses">If a query would exceed <see cref="Lucene.Search.IndexSearcher.GetMaxClauseCount()"/>
    ///     clauses.</exception>
    protected virtual void Search(LeafReaderContextPartition[] partitions, Weight weight, ICollector collector)
    {
        collector.SetWeight(weight);
        foreach (LeafReaderContextPartition partition in partitions)
        {
            // search each subreader partition
            SearchLeaf(partition.ctx, partition.minDocId, partition.maxDocId, weight, collector);
        }
    }

    /// <summary>
    /// <para>
    /// Lower-level search API
    /// </para>
    /// <para>
    /// <c>LeafCollector.Collect(int)</c> is called for every document. <br/>
    /// </para>
    /// </summary>
    /// <param name="ctx">the leaf to execute the search against</param>
    /// <param name="minDocId">the lower bound of the doc id range to search</param>
    /// <param name="maxDocId">the upper bound of the doc id range to search</param>
    /// <param name="weight">to match document</param>
    /// <param name="collector">to receive hits</param>
    /// <exception cref="TooManyClauses">If a query would exceed <see cref="Lucene.Search.IndexSearcher.GetMaxClauseCount()"/>
    ///     clauses.</exception>
    protected virtual void SearchLeaf(LeafReaderContext ctx, int minDocId, int maxDocId, Weight weight, ICollector collector)
    {
        ILeafCollector leafCollector;
        try
        {
            leafCollector = collector.GetLeafCollector(ctx);
        }
        catch (CollectionTerminatedException)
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
                // Optimize for the case when live docs are stored in a FixedBitSet.
                IBits acceptDocs = ScorerUtil.LikelyLiveDocs(ctx.Reader().GetLiveDocs());
                scorer.Score(leafCollector, acceptDocs, minDocId, maxDocId);
            }
            catch (CollectionTerminatedException)
            {
            }
            catch (TimeLimitingBulkScorer.TimeExceededException)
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
    /// <exception cref="TooManyClauses">If a query would exceed <see cref="Lucene.Search.IndexSearcher.GetMaxClauseCount()"/>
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
    /// specified limit. Throws <see cref="TooManyNestedClauses"/> if the limit is exceeded.
    /// </summary>
    private static QueryVisitor GetNumClausesCheckVisitor()
    {
        return new AnonymousQueryVisitor();
    }

    private sealed class AnonymousQueryVisitor : QueryVisitor
    {
        internal int numClauses;
        public override QueryVisitor GetSubVisitor(Occur occur, Query parent)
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

        public override void ConsumeTermsMatching(Query query, string field, Func<IByteRunnable> automaton)
        {
            if (numClauses > maxClauseCount)
            {
                throw new TooManyNestedClauses();
            }

            ++numClauses;
        }
    }

    /// <summary>
    /// <para>
    /// Returns an Explanation that describes how <c>doc</c> scored against <c>query</c>.
    /// </para>
    /// <para>
    /// This is intended to be used in developing Similarity implementations, and, for good
    /// performance, should not be displayed with every hit. Computing an explanation is as expensive
    /// as executing the query over the entire index.
    /// </para>
    /// </summary>
    public virtual Explanation Explain(Query query, int doc)
    {
        query = Rewrite(query);
        return Explain(CreateWeight(query, ScoreMode.COMPLETE, 1), doc);
    }

    /// <summary>
    /// <para>
    /// Expert: low-level implementation method Returns an Explanation that describes how <c>doc</c> scored against <c>weight</c>.
    /// </para>
    /// <para>
    /// This is intended to be used in developing Similarity implementations, and, for good
    /// performance, should not be displayed with every hit. Computing an explanation is as expensive
    /// as executing the query over the entire index.
    /// </para>
    /// <para>
    /// Applications should call <see cref="Lucene.Search.IndexSearcher.Explain(Query, int)"/>.
    /// </para>
    /// </summary>
    /// <exception cref="TooManyClauses">If a query would exceed <see cref="Lucene.Search.IndexSearcher.GetMaxClauseCount()"/>
    ///     clauses.</exception>
    protected virtual Explanation Explain(Weight weight, int doc)
    {
        int n = ReaderUtil.SubIndex(doc, leafContexts);
        LeafReaderContext ctx = leafContexts[n];
        int deBasedDoc = doc - ctx.docBase;
        IBits liveDocs = ctx.Reader().GetLiveDocs();
        if (liveDocs != null && liveDocs[deBasedDoc] == false)
        {
            return Explanation.NoMatch("Document " + doc + " is deleted");
        }

        return weight.Explain(ctx, deBasedDoc);
    }

    /// <summary>
    /// Creates a <see cref="Weight"/> for the given query, potentially adding caching if possible and
    /// configured. The query is assumed to have been <see cref="Rewrite(Query)"/>-en already.
    /// </summary>
    /// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
    public virtual Weight CreateWeight(Query query, ScoreMode scoreMode, float boost)
    {
        IQueryCache queryCache = this.queryCache;
        Weight weight = query.CreateWeight(this, scoreMode, boost);
        if (scoreMode.NeedsScores() == false && queryCache != null)
        {
            weight = queryCache.DoCache(weight, queryCachingPolicy);
        }

        return weight;
    }

    // Returns this searcher's top-level {@link IndexReaderContext}.
    // <remarks>@seeIndexReader#getContext()</remarks>
    /* sugar for #getReader().getTopReaderContext() */
    /// <summary>
    /// Returns this searcher's top-level <see cref="IndexReaderContext"/>.
    /// </summary>
    /// <remarks>See <c>IndexReader.GetContext()</c></remarks>
    public virtual IndexReaderContext GetTopReaderContext()
    {
        return readerContext;
    }

    /// <summary>
    /// A class holding a subset of the <see cref="Lucene.Search.IndexSearcher"/>s leaf contexts to be executed within a
    /// single thread. A leaf slice holds references to one or more <see cref="LeafReaderContextPartition"/>
    /// instances. Each partition targets a specific doc id range of a <see cref="LeafReaderContext"/>.
    /// </summary>
    /// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
    public class LeafSlice
    {
        private static readonly IComparer<LeafReaderContextPartition> COMPARATOR = Comparator.ComparingInt<LeafReaderContextPartition>((l) => l.ctx.docBase).ThenComparingInt((l) => l.minDocId);
        /// <summary>
        /// The leaves that make up this slice.
        /// </summary>
        /// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
        public readonly LeafReaderContextPartition[] partitions;
        private readonly int maxDocs;
        public LeafSlice(IList<LeafReaderContextPartition> partitions) : this(partitions.ToArray())
        {
        }

        internal static LeafSlice EntireSegments(IList<LeafReaderContext> contexts)
        {
            int count = contexts.Count;
            LeafReaderContextPartition[] parts = new LeafReaderContextPartition[count];
            for (int i = 0; i < count; i++)
            {
                parts[i] = LeafReaderContextPartition.CreateForEntireSegment(contexts[i]);
            }

            return new LeafSlice(parts);
        }

        private LeafSlice(params LeafReaderContextPartition[] leafReaderContextPartitions)
        {
            Arrays.Sort(leafReaderContextPartitions, COMPARATOR);
            this.partitions = leafReaderContextPartitions;
            int maxDocs = 0;
            foreach (LeafReaderContextPartition partition in partitions)
            {
                maxDocs += partition.maxDocs;
            }

            this.maxDocs = maxDocs;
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
    /// <para>
    /// Holds information about a specific leaf context and the corresponding range of doc ids to
    /// search within. Used to optionally search across partitions of the same segment concurrently.
    /// </para>
    /// <para>
    /// A partition instance can be created via <c>CreateForEntireSegment(LeafReaderContext)</c>,
    /// in which case it will target the entire provided <see cref="LeafReaderContext"/>. A true partition of
    /// a segment can be created via <c>CreateFromAndTo(LeafReaderContext, int, int)</c> providing
    /// the minimum doc id (including) to search as well as the max doc id (excluding).
    /// </para>
    /// </summary>
    /// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
    public sealed class LeafReaderContextPartition
    {
        public readonly int minDocId;
        public readonly int maxDocId;
        public readonly LeafReaderContext ctx;
        // we keep track of maxDocs separately because we use NO_MORE_DOCS as upper bound when targeting
        // the entire segment. We use this only in tests.
        internal readonly int maxDocs;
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
            if (Asserts.Enabled && !(maxDocId != DocIdSetIterator.NO_MORE_DOCS))
                throw new InvalidOperationException("maxDocId!=DocIdSetIterator.NO_MORE_DOCS");
            return new LeafReaderContextPartition(ctx, minDocId, maxDocId, maxDocId - minDocId);
        }
    }

    public override string ToString()
    {
        return "IndexSearcher(" + reader + "; taskExecutor=" + taskExecutor + ")";
    }

    /// <summary>
    /// <para>
    /// Returns <see cref="Lucene.Search.TermStats"/> for a term.
    /// </para>
    /// <para>
    /// This can be overridden for example, to return a term's statistics across a distributed
    /// collection.
    /// </para>
    /// </summary>
    /// <param name="docFreq">The document frequency of the term. It must be greater or equal to 1.</param>
    /// <param name="totalTermFreq">The total term frequency.</param>
    /// <returns>A <see cref="Lucene.Search.TermStats"/> (never null).</returns>
    /// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
    public virtual TermStats TermStats(Term term, int docFreq, long totalTermFreq)
    {
        // This constructor will throw an exception if docFreq <= 0.
        return new TermStats(term.Bytes(), docFreq, totalTermFreq);
    }

    /// <summary>
    /// <para>
    /// Returns <see cref="Lucene.Search.FieldStats"/> for a field, or <c>null</c> if the field does not exist (has no
    /// indexed terms)
    /// </para>
    /// <para>
    /// This can be overridden for example, to return a field's statistics across a distributed
    /// collection.
    /// </para>
    /// </summary>
    /// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
    public virtual FieldStats FieldStats(string field)
    {
        if (Asserts.Enabled && !(field != null))
            throw new InvalidOperationException("field!=null");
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

        return new FieldStats(field, reader.MaxDoc(), docCount, sumTotalTermFreq, sumDocFreq);
    }

    /// <summary>
    /// Returns the <see cref="TaskExecutor"/> that this searcher relies on to execute concurrent operations
    /// </summary>
    /// <returns>the task executor</returns>
    public virtual TaskExecutor GetTaskExecutor()
    {
        return taskExecutor;
    }

    /// <summary>
    /// Thrown when an attempt is made to add more than <see cref="GetMaxClauseCount()"/> clauses. This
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
        /// The value of <see cref="IndexSearcher.GetMaxClauseCount()"/> when this Exception was created
        /// </summary>
        public virtual int GetMaxClauseCount()
        {
            return maxClauseCount;
        }
    }

    /// <summary>
    /// Thrown when a client attempts to execute a Query that has more than <see cref="GetMaxClauseCount()"/> total clauses cumulatively in all of its children.
    /// </summary>
    /// <seealso cref="Rewrite(Query)"/>
    public class TooManyNestedClauses : TooManyClauses
    {
        public TooManyNestedClauses() : base("Query contains too many nested clauses; maxClauseCount is set to " + IndexSearcher.GetMaxClauseCount())
        {
        }
    }
}
