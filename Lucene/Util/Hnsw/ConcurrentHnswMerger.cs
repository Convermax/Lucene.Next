using static Lucene.Search.DocIdSetIterator;
using Lucene.Codecs;
using Lucene.Codecs.Hnsw;
using Lucene.Index;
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
public class ConcurrentHnswMerger : IncrementalHnswGraphMerger
{
    private readonly TaskExecutor taskExecutor;
    private readonly int numWorker;
    /// <summary>
    /// </summary>
    /// <param name = "fieldInfo">FieldInfo for the field being merged</param>
    public ConcurrentHnswMerger(FieldInfo fieldInfo, RandomVectorScorerSupplier scorerSupplier, int M, int beamWidth, TaskExecutor taskExecutor, int numWorker) : this(fieldInfo, scorerSupplier, M, beamWidth, taskExecutor, numWorker, null)
    {
    }

    /// <param name = "fieldInfo">FieldInfo for the field being merged</param>
    /// <param name = "abortCheck">optional check invoked before every node insertion during graph construction;
    /// may throw {@link org.apache.lucene.index.MergePolicy.MergeAbortedException} to abort the
    /// build when the surrounding merge has been aborted, or null</param>
    public ConcurrentHnswMerger(FieldInfo fieldInfo, RandomVectorScorerSupplier scorerSupplier, int M, int beamWidth, TaskExecutor taskExecutor, int numWorker, IORunnable abortCheck) : base(fieldInfo, scorerSupplier, M, beamWidth, abortCheck)
    {
        this.taskExecutor = taskExecutor;
        this.numWorker = numWorker;
    }

    protected override HnswBuilder CreateBuilder(KnnVectorValues mergedVectorValues, int maxOrd)
    {
        if (largestGraphReader == null)
        {
            return new HnswConcurrentMergeBuilder(taskExecutor, numWorker, scorerSupplier, beamWidth, new OnHeapHnswGraph(M, maxOrd), null);
        }
        HnswGraph[] graphs = OrderGraphReaders();
        Lucene.Util.BitSet initializedNodes = new FixedBitSet(maxOrd);
        int[][] ordMaps = GetNewOrdMapping(mergedVectorValues, initializedNodes);
        // only prune the base graph here: if it had deletes, the builder repairs it with all workers
        InitializedHnswGraphBuilder.PrunedGraph prunedGraph = InitializedHnswGraphBuilder.PruneGraph(scorerSupplier, beamWidth, graphs[0], ordMaps[0], maxOrd, abortCheck);
        // the remaining graphs have no deletions; join them into the base graph rather than inserting
        // their nodes from scratch. Each call to getGraph returns a new instance, which is how every
        // worker gets its own.
        IList<IOSupplier<HnswGraph>> otherGraphs = new List<IOSupplier<HnswGraph>>(graphs.Length - 1);
        for (int i = 1; i < graphReaders.Count; i++)
        {
            HnswGraphProvider provider = (HnswGraphProvider)graphReaders[i].reader;
            otherGraphs.Add(() => provider.GetGraph(fieldInfo.name));
        }

        return new HnswConcurrentMergeBuilder(taskExecutor, numWorker, scorerSupplier, beamWidth, prunedGraph.Graph(), initializedNodes, prunedGraph.hasDeletes ? prunedGraph : null, otherGraphs, ArrayUtil.CopyOfSubArray(ordMaps, 1, ordMaps.Length));
    }
}
