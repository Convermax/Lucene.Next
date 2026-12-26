using Lucene.Index;
using Lucene.Search;

namespace Lucene.Facet;

/// <summary>
/// Only purpose is to punch through and return a DrillSidewaysScorer
/// </summary>

// TODO change the way DrillSidewaysScorer is used, this query does not work
// with filter caching
internal class DrillSidewaysQuery<K, R> : Query where K : ICollector
{
    internal readonly Query baseQuery;

    internal readonly IReadOnlyList<ICollectorManager<K, R>> drillSidewaysCollectorManagers;
    internal readonly IList<IList<K>> managedDrillSidewaysCollectors;

    // Finished once the search completed, as a leaf may be scored in several bulk scorer calls:
    private readonly IList<ILeafCollector> managedDrillSidewaysLeafCollectors;

    internal readonly Query[] drillDownQueries;

    internal readonly bool scoreSubDocsAtOnce;

    /// <summary>
    /// Construct a new <c>DrillSidewaysQuery</c> that will create new <see cref="FacetsCollector"/>s for
    /// each <see cref="LeafReaderContext"/> using the provided <see cref="FacetsCollectorManager"/>s.
    /// </summary>
    internal DrillSidewaysQuery(Query baseQuery, IReadOnlyList<ICollectorManager<K, R>> drillSidewaysCollectorManagers, Query[] drillDownQueries, bool scoreSubDocsAtOnce) : this(baseQuery, drillSidewaysCollectorManagers, Collections.SynchronizedList(new List<IList<K>>()), Collections.SynchronizedList(new List<ILeafCollector>()), drillDownQueries, scoreSubDocsAtOnce)
    {
        // Note that the "managed" collector lists are synchronized here since bulkScorer()
        // can be invoked concurrently and needs to remain thread-safe. We're OK with synchronizing
        // on the whole list as contention is expected to remain very low:
    }

    /// <summary>
    /// Needed for <see cref="Query.Rewrite(IndexSearcher)"/>. Ensures the same "managed" lists get used
    /// since <see cref="DrillSideways"/> accesses references to these through the original <c>DrillSidewaysQuery</c>.
    /// </summary>
    private DrillSidewaysQuery(Query baseQuery, IReadOnlyList<ICollectorManager<K, R>> drillSidewaysCollectorManagers, IList<IList<K>> managedDrillSidewaysCollectors, IList<ILeafCollector> managedDrillSidewaysLeafCollectors, Query[] drillDownQueries, bool scoreSubDocsAtOnce)
    {
        this.baseQuery = Objects.RequireNonNull(baseQuery);
        this.drillSidewaysCollectorManagers = drillSidewaysCollectorManagers;
        this.drillDownQueries = drillDownQueries;
        this.scoreSubDocsAtOnce = scoreSubDocsAtOnce;
        this.managedDrillSidewaysCollectors = managedDrillSidewaysCollectors;
        this.managedDrillSidewaysLeafCollectors = managedDrillSidewaysLeafCollectors;
    }

    /// <summary>
    /// Calls <see cref="ILeafCollector.Finish()"/> on the leaf collectors of the drill sideways collectors.
    /// Must be called once the search completed. IndexSearcher only finishes the leaf collectors of
    /// the main collector.
    /// </summary>
    internal virtual void FinishDrillSidewaysLeafCollectors()
    {
        foreach (ILeafCollector leafCollector in managedDrillSidewaysLeafCollectors)
        {
            leafCollector.Finish();
        }
    }

    public override string ToString(string field)
    {
        return "DrillSidewaysQuery";
    }

    public override Query Rewrite(IndexSearcher indexSearcher)
    {
        Query newQuery = baseQuery;
        while (true)
        {
            Query rewrittenQuery = newQuery.Rewrite(indexSearcher);
            if (rewrittenQuery == newQuery)
            {
                break;
            }

            newQuery = rewrittenQuery;
        }

        if (newQuery == baseQuery)
        {
            return base.Rewrite(indexSearcher);
        }
        else
        {
            return new DrillSidewaysQuery<K, R>(newQuery, drillSidewaysCollectorManagers, managedDrillSidewaysCollectors, managedDrillSidewaysLeafCollectors, drillDownQueries, scoreSubDocsAtOnce);
        }
    }

    public override void Visit(QueryVisitor visitor)
    {
        visitor.VisitLeaf(this);
    }

    public override Weight CreateWeight(IndexSearcher searcher, ScoreMode scoreMode, float boost)
    {
        Weight baseWeight = baseQuery.CreateWeight(searcher, scoreMode, boost);
        Weight[] drillDowns = new Weight[drillDownQueries.Length];
        for (int dim = 0; dim < drillDownQueries.Length; dim++)
        {
            drillDowns[dim] = searcher.CreateWeight(searcher.Rewrite(drillDownQueries[dim]), ScoreMode.CompleteNoScores, 1);
        }

        return new AnonymousWeight(this, baseWeight, drillDowns, scoreMode);
    }

    private sealed class AnonymousWeight(DrillSidewaysQuery<K, R> pclass, Weight baseWeight, Weight[] drillDowns, ScoreMode scoreMode) : Weight(pclass)
    {
        public override Explanation Explain(LeafReaderContext context, int doc)
        {
            return baseWeight.Explain(context, doc);
        }

        public override ScorerSupplier GetScorerSupplier(LeafReaderContext context)
        {
            ScorerSupplier baseScorerSupplier = baseWeight.GetScorerSupplier(context);

            int drillDownCount = drillDowns.Length;

            IList<K> sidewaysCollectors = new List<K>(drillDownCount);
            pclass.managedDrillSidewaysCollectors.Add(sidewaysCollectors);

            DrillSidewaysScorer.DocsAndCost[] dims = new DrillSidewaysScorer.DocsAndCost[drillDownCount];

            int nullCount = 0;
            for (int dim = 0; dim < dims.Length; dim++)
            {
                Scorer scorer = drillDowns[dim].GetScorer(context);
                if (scorer == null)
                {
                    nullCount++;
                    scorer = new ConstantScoreScorer(0F, scoreMode, DocIdSetIterator.Empty());
                }

                K sidewaysCollector = pclass.drillSidewaysCollectorManagers[dim].NewCollector();
                sidewaysCollectors.Add(dim, sidewaysCollector);

                ILeafCollector sidewaysLeafCollector = sidewaysCollector.GetLeafCollector(context);
                pclass.managedDrillSidewaysLeafCollectors.Add(sidewaysLeafCollector);
                dims[dim] = new DrillSidewaysScorer.DocsAndCost(scorer, sidewaysLeafCollector);
            }

            // If baseScorer is null or the dim nullCount > 1, then we have nothing to score:
            if (baseScorerSupplier == null || nullCount > 1)
            {
                return null;
            }

            // Sort drill-downs by most restrictive first:
            Arrays.Sort(dims, Comparer<DrillSidewaysScorer.DocsAndCost>.Create((a, b) => a.approximation.Cost.CompareTo(b.approximation.Cost)));

            return new AnonymousScorerSupplier(context, baseScorerSupplier, dims, pclass);
        }

        private sealed class AnonymousScorerSupplier(LeafReaderContext context, ScorerSupplier baseScorerSupplier, DrillSidewaysScorer.DocsAndCost[] dims, DrillSidewaysQuery<K, R> pclass) : ScorerSupplier
        {
            public override Scorer Get(long leadCost)
            {
                // We can only run as a top scorer:
                throw new NotSupportedException();
            }

            public override BulkScorer GetBulkScorer()
            {
                return new DrillSidewaysScorer(context, baseScorerSupplier.Get(long.MaxValue), dims, pclass.scoreSubDocsAtOnce);
            }

            public override long Cost
            {
                get
                {
                    throw new NotSupportedException();
                }
            }
        }

        public override bool IsCacheable(LeafReaderContext ctx)
        {
            // We can never cache DSQ instances. It's critical that the BulkScorer produced by this
            // Weight runs through the "normal" execution path so that it has access to an
            // "acceptDocs" instance that accurately reflects deleted docs. During caching,
            // "acceptDocs" is null so that caching over-matches (since the final BulkScorer would
            // account for deleted docs). The problem is that this BulkScorer has a side-effect of
            // populating the "sideways" FacetsCollectors, so it will use deleted docs in its
            // sideways counting if caching kicks in. See LUCENE-10060:
            return false;
        }
    }

    // TODO: these should do "deeper" equals/hash on the 2-D drillDownTerms array
    public override int GetHashCode()
    {
        int prime = 31;
        int result = ClassHash;
        result = prime * result + Objects.GetHashCode(baseQuery);
        result = prime * result + Arrays.GetHashCode(drillDownQueries);
        int managersHash = 0;
        if (drillSidewaysCollectorManagers != null)
        {
            managersHash = 1;
            foreach (ICollectorManager<K, R> manager in drillSidewaysCollectorManagers)
            {
                managersHash = 31 * managersHash + Objects.GetHashCode(manager);
            }
        }

        result = prime * result + managersHash;
        return result;
    }

    public override bool Equals(Query other)
    {
        return SameClassAs(other) && EqualsTo((DrillSidewaysQuery<K, R>)other);
    }

    private bool EqualsTo(DrillSidewaysQuery<K, R> other)
    {
        bool managersEqual = drillSidewaysCollectorManagers == other.drillSidewaysCollectorManagers
            || (drillSidewaysCollectorManagers != null && other.drillSidewaysCollectorManagers != null && drillSidewaysCollectorManagers.SequenceEqual(other.drillSidewaysCollectorManagers));
        return Objects.Equals(baseQuery, other.baseQuery) && drillDownQueries.SequenceEqual(other.drillDownQueries) && managersEqual;
    }
}
