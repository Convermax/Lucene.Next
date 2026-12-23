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
    // Number of vectors the worker handles sequentially at one batch.
    private static readonly int DEFAULT_BATCH_SIZE = 2048;

    // Number of disconnected nodes a repair worker claims at a time.
    private static readonly int REPAIR_BATCH_SIZE = 64;

    // number of batches each worker should get, at least, in a phase of a join
    private static readonly int MIN_JOIN_BATCHES = 16;

    private readonly TaskExecutor taskExecutor;
    private readonly ConcurrentMergeWorker[] workers;
    private readonly HnswLock hnswLock;
    private readonly IList<IOSupplier<HnswGraph>> graphs;
    private readonly int[][] ordMaps;
    private readonly InitializedHnswGraphBuilder.PrunedGraph prunedGraph;
    private InfoStream infoStream = InfoStream.GetDefault();
    private bool frozen;

    public HnswConcurrentMergeBuilder(TaskExecutor taskExecutor, int numWorker, RandomVectorScorerSupplier scorerSupplier, int beamWidth, OnHeapHnswGraph hnsw, Lucene.Util.BitSet initializedNodes) : this(taskExecutor, numWorker, scorerSupplier, beamWidth, hnsw, initializedNodes, null, ListUtils.Of<IOSupplier<HnswGraph>>(), new int[0][])
    {
    }

    /// <summary>
    /// Creates a builder that, when the pruned source graph had deletes, repairs its disconnected
    /// nodes across the worker pool and rebalances it before inserting the remaining vectors.
    /// </summary>
    /// <param name = "prunedGraph">the deferred repair state, or null when the reused graph had no deletes</param>
    internal HnswConcurrentMergeBuilder(TaskExecutor taskExecutor, int numWorker, RandomVectorScorerSupplier scorerSupplier, int beamWidth, OnHeapHnswGraph hnsw, Lucene.Util.BitSet initializedNodes, InitializedHnswGraphBuilder.PrunedGraph prunedGraph) : this(taskExecutor, numWorker, scorerSupplier, beamWidth, hnsw, initializedNodes, prunedGraph, ListUtils.Of<IOSupplier<HnswGraph>>(), new int[0][])
    {
    }

    /// <summary>
    /// Creates a builder that first repairs the pruned source graph if it had deletes, then joins
    /// {@code graphs} into it, then inserts the remaining vectors.
    /// </summary>
    /// <param name = "initializedNodes">the nodes that must not be added to the graph as new nodes, either
    /// because they are already in it or because they belong to one of {@code graphs}; must not be
    /// null if {@code graphs} is not empty</param>
    /// <param name = "prunedGraph">the deferred repair state, or null when the reused graph had no deletes</param>
    /// <param name = "graphs">graphs without deletions whose nodes are not in {@code hnsw} yet; they are joined
    /// into it with the join set approach of {@link MergingHnswGraphBuilder} before the nodes that
    /// are not in {@code initializedNodes} are added. Each supplier must return a new instance on
    /// every call, since every worker reads a graph through its own instance.</param>
    /// <param name = "ordMaps">for each of {@code graphs}, the mapping from its ordinals to ordinals of {@code
    /// hnsw}</param>
    internal HnswConcurrentMergeBuilder(TaskExecutor taskExecutor, int numWorker, RandomVectorScorerSupplier scorerSupplier, int beamWidth, OnHeapHnswGraph hnsw, Lucene.Util.BitSet initializedNodes, InitializedHnswGraphBuilder.PrunedGraph prunedGraph, IList<IOSupplier<HnswGraph>> graphs, int[][] ordMaps)
    {
        if (graphs.Count != ordMaps.Length)
        {
            throw new ArgumentException("got " + graphs.Count + " graphs but " + ordMaps.Length + " ordinal maps");
        }

        if (graphs.IsEmpty() == false && initializedNodes == null)
        {
            throw new ArgumentException("initializedNodes must mark the nodes of the graphs to join");
        }

        this.graphs = graphs;
        this.ordMaps = ordMaps;
        this.taskExecutor = taskExecutor;
        AtomicInt32 workProgress = new AtomicInt32(0);
        workers = new ConcurrentMergeWorker[numWorker];
        hnswLock = new HnswLock();
        for (int i = 0; i < numWorker; i++)
        {
            workers[i] = new ConcurrentMergeWorker(scorerSupplier.Copy(), beamWidth, HnswGraphBuilder.randSeed, hnsw, hnswLock, initializedNodes, workProgress);
        }

        this.prunedGraph = prunedGraph;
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
        // The join plans only read the graphs being joined, so they are computed while the repaired
        // base graph is rebalanced. The rebalance is one long single-threaded task and invokeAll starts
        // tasks in list order, so it goes first.
        IList<Callable<JoinPlan>> tasks = new List<Callable<JoinPlan>>(graphs.Count + 1);
        int repairedNodes = 0;
        long repairNs = 0;
        AtomicInt64 rebalanceNs = new AtomicInt64();

        if (prunedGraph != null)
        {
            long repairStartNs = DummySystem.NanoTime();
            repairedNodes = RepairDisconnectedNodes();
            repairNs = DummySystem.NanoTime() - repairStartNs;
            tasks.Add(() =>
            {
                long rebalanceStartNs = DummySystem.NanoTime();
                prunedGraph.builder.RebalanceGraph();
                rebalanceNs.Set(DummySystem.NanoTime() - rebalanceStartNs);
                return null;
            });
        }

        int firstPlan = tasks.Count;
        for (int g = 0; g < graphs.Count; g++)
        {
            IOSupplier<HnswGraph> graph = graphs[g];
            int[] ordMap = ordMaps[g];
            tasks.Add(() => JoinPlan.Create(graph(), ordMap));
        }

        long plansStartNs = DummySystem.NanoTime();
        JoinPlan[] plans = tasks.IsEmpty() ? new JoinPlan[0] : taskExecutor.InvokeAll(tasks).SubList(firstPlan, tasks.Count).ToArray();
        if (infoStream.IsEnabled(HNSW_COMPONENT))
        {
            if (prunedGraph != null)
            {
                infoStream.Message(HNSW_COMPONENT, String.Format(Locale.ROOT, "repaired reused graph: {0} nodes in {1:F2} ms with {2} workers, {3:F2} ms rebalance", repairedNodes, repairNs / 1_000_000.0, workers.Length, rebalanceNs.Get() / 1_000_000.0));
            }

            if (plans.Length > 0)
            {
                infoStream.Message(HNSW_COMPONENT, String.Format(Locale.ROOT, "computed the join sets of {0} graphs in {1:F2} ms", plans.Length, (DummySystem.NanoTime() - plansStartNs) / 1_000_000.0));
            }
        }
        // join the other graphs into the base graph once it is repaired, as MergingHnswGraphBuilder
        // does after InitializedHnswGraphBuilder.initGraph
        if (plans.Length > 0)
        {
            JoinGraphs(plans, maxOrd, cumulativeWorkTimeNs);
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

    /// <summary>
    /// Joins {@link #graphs} into the graph like {@link MergingHnswGraphBuilder} does, but with all
    /// workers. Graphs are joined one after the other: adding the join sets of all graphs before the
    /// other nodes of any of them builds a noticeably worse graph.
    /// </summary>
    private void JoinGraphs(JoinPlan[] plans, int maxOrd, AtomicInt64 cumulativeWorkTimeNs)
    {
        // the nodes of the joined graphs that are fully inserted, and so usable as entry points
        InsertedNodes inserted = new InsertedNodes(maxOrd);
        for (int g = 0; g < plans.Length; g++)
        {
            JoinPlan plan = plans[g];
            plans[g] = null; // not needed once joined
            FixedBitSet joinSet = plan.joinSet;
            int size = joinSet.Length();
            RunInBatches(size, cumulativeWorkTimeNs, (worker, start, end) =>
            {
                for (int u = joinSet.NextSetBit(start, end); u != NO_MORE_DOCS; u = u + 1 < end ? joinSet.NextSetBit(u + 1, end) : NO_MORE_DOCS)
                {
                    worker.AddJoinSetNode(plan.ordMap[u], inserted);
                }
            });
            // every worker reads the graph being joined through its own instance
            for (int w = 0; w < workers.Length; w++)
            {
                HnswGraph graph = graphs[g]();
                if (Asserts.Enabled && !(IsNewInstance(graph, w)))
                    throw new InvalidOperationException("HnswGraphProvider#getGraph must return a new instance on every call");
                workers[w].joinedGraph = graph;
            }

            RunInBatches(size, cumulativeWorkTimeNs, (worker, start, end) =>
            {
                for (int u = start; u < end; u++)
                {
                    if (joinSet.Get(u) == false)
                    {
                        worker.AddJoinedNode(plan.ordMap, u, inserted);
                    }
                }
            });
            foreach (ConcurrentMergeWorker worker in workers)
            {
                worker.joinedGraph = null;
            }
        }
    }

    /// <summary>
    /// Whether none of the workers before {@code upTo} reads {@code graph} already.
    /// </summary>
    private bool IsNewInstance(HnswGraph graph, int upTo)
    {
        for (int w = 0; w < upTo; w++)
        {
            if (workers[w].joinedGraph == graph)
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>
    /// How a graph is joined.
    /// </summary>
    /// <param name = "ordMap">maps ordinals of the graph being joined to ordinals of the merged graph</param>
    /// <param name = "joinSet">the join set of the graph being joined; its other nodes are the clear bits</param>
    private record JoinPlan(int[] ordMap, FixedBitSet joinSet)
    {
        internal static JoinPlan Create(HnswGraph graph, int[] ordMap)
        {
            FixedBitSet joinSet = new FixedBitSet(graph.Size());
            foreach (IntCursor node in UpdateGraphsUtils.ComputeJoinSet(graph))
            {
                joinSet.Set(node.value);
            }

            return new JoinPlan(ordMap, joinSet);
        }
    }

    /// <summary>
    /// A set of nodes that workers add to concurrently. Adding a node happens-before any read that
    /// finds it.
    /// </summary>
    private sealed class InsertedNodes
    {
        private readonly long[] words;

        internal InsertedNodes(int maxOrd)
        {
            words = new long[FixedBitSet.Bits2words(maxOrd)];
        }

        internal void Add(int node)
        {
            Interlocked.Or(ref words[node >> 6], 1L << node);
        }

        internal bool Contains(int node)
        {
            return (Volatile.Read(ref words[node >> 6]) & (1L << node)) != 0;
        }
    }

    /// <summary>
    /// Splits [0, count) into batches that the workers pick concurrently, and returns once all batches
    /// are done.
    /// </summary>
    private void RunInBatches(int count, AtomicInt64 cumulativeWorkTimeNs, BatchTask task)
    {
        // The phases of a join are short, so a worker that picks the last full-size batch would keep
        // the others idle for most of a phase. Smaller batches keep all workers busy until the end.
        int batchSize = Math.Max(1, Math.Min(workers[0].batchSize, count / (workers.Length * MIN_JOIN_BATCHES)));
        AtomicInt32 progress = new AtomicInt32(0);
        IList<Callable<DummyVoid>> futures = new List<Callable<DummyVoid>>();
        foreach (ConcurrentMergeWorker worker in workers)
        {
            futures.Add(() =>
            {
                long startNs = DummySystem.NanoTime();
                for (int start = progress.GetAndAdd(batchSize); start < count; start = progress.GetAndAdd(batchSize))
                {
                    task(worker, start, Math.Min(count, start + batchSize));
                }

                cumulativeWorkTimeNs.AddAndGet(DummySystem.NanoTime() - startNs);
                return null;
            });
        }

        taskExecutor.InvokeAll(futures);
    }

    private delegate void BatchTask(ConcurrentMergeWorker worker, int start, int end);

    /// <summary>
    /// Repairs the pruned graph's disconnected nodes across the worker pool, one level at a time from
    /// the top down.
    /// </summary>
    /// <returns>the number of nodes repaired, counting a node once per level it was repaired on</returns>
    private int RepairDisconnectedNodes()
    {
        int repairedNodes = 0;
        for (int level = prunedGraph.NumLevels() - 1; level >= 0; level--)
        {
            IntsRef disconnectedNodes = prunedGraph.disconnectedNodesByLevel[level];
            if (disconnectedNodes == null)
            {
                continue;
            }

            int total = disconnectedNodes.length;
            repairedNodes += total;
            // Use at most one task per worker and no more tasks than repair batches; each task
            // dynamically claims batches below.
            int taskCount = Math.Min(workers.Length, MathUtils.CeilDiv(total, REPAIR_BATCH_SIZE));
            AtomicInt32 repairProgress = new AtomicInt32(0);
            int repairLevel = level;
            IList<Callable<DummyVoid>> tasks = new List<Callable<DummyVoid>>(taskCount);
            for (int t = 0; t < taskCount; t++)
            {
                ConcurrentMergeWorker worker = workers[t];
                tasks.Add(() =>
                {
                    int from;
                    while ((from = repairProgress.GetAndAdd(REPAIR_BATCH_SIZE)) < total)
                    {
                        int length = Math.Min(REPAIR_BATCH_SIZE, total - from);
                        worker.FixDisconnectedNodes(new IntsRef(disconnectedNodes.ints, disconnectedNodes.offset + from, length), repairLevel, worker.scorer);
                    }

                    return null;
                });
            }
            // Finish every repair task at this level before repairing the next lower level, because
            // addConnections descends through the already-repaired upper levels.
            taskExecutor.InvokeAll(tasks);
        }

        return repairedNodes;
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

        /// <summary>
        /// The entry points of the search on level 0 for {@link #addJoinedNode}, reused
        /// </summary>
        private readonly IntHashSet eps = new IntHashSet();

        /// <summary>
        /// This worker's own instance of the graph being joined, for {@link #addJoinedNode}
        /// </summary>
        internal HnswGraph joinedGraph;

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

        /// <summary>
        /// Adds a node of the join set of a graph being joined, with a full search.
        /// </summary>
        internal void AddJoinSetNode(int node, InsertedNodes inserted)
        {
            // skip the initializedNodes check: the node is marked since it belongs to a graph being
            // joined
            base.AddGraphNode(node);
            inserted.Add(node);
        }

        /// <summary>
        /// Adds a node of a graph being joined that is not in its join set. Like {@link
        /// MergingHnswGraphBuilder}, the search on level 0 enters from the node's neighbors in that
        /// graph that are already inserted, which includes its join set neighbors, and from their
        /// neighbors in the merged graph.
        /// </summary>
        /// <param name = "ordMap">maps ordinals of the graph being joined to ordinals of the merged graph</param>
        /// <param name = "u">the node, as an ordinal of the graph being joined</param>
        internal void AddJoinedNode(int[] ordMap, int u, InsertedNodes inserted)
        {
            eps.Clear();
            joinedGraph.Seek(0, u);
            for (int v = joinedGraph.NextNeighbor(); v != NO_MORE_DOCS; v = joinedGraph.NextNeighbor())
            {
                int neighbor = ordMap[v];
                if (inserted.Contains(neighbor) == false)
                {
                    continue;
                }

                eps.Add(neighbor);
                ReentrantReadWriteLock.Lock @lock = hnswLock.Read(0, neighbor);
                try
                {
                    NeighborArray neighbors = hnsw.GetNeighbors(0, neighbor);
                    for (int n = 0; n < neighbors.Size(); n++)
                    {
                        eps.Add(neighbors.Nodes()[n]);
                    }
                }
                finally
                {
                    @lock.Unlock();
                }
            }

            int node = ordMap[u];
            AddGraphNode(node, eps);
            inserted.Add(node);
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
