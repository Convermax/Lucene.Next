using Lucene.Index;

namespace Lucene.Search.Knn;

/// <summary>
/// KnnCollectorManager responsible for creating <see cref="Lucene.Search.KnnCollector"/> instances. Useful to create
/// <see cref="Lucene.Search.KnnCollector"/> instances that share global state across leaves, such a global queue of
/// results collected so far.
/// </summary>
public interface KnnCollectorManager
{
    /// <summary>
    /// Return a new <see cref="Lucene.Search.KnnCollector"/> instance.
    /// </summary>
    /// <param name="visitedLimit">the maximum number of nodes that the search is allowed to visit</param>
    /// <param name="searchStrategy">the optional search strategy configuration</param>
    /// <param name="context">the leaf reader context</param>
    KnnCollector NewCollector(int visitedLimit, KnnSearchStrategy searchStrategy, LeafReaderContext context);
    /// <summary>
    /// Return a new <see cref="Lucene.Search.KnnCollector"/> instance, generally with a specific k value, scaled per leaf
    /// statistics
    /// </summary>
    /// <param name="visitedLimit">the maximum number of nodes that the search is allowed to visit</param>
    /// <param name="searchStrategy">the optional search strategy configuration</param>
    /// <param name="context">the leaf reader context</param>
    /// <param name="k">the number of neighbors to collect, this is the expected number of results</param>
    /// <returns>a new KnnCollector instance</returns>
    /// <exception cref="IOException">if there is an error creating the collector</exception>
    KnnCollector NewOptimisticCollector(int visitedLimit, KnnSearchStrategy searchStrategy, LeafReaderContext context, int k)
    {
        return null;
    }

    bool IsOptimistic()
    {
        return false;
    }

    static KnnCollectorManager Create(Func<int, KnnSearchStrategy, LeafReaderContext, KnnCollector> deleg)
    {
        return new AnonymousKnnCollectorManager(deleg);
    }

    class AnonymousKnnCollectorManager : KnnCollectorManager
    {
        private Func<int, KnnSearchStrategy, LeafReaderContext, KnnCollector> deleg;

        public AnonymousKnnCollectorManager(Func<int, KnnSearchStrategy, LeafReaderContext, KnnCollector> deleg)
        {
            this.deleg = deleg;
        }

        public KnnCollector NewCollector(int visitedLimit, KnnSearchStrategy searchStrategy, LeafReaderContext context)
        {
            return deleg(visitedLimit, searchStrategy, context);
        }
    }
}
