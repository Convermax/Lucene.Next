using J2N;
using Lucene.Search.Knn;

namespace Lucene.Search;

public abstract class AbstractKnnCollector : KnnCollector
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
