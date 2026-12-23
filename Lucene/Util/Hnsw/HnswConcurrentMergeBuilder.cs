using static Lucene.Search.DocIdSetIterator;
using static Lucene.Util.Hnsw.HnswGraphBuilder;
using Lucene.Internal.Hppc;
using Lucene.Search;
using Lucene.Util;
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

namespace Lucene.Util.Hnsw;
public class HnswConcurrentMergeBuilder : HnswBuilder
{
    private static readonly int DEFAULT_BATCH_SIZE = 2048; // number of vectors the worker handles sequentially at one batch
    private readonly TaskExecutor taskExecutor;
    private readonly ConcurrentMergeWorker[] workers;
    private readonly HnswLock hnswLock;
    private InfoStream infoStream = InfoStream.GetDefault();
    private bool frozen;
    public HnswConcurrentMergeBuilder(TaskExecutor taskExecutor, int numWorker, RandomVectorScorerSupplier scorerSupplier, int beamWidth, OnHeapHnswGraph hnsw, Lucene.Util.BitSet initializedNodes)
    {
        this.taskExecutor = taskExecutor;
        AtomicInt32 workProgress = new AtomicInt32(0);
        workers = new ConcurrentMergeWorker[numWorker];
        hnswLock = new HnswLock();
        for (int i = 0; i < numWorker; i++)
        {
            workers[i] = new ConcurrentMergeWorker(scorerSupplier.Copy(), beamWidth, HnswGraphBuilder.randSeed, hnsw, hnswLock, initializedNodes, workProgress);
        }
    }

    public virtual OnHeapHnswGraph Build(int maxOrd)
    {
        if (frozen)
        {
            throw new InvalidOperationException("graph has already been built");
        }

        long mergeStartTimeNs = DummySystem.NanoTime();
        if (infoStream.IsEnabled(HNSW_COMPONENT))
        {
            infoStream.Message(HNSW_COMPONENT, "build graph from " + maxOrd + " vectors, with " + workers.Length + " workers");
        }

        AtomicInt64 cumulativeWorkTimeNs = new AtomicInt64();
        foreach (ConcurrentMergeWorker worker in workers)
        {
            worker.SetMergeStartTimeNs(mergeStartTimeNs);
            worker.SetCumulativeWorkTimeNs(cumulativeWorkTimeNs);
        }

        IList<Callable<DummyVoid>> futures = new List<Callable<DummyVoid>>();
        for (int i = 0; i < workers.Length; i++)
        {
            int finalI = i;
            futures.Add((() =>
            {
                workers[finalI].Run(maxOrd);
                return null;
            }));
        }

        taskExecutor.InvokeAll(futures);
        if (infoStream.IsEnabled(HNSW_COMPONENT))
        {
            double wallClockMs = (DummySystem.NanoTime() - mergeStartTimeNs) / 1000000.0;
            double totalWorkerMs = cumulativeWorkTimeNs.Get() / 1000000.0;
            double effectiveConcurrency = wallClockMs > 0 ? totalWorkerMs / wallClockMs : 0;
            infoStream.Message(HNSW_COMPONENT, String.Format(Locale.ROOT, "merge completed: {0} vectors, {1:F2} ms wall clock, {2:F2} ms cumulative worker time, {3:F2}x effective concurrency", maxOrd, wallClockMs, totalWorkerMs, effectiveConcurrency));
        }

        return GetCompletedGraph();
    }

    public virtual void AddGraphNode(int node)
    {
        throw new NotSupportedException("This builder is for merge only");
    }

    public virtual void AddGraphNode(int node, IntHashSet eps)
    {
        throw new NotSupportedException("This builder is for merge only");
    }

    public virtual void SetInfoStream(InfoStream infoStream)
    {
        this.infoStream = infoStream;
        foreach (HnswBuilder worker in workers)
        {
            worker.SetInfoStream(infoStream);
        }
    }

    public virtual void SetAbortCheck(IORunnable abortCheck)
    {
        foreach (HnswBuilder worker in workers)
        {
            worker.SetAbortCheck(abortCheck);
        }
    }

    public virtual OnHeapHnswGraph GetCompletedGraph()
    {
        if (frozen == false)
        {
            // should already have been called in build(), but just in case
            Finish();
            frozen = true;
        }

        return GetGraph();
    }

    private void Finish()
    {
        workers[0].Finish();
    }

    public virtual OnHeapHnswGraph GetGraph()
    {
        return workers[0].GetGraph();
    }

    /* test only for now */
    internal virtual void SetBatchSize(int newSize)
    {
        foreach (ConcurrentMergeWorker worker in workers)
        {
            worker.batchSize = newSize;
        }
    }

    private sealed class ConcurrentMergeWorker : HnswGraphBuilder
    {
        /// <summary>
        /// A common AtomicInteger shared among all workers, used for tracking what's the next vector to
        /// be added to the graph.
        /// </summary>
        private readonly AtomicInt32 workProgress;
        private readonly Lucene.Util.BitSet initializedNodes;
        internal int batchSize = DEFAULT_BATCH_SIZE;
        internal ConcurrentMergeWorker(RandomVectorScorerSupplier scorerSupplier, int beamWidth, long seed, OnHeapHnswGraph hnsw, HnswLock hnswLock, Lucene.Util.BitSet initializedNodes, AtomicInt32 workProgress) : base(scorerSupplier, beamWidth, seed, hnsw, hnswLock, new MergeSearcher(new NeighborQueue(beamWidth, true), hnswLock, new FixedBitSet(hnsw.MaxNodeId() + 1)))
        {
            this.workProgress = workProgress;
            this.initializedNodes = initializedNodes;
        }

        /// <summary>
        /// This method first try to "reserve" part of work by calling {@link #getStartPos(int)} and then
        /// calling {@link #addVectors(int, int)} to actually add the nodes to the graph. By doing this
        /// we are able to dynamically allocate the work to multiple workers and try to make all of them
        /// finishing around the same time.
        /// </summary>
        internal void Run(int maxOrd)
        {
            int start = GetStartPos(maxOrd);
            int end;
            while (start != -1)
            {
                end = Math.Min(maxOrd, start + batchSize);
                AddVectors(start, end);
                start = GetStartPos(maxOrd);
            }
        }

        /// <summary>
        /// Reserve the work by atomically increment the {@link #workProgress}
        /// </summary>
        private int GetStartPos(int maxOrd)
        {
            int start = workProgress.GetAndAdd(batchSize);
            if (start < maxOrd)
            {
                return start;
            }
            else
            {
                return -1;
            }
        }

        public override void AddGraphNode(int node)
        {
            if (initializedNodes != null && initializedNodes[node])
            {
                return;
            }

            base.AddGraphNode(node);
        }
    }

    /// <summary>
    /// This searcher will obtain the lock and make a copy of neighborArray when seeking the graph such
    /// that concurrent modification of the graph will not impact the search
    /// </summary>
    private class MergeSearcher : HnswGraphSearcher
    {
        private readonly HnswLock hnswLock;
        private int[] nodeBuffer;
        private int upto;
        private int size;
        internal MergeSearcher(NeighborQueue candidates, HnswLock hnswLock, Lucene.Util.BitSet visited) : base(candidates, visited)
        {
            this.hnswLock = hnswLock;
        }

        internal override void GraphSeek(HnswGraph graph, int level, int targetNode)
        {
            ReentrantReadWriteLock.Lock @lock = hnswLock.Read(level, targetNode);
            try
            {
                NeighborArray neighborArray = ((OnHeapHnswGraph)(graph)).GetNeighbors(level, targetNode);
                if (nodeBuffer == null || nodeBuffer.Length < neighborArray.Size())
                {
                    nodeBuffer = new int[neighborArray.Size()];
                }

                size = neighborArray.Size();
                Array.Copy(neighborArray.Nodes(), 0, nodeBuffer, 0, size);
            }
            finally
            {
                @lock.Unlock();
            }

            upto = -1;
        }

        internal override int GraphNextNeighbor(HnswGraph graph)
        {
            if (++upto < size)
            {
                return nodeBuffer[upto];
            }

            return NO_MORE_DOCS;
        }
    }
}
