using Lucene.Index;

namespace Lucene.Search.Knn;

/// <summary>
/// KnnCollectorManager responsible for creating <see cref="Lucene.Search.IKnnCollector"/> instances. Useful to create
/// <see cref="Lucene.Search.IKnnCollector"/> instances that share global state across leaves, such a global queue of
/// results collected so far.
/// </summary>
public interface IKnnCollectorManager
{
    /// <summary>
    /// Return a new <see cref="Lucene.Search.IKnnCollector"/> instance.
    /// </summary>
    /// <param name="visitedLimit">the maximum number of nodes that the search is allowed to visit</param>
    /// <param name="searchStrategy">the optional search strategy configuration</param>
    /// <param name="context">the leaf reader context</param>
    IKnnCollector NewCollector(int visitedLimit, KnnSearchStrategy searchStrategy, LeafReaderContext context);
    /// <summary>
    /// Return a new <see cref="Lucene.Search.IKnnCollector"/> instance, generally with a specific k value, scaled per leaf
    /// statistics
    /// </summary>
    /// <param name="visitedLimit">the maximum number of nodes that the search is allowed to visit</param>
    /// <param name="searchStrategy">the optional search strategy configuration</param>
    /// <param name="context">the leaf reader context</param>
    /// <param name="k">the number of neighbors to collect, this is the expected number of results</param>
    /// <returns>a new KnnCollector instance</returns>
    /// <exception cref="IOException">if there is an error creating the collector</exception>
    IKnnCollector NewOptimisticCollector(int visitedLimit, KnnSearchStrategy searchStrategy, LeafReaderContext context, int k)
    {
        return null;
    }

    bool IsOptimistic()
    {
        return false;
    }

    static IKnnCollectorManager Create(Func<int, KnnSearchStrategy, LeafReaderContext, IKnnCollector> deleg)
    {
        return new AnonymousKnnCollectorManager(deleg);
    }

    class AnonymousKnnCollectorManager : IKnnCollectorManager
    {
        private Func<int, KnnSearchStrategy, LeafReaderContext, IKnnCollector> deleg;

        public AnonymousKnnCollectorManager(Func<int, KnnSearchStrategy, LeafReaderContext, IKnnCollector> deleg)
        {
            this.deleg = deleg;
        }

        public IKnnCollector NewCollector(int visitedLimit, KnnSearchStrategy searchStrategy, LeafReaderContext context)
        {
            return deleg(visitedLimit, searchStrategy, context);
        }
    }
}
