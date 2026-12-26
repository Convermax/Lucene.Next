using Lucene.Facet.SortedSet;
using Lucene.Facet.Taxonomy;
using Lucene.Search;

namespace Lucene.Facet;

/// <summary>
/// <para>
/// Computes drill down and sideways counts for the provided <see cref="DrillDownQuery"/>. Drill sideways
/// counts include alternative values/aggregates for the drill-down dimensions so that a dimension
/// does not disappear after the user drills down into it.
/// </para>
/// <para>
/// Use one of the static search methods to do the search, and then get the hits and facet results
/// from the returned <see cref="DrillSidewaysResult"/>.
/// </para>
/// <para>
/// There is both a "standard" and "concurrent" implementation for drill sideways. The concurrent
/// approach is enabled by providing an <c>ExecutorService</c> to the ctor. The concurrent
/// implementation may be a little faster but does duplicate work (which grows linearly with the
/// number of drill down dimensions specified on the provided <see cref="DrillDownQuery"/>). The duplicate
/// work may impact the overall throughput of a system. The standard approach may be a little slower
/// but avoids duplicate computations and query processing. Note that both approaches are compatible
/// with concurrent searching across segments (i.e., if using an <see cref="IndexSearcher"/> constructed
/// with an <c>Executor</c>).
/// </para>
/// <para>
/// <b>NOTE</b>: this allocates one <see cref="FacetsCollector"/> for each drill-down, plus one. If your
/// index has high number of facet labels then this will multiply your memory usage.
/// </para>
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public class DrillSideways
{
    /// <summary>
    /// <see cref="IndexSearcher"/> passed to constructor.
    /// </summary>
    protected readonly IndexSearcher searcher;

    /// <summary>
    /// <see cref="TaxonomyReader"/> passed to constructor.
    /// </summary>
    protected readonly TaxonomyReader taxoReader;

    /// <summary>
    /// <see cref="SortedSetDocValuesReaderState"/> passed to constructor; can be null.
    /// </summary>
    protected readonly SortedSetDocValuesReaderState state;

    /// <summary>
    /// <see cref="FacetsConfig"/> passed to constructor.
    /// </summary>
    protected readonly FacetsConfig config;

    /// <summary>
    /// (optional) <see cref="TaskScheduler"/> used for "concurrent" drill sideways if desired.
    /// </summary>
    private readonly TaskScheduler executor;

    /// <summary>
    /// Create a new <c>DrillSideways</c> instance.
    /// </summary>
    public DrillSideways(IndexSearcher searcher, FacetsConfig config, TaxonomyReader taxoReader) : this(searcher, config, taxoReader, null)
    {
    }

    /// <summary>
    /// Create a new <c>DrillSideways</c> instance, assuming the categories were indexed with <see cref="SortedSetDocValuesFacetField"/>.
    /// </summary>
    public DrillSideways(IndexSearcher searcher, FacetsConfig config, SortedSetDocValuesReaderState state) : this(searcher, config, null, state)
    {
    }

    /// <summary>
    /// Create a new <c>DrillSideways</c> instance, where some dimensions were indexed with <see cref="SortedSetDocValuesFacetField"/> and others were indexed with <see cref="FacetField"/>.
    /// </summary>
    public DrillSideways(IndexSearcher searcher, FacetsConfig config, TaxonomyReader taxoReader, SortedSetDocValuesReaderState state) : this(searcher, config, taxoReader, state, null)
    {
    }

    /// <summary>
    /// <para>
    /// Create a new <c>DrillSideways</c> instance, where some dimensions were indexed with <see cref="SortedSetDocValuesFacetField"/> and others were indexed with <see cref="FacetField"/>.
    /// </para>
    /// <para>
    /// Use this constructor to use the concurrent implementation
    /// </para>
    /// </summary>
    public DrillSideways(IndexSearcher searcher, FacetsConfig config, TaxonomyReader taxoReader, SortedSetDocValuesReaderState state, TaskScheduler executor)
    {
        this.searcher = searcher;
        this.config = config;
        this.taxoReader = taxoReader;
        this.state = state;
        this.executor = executor;
    }

    /// <summary>
    /// Subclass can override to customize drill down facets collector. Returning <c>null</c> is valid
    /// if no drill down facet collection is needed.
    /// </summary>
    protected virtual FacetsCollectorManager CreateDrillDownFacetsCollectorManager()
    {
        return new FacetsCollectorManager();
    }

    /// <summary>
    /// Subclass can override to customize drill sideways facets collector. This should not return
    /// <c>null</c> as we assume drill sideways is being used to collect "sideways" hits:
    /// </summary>
    protected virtual FacetsCollectorManager CreateDrillSidewaysFacetsCollectorManager()
    {
        return new FacetsCollectorManager();
    }

    /// <summary>
    /// Subclass can override to customize per-dim Facets impl.
    /// </summary>
    protected virtual Facets BuildFacetsResult(FacetsCollector drillDowns, FacetsCollector[] drillSideways, string[] drillSidewaysDims)
    {
        Facets drillDownFacets = null;
        Dictionary<string, Facets> drillSidewaysFacets = new Dictionary<string, Facets>();

        if (taxoReader != null)
        {
            if (drillDowns != null)
            {
                drillDownFacets = new FastTaxonomyFacetCounts(taxoReader, config, drillDowns);
            }

            if (drillSideways != null)
            {
                for (int i = 0; i < drillSideways.Length; i++)
                {
                    drillSidewaysFacets.Put(drillSidewaysDims[i], new FastTaxonomyFacetCounts(taxoReader, config, drillSideways[i]));
                }
            }
        }
        else
        {
            if (drillDowns != null)
            {
                drillDownFacets = new SortedSetDocValuesFacetCounts(state, drillDowns);
            }

            if (drillSideways != null)
            {
                for (int i = 0; i < drillSideways.Length; i++)
                {
                    drillSidewaysFacets.Put(drillSidewaysDims[i], new SortedSetDocValuesFacetCounts(state, drillSideways[i]));
                }
            }
        }

        if (drillSidewaysFacets.IsEmpty())
        {
            return drillDownFacets;
        }
        else
        {
            return new MultiFacets(drillSidewaysFacets, drillDownFacets);
        }
    }

    /// <summary>
    /// Search, sorting by <see cref="Sort"/>, and computing drill down and sideways counts.
    /// </summary>
    public virtual DrillSidewaysResult Search(DrillDownQuery query, Query filter, FieldDoc after, int topN, Sort sort, bool doDocScores)
    {
        if (filter != null)
        {
            query = new DrillDownQuery(config, filter, query);
        }

        if (sort != null)
        {
            int limit = searcher.IndexReader.MaxDoc;
            if (limit == 0)
            {
                limit = 1; // the collector does not allow numHits = 0
            }

            int fTopN = Math.Min(topN, limit);
            TopFieldCollectorManager collectorManager = new TopFieldCollectorManager(sort, fTopN, after, int.MaxValue);
            ConcurrentDrillSidewaysResult<TopFieldDocs> r = Search(query, collectorManager);
            TopFieldDocs topDocs = r.CollectorResult;

            if (doDocScores)
            {
                TopFieldCollector.PopulateScores(topDocs.ScoreDocs, searcher, query);
            }

            return new DrillSidewaysResult(r.Facets, r.CollectorResult, r.DrillDownFacetsCollector, r.DrillSidewaysFacetsCollector, r.DrillSidewaysDims);
        }
        else
        {
            return Search(after, query, topN);
        }
    }

    /// <summary>
    /// Search, sorting by score, and computing drill down and sideways counts.
    /// </summary>
    public virtual DrillSidewaysResult Search(DrillDownQuery query, int topN)
    {
        return Search(null, query, topN);
    }

    /// <summary>
    /// Search, sorting by score, and computing drill down and sideways counts.
    /// </summary>
    public virtual DrillSidewaysResult Search(ScoreDoc after, DrillDownQuery query, int topN)
    {
        int limit = searcher.IndexReader.MaxDoc;
        if (limit == 0)
        {
            limit = 1; // the collector does not allow numHits = 0
        }

        int fTopN = Math.Min(topN, limit);
        TopScoreDocCollectorManager collectorManager = new TopScoreDocCollectorManager(fTopN, after, int.MaxValue);
        ConcurrentDrillSidewaysResult<TopDocs> r = Search(query, collectorManager);
        return new DrillSidewaysResult(r.Facets, r.CollectorResult, r.DrillDownFacetsCollector, r.DrillSidewaysFacetsCollector, r.DrillSidewaysDims);
    }

    /// <summary>
    /// Override this and return true if your collector (e.g., <c>ToParentBlockJoinCollector</c>)
    /// expects all sub-scorers to be positioned on the document being collected. This will cause some
    /// performance loss; default is false.
    /// </summary>
    protected virtual bool ScoreSubDocsAtOnce()
    {
        return false;
    }

    /// <summary>
    /// Result of a drill sideways search, including the <see cref="Facets"/> and <see cref="TopDocs"/>. The <see cref="FacetsCollector"/>s for the drill down and drill sideways dimensions are also exposed for
    /// advanced use-cases that need access to them as an alternative to accessing the <c>Facets</c>.
    /// </summary>
    public class DrillSidewaysResult
    {
        /// <summary>
        /// Combined drill down and sideways results.
        /// </summary>
        public readonly Facets Facets;

        /// <summary>
        /// Hits.
        /// </summary>
        public readonly TopDocs Hits;

        /// <summary>
        /// FacetsCollector populated based on hits that match the full DrillDownQuery, treating all
        /// drill down dimensions as required clauses. Useful for advanced use-cases that want to compute
        /// Facets results separate from the provided Facets in this result.
        /// </summary>
        public readonly FacetsCollector DrillDownFacetsCollector;

        /// <summary>
        /// FacetsCollectors populated for each drill sideways dimension. Each collector exposes the hits
        /// that match on all DrillDownQuery dimensions, but treating their corresponding sideways
        /// dimension as optional. This array provides a FacetsCollector for each drill down dimension
        /// present in the original DrillDownQuery, and the associated dimension for each FacetsCollector
        /// can be determined using the parallel <see cref="DrillSidewaysResult.DrillSidewaysDims"/> array.
        /// Useful for advanced use-cases that want to compute Facets results separate from the provided
        /// Facets in this result.
        /// </summary>
        public readonly FacetsCollector[] DrillSidewaysFacetsCollector;

        /// <summary>
        /// Dimensions that correspond to to the <see cref="DrillSidewaysResult.DrillSidewaysFacetsCollector"/>
        /// </summary>
        public readonly string[] DrillSidewaysDims;

        /// <summary>
        /// Sole constructor.
        /// </summary>
        public DrillSidewaysResult(Facets facets, TopDocs hits, FacetsCollector drillDownFacetsCollector, FacetsCollector[] drillSidewaysFacetsCollector, string[] drillSidewaysDims)
        {
            this.Facets = facets;
            this.Hits = hits;
            this.DrillDownFacetsCollector = drillDownFacetsCollector;
            this.DrillSidewaysFacetsCollector = drillSidewaysFacetsCollector;
            this.DrillSidewaysDims = drillSidewaysDims;
        }
    }

    private sealed class CallableCollector<C, R>(IndexSearcher searcher, Query query, ICollectorManager<C, R> collectorManager) where C : ICollector
    {
        public R Call()
        {
            return searcher.Search(query, collectorManager);
        }
    }

    private DrillDownQuery GetDrillDownQuery(DrillDownQuery query, Query[] queries, string excludedDimension)
    {
        DrillDownQuery ddl = new DrillDownQuery(config, query.BaseQuery);
        query.Dims.ForEach((dim, pos) =>
        {
            if (!dim.Equals(excludedDimension))
                ddl.Add(dim, queries[pos]);
        });
        return ddl.Dims.Count == queries.Length ? null : ddl;
    }

    /// <summary>
    /// Runs a search, using an <see cref="ICollectorManager{C, T}"/> to gather and merge search results
    /// </summary>
    public virtual ConcurrentDrillSidewaysResult<R> Search<C, R>(DrillDownQuery query, ICollectorManager<C, R> hitCollectorManager) where C : ICollector
    {
        // Main query
        FacetsCollectorManager drillDownFacetsCollectorManager = CreateDrillDownFacetsCollectorManager();
        ICollectorManager<ICollector, object> mainCollectorManager;
        if (drillDownFacetsCollectorManager != null)
        {
            // Make sure we populate a facet collector corresponding to the base query if desired:
            mainCollectorManager = CollectorManagerAdapter.Adapt(new MultiCollectorManager(CollectorManagerAdapter.Adapt(drillDownFacetsCollectorManager), CollectorManagerAdapter.Adapt(hitCollectorManager)));
        }
        else
        {
            mainCollectorManager = CollectorManagerAdapter.Adapt(hitCollectorManager);
        }
        // Drill sideways dimensions
        List<ICollectorManager<FacetsCollector, FacetsCollector>> drillSidewaysCollectorManagers;
        if (query.Dims.IsEmpty() == false)
        {
            drillSidewaysCollectorManagers = new List<ICollectorManager<FacetsCollector, FacetsCollector>>(query.Dims.Count);
            for (int i = 0; i < query.Dims.Count; i++)
            {
                drillSidewaysCollectorManagers.Add(CreateDrillSidewaysFacetsCollectorManager());
            }
        }
        else
        {
            drillSidewaysCollectorManagers = null;
        }
        // Execute query
        Result<object, FacetsCollector> result;
        if (executor != null)
        {
            result = SearchConcurrently<ICollector, object, FacetsCollector, FacetsCollector>(query, mainCollectorManager, drillSidewaysCollectorManagers);
        }
        else
        {
            result = SearchSequentially<ICollector, object, FacetsCollector, FacetsCollector>(query, mainCollectorManager, drillSidewaysCollectorManagers);
        }

        // Collect results
        FacetsCollector facetsCollectorResult;
        R hitCollectorResult;
        if (drillDownFacetsCollectorManager != null)
        {
            // drill down collected using MultiCollector
            // Extract the results:
            object[] drillDownResult = (object[])result.DrillDownResult;
            facetsCollectorResult = (FacetsCollector)drillDownResult[0];
            hitCollectorResult = (R)drillDownResult[1];
        }
        else
        {
            facetsCollectorResult = null;
            hitCollectorResult = (R)result.DrillDownResult;
        }

        // Getting results for drill sideways dimensions (if any)
        string[] drillSidewaysDims;
        FacetsCollector[] drillSidewaysCollectors;
        if (query.Dims.IsEmpty() == false)
        {
            drillSidewaysDims = query.Dims.KeySet().ToArray();
            int numDims = query.Dims.Count;
            if (Asserts.Enabled && !(drillSidewaysCollectorManagers != null))
                throw new InvalidOperationException("drillSidewaysCollectorManagers!=null");
            if (Asserts.Enabled && !(drillSidewaysCollectorManagers.Count == numDims))
                throw new InvalidOperationException("drillSidewaysCollectorManagers.Count==numDims");
            drillSidewaysCollectors = new FacetsCollector[numDims];
            for (int dim = 0; dim < numDims; dim++)
            {
                drillSidewaysCollectors[dim] = result.DrillSidewaysResults[dim];
            }
        }
        else
        {
            drillSidewaysDims = null;
            drillSidewaysCollectors = null;
        }

        return new ConcurrentDrillSidewaysResult<R>(BuildFacetsResult(facetsCollectorResult, drillSidewaysCollectors, drillSidewaysDims), null, hitCollectorResult, facetsCollectorResult, drillSidewaysCollectors, drillSidewaysDims);
    }

    /// <summary>
    /// <para>
    /// Search using DrillDownQuery with custom collectors. This method can be used with any <see cref="ICollectorManager{C, T}"/>s.
    /// </para>
    /// <para>
    /// Note: Use <see cref="MultiCollectorManager"/> to collect both hits and facets for the entire query
    /// and/or for drill-sideways dimensions. You can also use it to wrap different types of <see cref="ICollectorManager{C, T}"/> for drill-sideways dimensions.
    /// </para>
    /// </summary>
    public virtual Result<T, R> Search<C, T, K, R>(DrillDownQuery query, ICollectorManager<C, T> drillDownCollectorManager, IReadOnlyList<ICollectorManager<K, R>> drillSidewaysCollectorManagers) where C : ICollector where K : ICollector
    {
        if (drillDownCollectorManager == null)
        {
            throw new ArgumentException("This search method requires client to provide drill down collector manager");
        }

        if (drillSidewaysCollectorManagers == null)
        {
            if (query.Dims.IsEmpty() == false)
            {
                throw new ArgumentException("The query requires not null drillSidewaysCollectorManagers");
            }
        }
        else if (drillSidewaysCollectorManagers.Count != query.Dims.Count)
        {
            throw new ArgumentException("drillSidewaysCollectorManagers size must be equal to number of dimensions in the query.");
        }

        if (executor != null)
        {
            return SearchConcurrently(query, drillDownCollectorManager, drillSidewaysCollectorManagers);
        }
        else
        {
            return SearchSequentially(query, drillDownCollectorManager, drillSidewaysCollectorManagers);
        }
    }

    /// <summary>
    /// <see cref="Search{C, T, K, R}(DrillDownQuery, ICollectorManager{C, T}, IReadOnlyList{ICollectorManager{K, R}})"/> result. It doesn't depend on <see cref="Facets"/> to allow users to use any type of <see cref="ICollectorManager{C, T}"/> for drill-down or
    /// drill-sideways dimension.
    /// </summary>
    /// <param name="DrillDownResult">result from drill down (main) <see cref="ICollectorManager{C, T}"/></param>
    /// <param name="DrillSidewaysResults">results from drill sideways <see cref="ICollectorManager{C, T}"/>s</param>
    public record Result<T, R>(T DrillDownResult, IList<R> DrillSidewaysResults)
    {
    }

    private Result<T, R> SearchSequentially<C, T, K, R>(DrillDownQuery query, ICollectorManager<C, T> drillDownCollectorManager, IReadOnlyList<ICollectorManager<K, R>> drillSidewaysCollectorManagers) where C : ICollector where K : ICollector
    {
        Dictionary<string, int> drillDownDims = query.Dims;

        if (drillDownDims.IsEmpty())
        {
            // There are no drill-down dims, so there is no
            // drill-sideways to compute:
            return new Result<T, R>(searcher.Search(query, drillDownCollectorManager), null);
        }

        Query baseQuery = query.BaseQuery;
        if (baseQuery == null)
        {
            // TODO: we could optimize this pure-browse case by
            // making a custom scorer instead:
            baseQuery = MatchAllDocsQuery.Instance;
        }

        Query[] drillDownQueries = query.DrillDownQueries;

        DrillSidewaysQuery<K, R> dsq = new DrillSidewaysQuery<K, R>(baseQuery, drillSidewaysCollectorManagers, drillDownQueries, ScoreSubDocsAtOnce());

        T collectorResult = searcher.Search(dsq, drillDownCollectorManager);
        dsq.FinishDrillSidewaysLeafCollectors();
        IList<R> drillSidewaysResults = new List<R>(drillDownDims.Count);
        if (Asserts.Enabled && !(drillSidewaysCollectorManagers != null))
            throw new InvalidOperationException("Case without drill sideways dimensions is handled above");
        int numSlices = dsq.managedDrillSidewaysCollectors.Count;
        for (int dim = 0; dim < drillDownDims.Count; dim++)
        {
            IList<K> collectorsForDim = new List<K>(numSlices);
            for (int slice = 0; slice < numSlices; slice++)
            {
                collectorsForDim.Add(dsq.managedDrillSidewaysCollectors[slice][dim]);
            }

            drillSidewaysResults.Add(drillSidewaysCollectorManagers[dim].Reduce(collectorsForDim));
        }

        return new Result<T, R>(collectorResult, drillSidewaysResults);
    }

    private Result<T, R> SearchConcurrently<C, T, K, R>(DrillDownQuery query, ICollectorManager<C, T> drillDownCollectorManager, IReadOnlyList<ICollectorManager<K, R>> drillSidewaysCollectorManagers) where C : ICollector where K : ICollector
    {
        Dictionary<string, int> drillDownDims = query.Dims;
        CallableCollector<C, T> drillDownCallableCollector = new CallableCollector<C, T>(searcher, query, drillDownCollectorManager);
        IList<CallableCollector<K, R>> drillSidewaysCallableCollectors = new List<CallableCollector<K, R>>(drillDownDims.Count);

        int i = 0;
        Query[] filters = query.DrillDownQueries;
        foreach (string dim in drillDownDims.Keys)
        {
            drillSidewaysCallableCollectors.Add(new CallableCollector<K, R>(searcher, GetDrillDownQuery(query, filters, dim), drillSidewaysCollectorManagers[i]));
            i++;
        }

        try
        {
            Task<T> drillDownFuture = Task.Factory.StartNew(drillDownCallableCollector.Call, CancellationToken.None, TaskCreationOptions.DenyChildAttach, executor);
            IList<Task<R>> drillSidewaysFutures = new List<Task<R>>(drillSidewaysCallableCollectors.Count);
            foreach (CallableCollector<K, R> callable in drillSidewaysCallableCollectors)
            {
                drillSidewaysFutures.Add(Task.Factory.StartNew(callable.Call, CancellationToken.None, TaskCreationOptions.DenyChildAttach, executor));
            }

            // Java's invokeAll comes back when all of them have ended. If one fails, no other may go on with the reader and the collectors of the caller.
            // WaitAny, because it does not throw
            Task.WaitAny(Task.WhenAll(drillSidewaysFutures));

            T collectorResult = drillDownFuture.GetAwaiter().GetResult();
            IList<R> drillSidewaysResults = new List<R>(drillDownDims.Count);

            for (i = 0; i < drillSidewaysFutures.Count; i++)
            {
                drillSidewaysResults.Add(drillSidewaysFutures[i].GetAwaiter().GetResult());
            }

            return new Result<T, R>(collectorResult, drillSidewaysResults);
        }
        catch (System.Threading.ThreadInterruptedException e)
        {
            throw new Lucene.Util.ThreadInterruptedException(e);
        }
    }

    /// <summary>
    /// Result of a concurrent drill sideways search, including the <see cref="Facets"/> and <see cref="TopDocs"/>.
    /// </summary>
    public class ConcurrentDrillSidewaysResult<R> : DrillSidewaysResult
    {
        /// <summary>
        /// The merged search results
        /// </summary>
        public readonly R CollectorResult;

        /// <summary>
        /// Sole constructor.
        /// </summary>
        internal ConcurrentDrillSidewaysResult(Facets facets, TopDocs hits, R collectorResult, FacetsCollector drillDownFacetsCollector, FacetsCollector[] drillSidewaysFacetsCollector, string[] drillSidewaysDims) : base(facets, hits, drillDownFacetsCollector, drillSidewaysFacetsCollector, drillSidewaysDims)
        {
            this.CollectorResult = collectorResult;
        }
    }
}
