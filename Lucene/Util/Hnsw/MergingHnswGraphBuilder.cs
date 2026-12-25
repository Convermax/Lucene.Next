using Lucene.Internal.Hppc;
using static Lucene.Search.DocIdSetIterator;

namespace Lucene.Util.Hnsw;

/// <summary>
/// <para>
/// A graph builder that is used during segments' merging.
/// </para>
/// <para>
/// This builder uses a smart algorithm to merge multiple graphs into a single graph. The
/// algorithm is based on the idea that if we know where we want to insert a node, we have a good
/// idea of where we want to insert its neighbors.
/// </para>
/// <para>
/// The algorithm is based on the following steps:
/// </para>
/// <list type="bullet">
/// <item><description>Get all graphs that don't have deletions and sort them by size desc.</description></item>
/// <item><description>Copy the largest graph to the new graph (gL).</description></item>
/// <item><description>For each remaining small graph (gS):
///       <list type="bullet">
/// <item><description>Find the nodes that best cover gS: join set `j`. These nodes will be inserted into gL
///             as usual: by searching gL to find the best candidates `w` to which connect the nodes.</description></item>
/// <item><description>For each remaining node in gS:
///             <list type="bullet">
/// <item><description>We provide eps to search in gL. We form `eps` by the union of the node's
///                   neighbors in gS and the node's neighbors' neighbors in gL. We also limit
///                   beamWidth (efConstruction to M*3)</description></item>
/// </list>
/// <para>
/// </para></description></item>
/// </list></description></item>
/// </list>
///
/// <para>
/// We expect the size of join set `j` to be small, around 1/5 to 1/2 of the size of gS. For the
/// rest of the nodes in gS, we expect savings by performing lighter searches in gL.
/// </para>
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public sealed class MergingHnswGraphBuilder : HnswGraphBuilder
{
    private readonly HnswGraph[] graphs;
    private readonly int[][] ordMaps;
    private readonly BitSet initializedNodes;
    private MergingHnswGraphBuilder(IRandomVectorScorerSupplier scorerSupplier, int beamWidth, long seed, OnHeapHnswGraph initializedGraph, HnswGraph[] graphs, int[][] ordMaps, BitSet initializedNodes) : base(scorerSupplier, beamWidth, seed, initializedGraph)
    {
        this.graphs = graphs;
        this.ordMaps = ordMaps;
        this.initializedNodes = initializedNodes;
    }

    /// <summary>
    /// Create a new HnswGraphBuilder that is initialized with the provided HnswGraph.
    /// </summary>
    /// <param name="scorerSupplier">the scorer to use for vectors</param>
    /// <param name="beamWidth">the number of nodes to explore in the search</param>
    /// <param name="seed">the seed for the random number generator</param>
    /// <param name="graphs">the graphs to merge</param>
    /// <param name="ordMaps">the ordinal maps for the graphs</param>
    /// <param name="totalNumberOfVectors">the total number of vectors in the new graph, this should include
    ///     all vectors expected to be added to the graph in the future</param>
    /// <param name="initializedNodes">the nodes will be initialized through the merging, if null, all nodes
    ///     should be already initialized after <see cref="UpdateGraph(HnswGraph, int[])"/> being called</param>
    /// <param name="abortCheck">optional check invoked during the graph-join initialization/repair of the
    /// base graph; may throw <c>Lucene.Index.MergePolicy.MergeAbortedException</c> to
    /// abort a cancelled merge promptly rather than only during subsequent node insertion, or null</param>
    /// <returns>a new HnswGraphBuilder that is initialized with the provided HnswGraph</returns>
    /// <exception cref="IOException">when reading the graph fails</exception>
    public static MergingHnswGraphBuilder FromGraphs(IRandomVectorScorerSupplier scorerSupplier, int beamWidth, long seed, HnswGraph[] graphs, int[][] ordMaps, int totalNumberOfVectors, BitSet initializedNodes, IORunnable abortCheck)
    {
        OnHeapHnswGraph graph = InitializedHnswGraphBuilder.InitGraph(graphs[0], ordMaps[0], totalNumberOfVectors, beamWidth, scorerSupplier, abortCheck);
        return new MergingHnswGraphBuilder(scorerSupplier, beamWidth, seed, graph, graphs, ordMaps, initializedNodes);
    }

    /// <summary>
    /// <para>
    /// Same as <see cref="FromGraphs(IRandomVectorScorerSupplier, int, long, HnswGraph[], int[][], int, BitSet, IORunnable)"/> but without an abort check.
    /// </para>
    /// <para>
    /// This parameter-less overload is kept deliberately so the abort-check change stays purely
    /// additive: existing call sites keep compiling unchanged, which keeps the backport to 10.5
    /// minimal. New callers should prefer the <c>abortCheck</c> overload so a cancelled merge can be
    /// aborted during the graph-join initialization/repair phase.
    /// </para>
    /// </summary>
    public static MergingHnswGraphBuilder FromGraphs(IRandomVectorScorerSupplier scorerSupplier, int beamWidth, long seed, HnswGraph[] graphs, int[][] ordMaps, int totalNumberOfVectors, BitSet initializedNodes)
    {
        return FromGraphs(scorerSupplier, beamWidth, seed, graphs, ordMaps, totalNumberOfVectors, initializedNodes, null);
    }

    public override OnHeapHnswGraph Build(int maxOrd)
    {
        if (frozen)
        {
            throw new InvalidOperationException("This HnswGraphBuilder is frozen and cannot be updated");
        }

        long startTimeNs = JavaSystem.NanoTime();

        if (infoStream.IsEnabled(HNSW_COMPONENT))
        {
            string graphSizes = "";
            foreach (HnswGraph g in graphs)
            {
                graphSizes += g.Size() + " ";
            }

            infoStream.Message(HNSW_COMPONENT, "build graph from merging " + graphs.Length + " graphs of " + maxOrd + " vectors, graph sizes:" + graphSizes);
        }

        for (int i = 1; i < graphs.Length; i++)
        {
            UpdateGraph(graphs[i], ordMaps[i]);
        }

        if (initializedNodes != null && maxOrd > 0)
        {
            for (int node = initializedNodes.NextClearBit(0, maxOrd); node != NO_MORE_DOCS; node = (node + 1 < maxOrd) ? initializedNodes.NextClearBit(node + 1, maxOrd) : NO_MORE_DOCS)
            {
                AddGraphNode(node);
            }
        }

        if (infoStream.IsEnabled(HNSW_COMPONENT))
        {
            double elapsedMs = (JavaSystem.NanoTime() - startTimeNs) / 1_000_000.0;
            infoStream.Message(HNSW_COMPONENT, String.Format(Locale.ROOT, "merge completed: {0} vectors from merging {1} graphs in {2:F2} ms", maxOrd, graphs.Length, elapsedMs));
        }

        return GetCompletedGraph();
    }

    /// <summary>
    /// Merge the smaller graph into the current larger graph.
    /// </summary>
    private void UpdateGraph(HnswGraph gS, int[] ordMapS)
    {
        int size = gS.Size();
        IntHashSet j = UpdateGraphsUtils.ComputeJoinSet(gS);
        // add nodes in the join set directly to the graph
        // sort for stability
        int[] nodes = j.ToArray();
        Arrays.Sort(nodes);
        foreach (int node in nodes)
        {
            AddGraphNode(ordMapS[node]);
        }

        // for each node outside of j set:
        // form the entry points set for the node
        // by joining the node's neighbours in gS with
        // the node's neighbours' neighbours in gL
        for (int u = 0; u < size; u++)
        {
            if (j.Contains(u))
            {
                continue;
            }

            IntHashSet eps = new IntHashSet();
            gS.Seek(0, u);
            for (int v = gS.NextNeighbor(); v != NO_MORE_DOCS; v = gS.NextNeighbor())
            {
                // if u's neighbour v is in the join set, or already added to gL (v < u),
                // then we add v's neighbours from gL to the candidate list
                if (v < u || j.Contains(v))
                {
                    int newv = ordMapS[v];
                    eps.Add(newv);
                    hnsw.Seek(0, newv);
                    int friendOrd;
                    while ((friendOrd = hnsw.NextNeighbor()) != NO_MORE_DOCS)
                    {
                        eps.Add(friendOrd);
                    }
                }
            }

            AddGraphNode(ordMapS[u], eps);
        }
    }
}
