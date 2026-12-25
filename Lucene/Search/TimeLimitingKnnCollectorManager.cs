using Lucene.Index;
using Lucene.Search.Knn;

namespace Lucene.Search;

/// <summary>
/// A <see cref="IKnnCollectorManager"/> that collects results with a timeout.
/// </summary>
public class TimeLimitingKnnCollectorManager : IKnnCollectorManager
{
    private readonly IKnnCollectorManager @delegate;
    private readonly QueryTimeout queryTimeout;
    public TimeLimitingKnnCollectorManager(IKnnCollectorManager @delegate, QueryTimeout timeout)
    {
        this.@delegate = @delegate;
        this.queryTimeout = timeout;
    }

    /// <summary>
    /// Get the configured <see cref="QueryTimeout"/> for terminating graph and exact searches.
    /// </summary>
    public virtual QueryTimeout QueryTimeout => queryTimeout;

    public virtual IKnnCollector NewCollector(int visitedLimit, KnnSearchStrategy searchStrategy, LeafReaderContext context)
    {
        IKnnCollector collector = @delegate.NewCollector(visitedLimit, searchStrategy, context);
        if (queryTimeout == null)
        {
            return collector;
        }

        return new TimeLimitingKnnCollector(this, collector);
    }

    internal class TimeLimitingKnnCollector : IKnnCollector.Decorator
    {
        public TimeLimitingKnnCollector(TimeLimitingKnnCollectorManager pclass, IKnnCollector collector) : base(collector)
        {
            this.pclass = pclass;
        }

        public override bool EarlyTerminated => this.pclass.queryTimeout() || base.EarlyTerminated;

        public override TopDocs GetTopDocs()
        {
            TopDocs docs = base.GetTopDocs();
            // Mark results as partial if timeout is met
            TotalHitsRelation relation = this.pclass.queryTimeout() ? TotalHitsRelation.GreaterThanOrEqualTo : docs.TotalHits.Relation;
            return new TopDocs(new TotalHits(docs.TotalHits.Value, relation), docs.ScoreDocs);
        }

        private readonly TimeLimitingKnnCollectorManager pclass;
    }
}
