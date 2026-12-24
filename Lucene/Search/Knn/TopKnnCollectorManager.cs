using Lucene.Index;

namespace Lucene.Search.Knn;

/// <summary>
/// TopKnnCollectorManager responsible for creating <see cref="Lucene.Search.TopKnnCollector"/> instances.
/// </summary>
public class TopKnnCollectorManager : KnnCollectorManager
{
    // the number of docs to collect
    private readonly int k;
    public TopKnnCollectorManager(int k, IndexSearcher indexSearcher)
    {
        this.k = k;
    }

    /// <summary>
    /// Return a new <see cref="Lucene.Search.TopKnnCollector"/> instance.
    /// </summary>
    /// <param name="visitedLimit">the maximum number of nodes that the search is allowed to visit</param>
    /// <param name="context">the leaf reader context</param>
    public virtual KnnCollector NewCollector(int visitedLimit, KnnSearchStrategy searchStrategy, LeafReaderContext context)
    {
        return new TopKnnCollector(k, visitedLimit, searchStrategy);
    }

    public virtual KnnCollector NewOptimisticCollector(int visitedLimit, KnnSearchStrategy searchStrategy, LeafReaderContext context, int k)
    {
        return new TopKnnCollector(k, visitedLimit, searchStrategy);
    }

    public virtual bool IsOptimistic()
    {
        return true;
    }
}
