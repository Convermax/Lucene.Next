using Lucene.Index;
using Lucene.Search.Knn;
using Lucene.Util;

namespace Lucene.Search.Join;

/// <summary>
/// DiversifyingNearestChildrenKnnCollectorManager responsible for creating <see cref="DiversifyingNearestChildrenKnnCollector"/> instances.
/// </summary>
public class DiversifyingNearestChildrenKnnCollectorManager : IKnnCollectorManager
{
    // the number of docs to collect
    private readonly int k;
    // filter identifying the parent documents.
    private readonly IBitSetProducer parentsFilter;

    /// <summary>
    /// Constructor
    /// </summary>
    /// <param name="k">- the number of top k vectors to collect</param>
    /// <param name="parentsFilter">Filter identifying the parent documents.</param>
    public DiversifyingNearestChildrenKnnCollectorManager(int k, IBitSetProducer parentsFilter, IndexSearcher indexSearcher)
    {
        this.k = k;
        this.parentsFilter = parentsFilter;
    }

    /// <summary>
    /// Return a new <see cref="DiversifyingNearestChildrenKnnCollector"/> instance.
    /// </summary>
    /// <param name="visitedLimit">the maximum number of nodes that the search is allowed to visit</param>
    /// <param name="context">the leaf reader context</param>
    public virtual IKnnCollector NewCollector(int visitedLimit, KnnSearchStrategy searchStrategy, LeafReaderContext context)
    {
        BitSet parentBitSet = parentsFilter.GetBitSet(context);
        if (parentBitSet == null)
        {
            return null;
        }

        return new DiversifyingNearestChildrenKnnCollector(k, visitedLimit, searchStrategy, parentBitSet);
    }

    public virtual IKnnCollector NewOptimisticCollector(int visitedLimit, KnnSearchStrategy searchStrategy, LeafReaderContext context, int k)
    {
        BitSet parentBitSet = parentsFilter.GetBitSet(context);
        if (parentBitSet == null)
        {
            return null;
        }

        return new DiversifyingNearestChildrenKnnCollector(k, visitedLimit, searchStrategy, parentBitSet);
    }

    public virtual bool IsOptimistic => true;
}
