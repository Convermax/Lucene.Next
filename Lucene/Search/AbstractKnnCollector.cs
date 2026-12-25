using Lucene.Search.Knn;

namespace Lucene.Search;

/// <summary>
/// AbstractKnnCollector is the default implementation for a knn collector used for gathering kNN
/// results and providing topDocs from the gathered neighbors
/// </summary>
public abstract class AbstractKnnCollector : IKnnCollector
{
    protected long visitedCount;
    private readonly long visitLimit;
    private readonly KnnSearchStrategy searchStrategy;
    private readonly int k;
    protected AbstractKnnCollector(int k, long visitLimit, KnnSearchStrategy searchStrategy)
    {
        this.k = k;
        this.searchStrategy = searchStrategy;
        this.visitLimit = visitLimit;
    }

    protected AbstractKnnCollector(int k, long visitLimit) : this(k, visitLimit, null)
    {
    }

    public bool EarlyTerminated()
    {
        return visitedCount >= visitLimit;
    }

    public void IncVisitedCount(int count)
    {
        if (Asserts.Enabled && !(count >= 0))
            throw new InvalidOperationException("count>=0");
        this.visitedCount += count;
    }

    public long VisitedCount()
    {
        return visitedCount;
    }

    public long VisitLimit()
    {
        return visitLimit;
    }

    public int K()
    {
        return k;
    }

    public abstract bool Collect(int docId, float similarity);
    public abstract int NumCollected();
    public abstract float MinCompetitiveSimilarity();
    public abstract TopDocs TopDocs();
    public virtual KnnSearchStrategy GetSearchStrategy()
    {
        return searchStrategy;
    }
}
