using Lucene.Search.Knn;
using J2N;
using J2N.IO;
using J2N.Collections;
using J2N.Numerics;
using J2N.Text;
using J2N.Threading.Atomic;
using J2N.Threading;
using System;
using System.Collections.Generic;
using System.Numerics;
using System.Net;
using System.Collections.ObjectModel;
using System.Collections.Concurrent;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Diagnostics;
using Xunit;
using Xunit.Abstractions;

namespace Lucene.Search;
public class HnswQueueSaturationCollector : KnnCollector.Decorator
{
    private readonly KnnCollector @delegate;
    private readonly double saturationThreshold;
    private readonly int patience;
    private bool patienceFinished;
    private int countSaturated;
    private int previousQueueSize;
    private int currentQueueSize;
    public HnswQueueSaturationCollector(KnnCollector @delegate, double saturationThreshold, int patience) : base(@delegate)
    {
        this.@delegate = @delegate;
        this.previousQueueSize = 0;
        this.currentQueueSize = 0;
        this.countSaturated = 0;
        this.patienceFinished = false;
        this.saturationThreshold = saturationThreshold;
        this.patience = patience;
    }

    public override bool EarlyTerminated()
    {
        return @delegate.EarlyTerminated() || patienceFinished;
    }

    public override bool Collect(int docId, float similarity)
    {
        bool collect = @delegate.Collect(docId, similarity);
        if (collect)
        {
            currentQueueSize++;
        }

        return collect;
    }

    public override TopDocs TopDocs()
    {
        TopDocs topDocs;
        if (patienceFinished && @delegate.EarlyTerminated() == false)
        {
            // this avoids re-running exact search in the filtered scenario when patience is exhausted
            TopDocs delegateDocs = @delegate.TopDocs();
            TotalHits totalHits = new TotalHits(delegateDocs.totalHits.value, TotalHits.Relation.EQUAL_TO);
            topDocs = new TopDocs(totalHits, delegateDocs.scoreDocs);
        }
        else
        {
            topDocs = @delegate.TopDocs();
        }

        return topDocs;
    }

    public virtual void NextCandidate()
    {
        double queueSaturation = (double)(Math.Min(currentQueueSize, previousQueueSize)) / currentQueueSize;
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

    public override KnnSearchStrategy GetSearchStrategy()
    {
        KnnSearchStrategy delegateStrategy = @delegate.GetSearchStrategy();
        if (delegateStrategy is KnnSearchStrategy.Hnsw hnswStrategy)
        {
            return new KnnSearchStrategy.Patience(this, hnswStrategy.FilteredSearchThreshold());
        }
        else if (delegateStrategy is KnnSearchStrategy.Seeded seededStrategy)
        {
            if (seededStrategy.OriginalStrategy()is KnnSearchStrategy.Hnsw orighnswStrategy)
            {
                // rewrap the underlying HNSW strategy with patience
                // this way we still use the seeded entry points, filter threshold,
                // and can utilize patience thresholds
                KnnSearchStrategy.Patience patienceStrategy = new KnnSearchStrategy.Patience(this, orighnswStrategy.FilteredSearchThreshold());
                return new KnnSearchStrategy.Seeded(seededStrategy.EntryPoints(), seededStrategy.NumberOfEntryPoints(), patienceStrategy);
            }
        }

        return delegateStrategy;
    }
}