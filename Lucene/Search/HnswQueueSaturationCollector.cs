using Lucene.Search.Knn;

namespace Lucene.Search;

/// <summary>
/// A <see cref="Lucene.Search.IKnnCollector.Decorator"/> that early exits when nearest neighbor queue keeps saturating
/// beyond a 'patience' parameter. This records the rate of collection of new nearest neighbors in
/// the <c>delegate</c> KnnCollector queue, at each HNSW node candidate visit. Once it saturates for
/// a number of consecutive node visits (e.g., the patience parameter), this early terminates.
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public class HnswQueueSaturationCollector : IKnnCollector.Decorator
{
    private readonly IKnnCollector @delegate;
    private readonly double saturationThreshold;
    private readonly int patience;
    private bool patienceFinished;
    private int countSaturated;
    private int previousQueueSize;
    private int currentQueueSize;
    public HnswQueueSaturationCollector(IKnnCollector @delegate, double saturationThreshold, int patience) : base(@delegate)
    {
        this.@delegate = @delegate;
        this.previousQueueSize = 0;
        this.currentQueueSize = 0;
        this.countSaturated = 0;
        this.patienceFinished = false;
        this.saturationThreshold = saturationThreshold;
        this.patience = patience;
    }

    public override bool EarlyTerminated => @delegate.EarlyTerminated || patienceFinished;

    public override bool Collect(int docId, float similarity)
    {
        bool collect = @delegate.Collect(docId, similarity);
        if (collect)
        {
            currentQueueSize++;
        }

        return collect;
    }

    public override TopDocs GetTopDocs()
    {
        TopDocs topDocs;
        if (patienceFinished && @delegate.EarlyTerminated == false)
        {
            // this avoids re-running exact search in the filtered scenario when patience is exhausted
            TopDocs delegateDocs = @delegate.GetTopDocs();
            TotalHits totalHits = new TotalHits(delegateDocs.TotalHits.Value, TotalHitsRelation.EqualTo);
            topDocs = new TopDocs(totalHits, delegateDocs.ScoreDocs);
        }
        else
        {
            topDocs = @delegate.GetTopDocs();
        }

        return topDocs;
    }

    public virtual void NextCandidate()
    {
        double queueSaturation = (double)Math.Min(currentQueueSize, previousQueueSize) / currentQueueSize;
        previousQueueSize = currentQueueSize;
        if (queueSaturation >= saturationThreshold)
        {
            countSaturated++;
        }
        else
        {
            countSaturated = 0;
        }

        if (countSaturated > patience)
        {
            patienceFinished = true;
        }
    }

    public override KnnSearchStrategy SearchStrategy
    {
        get
        {
            KnnSearchStrategy delegateStrategy = @delegate.SearchStrategy;
            if (delegateStrategy is KnnSearchStrategy.Hnsw hnswStrategy)
            {
                return new KnnSearchStrategy.Patience(this, hnswStrategy.FilteredSearchThreshold);
            }
            else if (delegateStrategy is KnnSearchStrategy.Seeded seededStrategy)
            {
                if (seededStrategy.OriginalStrategy is KnnSearchStrategy.Hnsw orighnswStrategy)
                {
                    // rewrap the underlying HNSW strategy with patience
                    // this way we still use the seeded entry points, filter threshold,
                    // and can utilize patience thresholds
                    KnnSearchStrategy.Patience patienceStrategy = new KnnSearchStrategy.Patience(this, orighnswStrategy.FilteredSearchThreshold);
                    return new KnnSearchStrategy.Seeded(seededStrategy.EntryPoints, seededStrategy.NumberOfEntryPoints, patienceStrategy);
                }
            }

            return delegateStrategy;
        }
    }
}
