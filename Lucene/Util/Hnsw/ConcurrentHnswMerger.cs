using Lucene.Codecs.Hnsw;
using Lucene.Index;
using Lucene.Search;

namespace Lucene.Util.Hnsw;

/// <summary>
/// This merger merges graph in a concurrent manner, by using <see cref="HnswConcurrentMergeBuilder"/>
/// </summary>
public class ConcurrentHnswMerger : IncrementalHnswGraphMerger
{
    private readonly TaskExecutor taskExecutor;
    private readonly int numWorker;
    /// <summary>
    /// </summary>
    /// <param name = "fieldInfo">FieldInfo for the field being merged</param>
    public ConcurrentHnswMerger(FieldInfo fieldInfo, IRandomVectorScorerSupplier scorerSupplier, int M, int beamWidth, TaskExecutor taskExecutor, int numWorker) : this(fieldInfo, scorerSupplier, M, beamWidth, taskExecutor, numWorker, null)
    {
    }

    /// <param name="fieldInfo">FieldInfo for the field being merged</param>
    /// <param name="abortCheck">optional check invoked before every node insertion during graph construction;
    /// may throw <c>Lucene.Index.MergePolicy.MergeAbortedException</c> to abort the
    /// build when the surrounding merge has been aborted, or null</param>
    public ConcurrentHnswMerger(FieldInfo fieldInfo, IRandomVectorScorerSupplier scorerSupplier, int M, int beamWidth, TaskExecutor taskExecutor, int numWorker, IORunnable abortCheck) : base(fieldInfo, scorerSupplier, M, beamWidth, abortCheck)
    {
        this.taskExecutor = taskExecutor;
        this.numWorker = numWorker;
    }

    protected override IHnswBuilder CreateBuilder(KnnVectorValues mergedVectorValues, int maxOrd)
    {
        if (largestGraphReader == null)
        {
            return new HnswConcurrentMergeBuilder(taskExecutor, numWorker, scorerSupplier, beamWidth, new OnHeapHnswGraph(M, maxOrd), null);
        }
        HnswGraph[] graphs = OrderGraphReaders();
        BitSet initializedNodes = new FixedBitSet(maxOrd);
        int[][] ordMaps = GetNewOrdMapping(mergedVectorValues, initializedNodes);
        // only prune the base graph here: if it had deletes, the builder repairs it with all workers
        InitializedHnswGraphBuilder.PrunedGraph prunedGraph = InitializedHnswGraphBuilder.PruneGraph(scorerSupplier, beamWidth, graphs[0], ordMaps[0], maxOrd, abortCheck);
        // the remaining graphs have no deletions; join them into the base graph rather than inserting
        // their nodes from scratch. Each call to getGraph returns a new instance, which is how every
        // worker gets its own.
        IList<IOSupplier<HnswGraph>> otherGraphs = new List<IOSupplier<HnswGraph>>(graphs.Length - 1);
        for (int i = 1; i < graphReaders.Count; i++)
        {
            IHnswGraphProvider provider = (IHnswGraphProvider)graphReaders[i].reader;
            otherGraphs.Add(() => provider.GetGraph(fieldInfo.name));
        }

        return new HnswConcurrentMergeBuilder(taskExecutor, numWorker, scorerSupplier, beamWidth, prunedGraph.Graph(), initializedNodes, prunedGraph.hasDeletes ? prunedGraph : null, otherGraphs, ArrayUtil.CopyOfSubArray(ordMaps, 1, ordMaps.Length));
    }
}
