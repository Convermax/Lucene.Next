using Org.Apache.Lucene.Search;
using Org.Apache.Lucene.Util.Hnsw;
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

namespace Org.Apache.Lucene.Search.Knn;
public sealed class MultiLeafKnnCollector : KnnCollector
{
    // greediness of globally non-competitive search: (0,1]
    private static readonly float DEFAULT_GREEDINESS = 0.9F;
    private static readonly int DEFAULT_INTERVAL = 0xff;
    // the global queue of the highest similarities collected so far across all segments
    private readonly BlockingFloatHeap globalSimilarityQueue;
    // the local queue of the highest similarities if we are not competitive globally
    // the size of this queue is defined by greediness
    private readonly FloatHeap nonCompetitiveQueue;
    // the queue of the local similarities to periodically update with the global queue
    private readonly FloatHeap updatesQueue;
    private readonly float[] updatesScratch;
    // interval to synchronize the local and global queues, as a number of visited vectors
    private readonly int interval;
    private bool kResultsCollected = false;
    private float cachedGlobalMinSim = Float.NEGATIVE_INFINITY;
    private readonly AbstractKnnCollector subCollector;
    /// <summary>
    /// Create a new MultiLeafKnnCollector.
    /// </summary>
    /// <param name = "k">the number of neighbors to collect</param>
    /// <param name = "globalSimilarityQueue">the global queue of the highest similarities collected so far
    ///     across all segments</param>
    /// <param name = "subCollector">the local collector</param>
    public MultiLeafKnnCollector(int k, BlockingFloatHeap globalSimilarityQueue, AbstractKnnCollector subCollector) : this(k, DEFAULT_GREEDINESS, DEFAULT_INTERVAL, globalSimilarityQueue, subCollector)
    {
    }

    /// <summary>
    /// Create a new MultiLeafKnnCollector.
    /// </summary>
    /// <param name = "k">the number of neighbors to collect</param>
    /// <param name = "greediness">the greediness of the global search</param>
    /// <param name = "interval">(by number of collected values) the interval to synchronize the local and
    ///     global queues</param>
    /// <param name = "globalSimilarityQueue">the global queue of the highest similarities collected so far</param>
    /// <param name = "subCollector">the local collector</param>
    public MultiLeafKnnCollector(int k, float greediness, int interval, BlockingFloatHeap globalSimilarityQueue, AbstractKnnCollector subCollector)
    {
        if (greediness < 0 || greediness > 1)
        {
            throw new ArgumentException("greediness must be in [0,1]");
        }

        if (interval <= 0)
        {
            throw new ArgumentException("interval must be positive");
        }

        this.interval = interval;
        this.subCollector = subCollector;
        this.globalSimilarityQueue = globalSimilarityQueue;
        this.nonCompetitiveQueue = new FloatHeap(Math.Max(1, Math.Round((1 - greediness) * k)));
        this.updatesQueue = new FloatHeap(k);
        this.updatesScratch = new float[k];
    }

    public bool EarlyTerminated()
    {
        return subCollector.EarlyTerminated();
    }

    public void IncVisitedCount(int count)
    {
        subCollector.IncVisitedCount(count);
    }

    public long VisitedCount()
    {
        return subCollector.VisitedCount();
    }

    public long VisitLimit()
    {
        return subCollector.VisitLimit();
    }

    public int K()
    {
        return subCollector.K();
    }

    public bool Collect(int docId, float similarity)
    {
        bool localSimUpdated = subCollector.Collect(docId, similarity);
        bool firstKResultsCollected = (kResultsCollected == false && subCollector.NumCollected() == K());
        if (firstKResultsCollected)
        {
            kResultsCollected = true;
        }

        updatesQueue.Offer(similarity);
        bool globalSimUpdated = nonCompetitiveQueue.Offer(similarity);
        if (kResultsCollected)
        {
            // as we've collected k results, we can start do periodic updates with the global queue
            if (firstKResultsCollected || (subCollector.VisitedCount() & interval) == 0)
            {
                // BlockingFloatHeap#offer requires input to be sorted in ascending order, so we can't
                // pass in the underlying updatesQueue array as-is since it is only partially ordered
                // (see GH#13462):
                int len = updatesQueue.Count();
                if (len > 0)
                {
                    for (int i = 0; i < len; i++)
                    {
                        updatesScratch[i] = updatesQueue.Poll();
                    }

                    if (!(updatesQueue.Count() == 0))
                        Debug.Fail("updatesQueue.Count==0");
                    cachedGlobalMinSim = globalSimilarityQueue.Offer(updatesScratch, len);
                    globalSimUpdated = true;
                }
            }
        }

        return localSimUpdated || globalSimUpdated;
    }

    public float MinCompetitiveSimilarity()
    {
        if (kResultsCollected == false)
        {
            return Float.NEGATIVE_INFINITY;
        }

        return Math.Max(subCollector.MinCompetitiveSimilarity(), Math.Min(nonCompetitiveQueue.Peek(), cachedGlobalMinSim));
    }

    public TopDocs TopDocs()
    {
        return subCollector.TopDocs();
    }

    public override string ToString()
    {
        return "MultiLeafKnnCollector[subCollector=" + subCollector + "]";
    }
}
