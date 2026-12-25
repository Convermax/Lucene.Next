using Lucene.Internal.Hppc;
using static Lucene.Search.DocIdSetIterator;

namespace Lucene.Util.Hnsw;

/// <summary>
/// <para>
/// This creates a graph builder that is initialized with the provided HnswGraph. This is useful for
/// merging HnswGraphs from multiple segments.
/// </para>
/// <para>
/// The builder performs the following operations:
/// </para>
/// <list type="bullet">
/// <item><description>Copies the graph structure from the initializer graph with ordinal remapping</description></item>
/// <item><description>Identifies and repairs disconnected nodes (nodes that lost a portion of their neighbors due
///       to deletions)</description></item>
/// <item><description>Rebalances the graph hierarchy to maintain proper level distribution according to the HNSW
///       probabilistic model</description></item>
/// <item><description>Allows incremental addition of new nodes while preserving initialized nodes</description></item>
/// </list>
/// <para>
/// <b>Disconnected Node Detection:</b> A node that lost neighbors this merge is flagged for
/// repair if it either kept less than <c>DISCONNECTED_NODE_FACTOR</c> of its neighbors from the
/// source graph, or fell below <c>CUMULATIVE_DEGREE_FLOOR_FACTOR</c> of the level's connection
/// budget. The first catches a large loss in a single merge; the second catches slow decay across
/// many merges.
/// </para>
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public sealed class InitializedHnswGraphBuilder : HnswGraphBuilder
{
    /// <summary>
    /// Tracks which nodes have already been initialized from the source graph. These nodes will be
    /// skipped during subsequent <see cref="AddGraphNode(int)"/> calls to avoid duplicate processing.
    /// </summary>
    private readonly BitSet initializedNodes;
    /// <summary>
    /// Maps each level in the graph hierarchy to the list of node ordinals present at that level. Used
    /// during graph rebalancing to identify candidates for promotion to higher levels.
    /// </summary>
    private IntArrayList[] levelToNodes;
    /// <summary>
    /// <para>
    /// The threshold factor for determining if a node is disconnected. A node is considered
    /// disconnected if its new neighbor count is less than <c>(old neighbor count * DISCONNECTED_NODE_FACTOR)</c>.
    /// </para>
    /// <para>
    /// This helps identify nodes that have lost a significant portion of their neighbors (typically
    /// due to document deletions) and need additional connections to maintain graph connectivity and
    /// search performance.
    /// </para>
    /// </summary>
    private readonly double DISCONNECTED_NODE_FACTOR = 0.85;

    /// <summary>
    /// The cumulative disconnection threshold. A node is disconnected when its out-degree falls below
    /// this fraction of the level's connection budget (<c>M</c> on upper levels, <c>2*M</c> at level
    /// 0). Because the budget is fixed, the check holds a node to the same target on every merge, so
    /// it catches out-degree that drifts down gradually across many merges rather than in a single
    /// one.
    /// </summary>
    private readonly double CUMULATIVE_DEGREE_FLOOR_FACTOR = 0.5;

    // Tracks if the graph has deletes
    private bool hasDeletes = false;

    /// <summary>
    /// Seed for the random promotions in <see cref="RebalanceGraph"/>.
    /// </summary>
    private readonly long seed;

    /// <summary>
    /// <para>
    /// Creates an initialized HNSW graph builder from an existing graph.
    /// </para>
    /// <para>
    /// This factory method constructs a new graph builder, initializes it with the structure from
    /// the provided graph (applying ordinal remapping), and returns the builder ready for additional
    /// operations.
    /// </para>
    /// </summary>
    /// <param name="scorerSupplier">provides vector similarity scoring for graph operations</param>
    /// <param name="beamWidth">the search beam width for finding neighbors during graph construction</param>
    /// <param name="seed">random seed for level assignment and node promotion during rebalancing</param>
    /// <param name="initializerGraph">the source graph to copy structure from</param>
    /// <param name="newOrdMap">maps old ordinals in the initializer graph to new ordinals in the merged
    ///     graph; -1 indicates a deleted document that should be skipped</param>
    /// <param name="initializedNodes">bit set marking which nodes are already initialized (can be null if not
    ///     tracking)</param>
    /// <param name="totalNumberOfVectors">the total number of vectors in the merged graph (used for
    ///     pre-allocation)</param>
    /// <param name="abortCheck">optional check polled during graph construction, i.e. while copying,
    /// repairing and rebalancing the initializer graph and before each node insertion; may throw
    /// <c>Lucene.Index.MergePolicy.MergeAbortedException</c> to abort the build when
    /// the surrounding merge has been aborted, or null</param>
    /// <returns>a new builder initialized with the provided graph structure</returns>
    /// <exception cref="IOException">if an I/O error occurs during graph initialization</exception>
    public static InitializedHnswGraphBuilder FromGraph(IRandomVectorScorerSupplier scorerSupplier, int beamWidth, long seed, HnswGraph initializerGraph, int[] newOrdMap, BitSet initializedNodes, int totalNumberOfVectors, IORunnable abortCheck)
    {
        InitializedHnswGraphBuilder builder = new InitializedHnswGraphBuilder(scorerSupplier, beamWidth, seed, new OnHeapHnswGraph(initializerGraph.MaxConn(), totalNumberOfVectors), initializedNodes);

        if (abortCheck != null)
        {
            builder.SetAbortCheck(abortCheck);
        }

        builder.InitializeFromGraph(initializerGraph, newOrdMap);
        return builder;
    }

    /// <summary>
    /// Same as <see cref="FromGraph(IRandomVectorScorerSupplier, int, long, HnswGraph, int[], BitSet, int, IORunnable)"/> but without an abort check.
    /// </summary>
    public static InitializedHnswGraphBuilder FromGraph(IRandomVectorScorerSupplier scorerSupplier, int beamWidth, long seed, HnswGraph initializerGraph, int[] newOrdMap, BitSet initializedNodes, int totalNumberOfVectors)
    {
        return FromGraph(scorerSupplier, beamWidth, seed, initializerGraph, newOrdMap, initializedNodes, totalNumberOfVectors, null);
    }

    /// <summary>
    /// Convenience method to create a fully initialized on-heap HNSW graph without tracking
    /// initialized nodes. This is useful when you just need the resulting graph structure without
    /// planning to add additional nodes incrementally.
    /// </summary>
    /// <param name="initializerGraph">the source graph to copy structure from</param>
    /// <param name="newOrdMap">maps old ordinals to new ordinals; -1 indicates deleted documents</param>
    /// <param name="totalNumberOfVectors">the total number of vectors in the merged graph</param>
    /// <param name="beamWidth">the search beam width for graph construction</param>
    /// <param name="scorerSupplier">provides vector similarity scoring</param>
    /// <param name="abortCheck">optional check polled during graph construction, i.e. while copying,
    /// repairing and rebalancing the initializer graph and before each node insertion; may throw
    /// <c>Lucene.Index.MergePolicy.MergeAbortedException</c> to abort the build when
    /// the surrounding merge has been aborted, or null</param>
    /// <returns>a fully initialized on-heap HNSW graph</returns>
    /// <exception cref="IOException">if an I/O error occurs during graph initialization</exception>
    public static OnHeapHnswGraph InitGraph(HnswGraph initializerGraph, int[] newOrdMap, int totalNumberOfVectors, int beamWidth, IRandomVectorScorerSupplier scorerSupplier, IORunnable abortCheck)
    {
        InitializedHnswGraphBuilder builder = FromGraph(scorerSupplier, beamWidth, randSeed, initializerGraph, newOrdMap, null, totalNumberOfVectors, abortCheck);
        return builder.GetGraph();
    }

    /// <summary>
    /// Same as <see cref="InitGraph(HnswGraph, int[], int, int, IRandomVectorScorerSupplier, IORunnable)"/>
    /// but without an abort check.
    /// </summary>
    public static OnHeapHnswGraph InitGraph(HnswGraph initializerGraph, int[] newOrdMap, int totalNumberOfVectors, int beamWidth, IRandomVectorScorerSupplier scorerSupplier)
    {
        return InitGraph(initializerGraph, newOrdMap, totalNumberOfVectors, beamWidth, scorerSupplier, null);
    }

    private InitializedHnswGraphBuilder(IRandomVectorScorerSupplier scorerSupplier, int beamWidth, long seed, OnHeapHnswGraph initializedGraph, BitSet initializedNodes) : base(scorerSupplier, beamWidth, seed, initializedGraph)
    {
        this.initializedNodes = initializedNodes;
        this.seed = seed;
    }

    /// <summary>
    /// Prunes deleted nodes and edges from the initializer graph without repairing or rebalancing it,
    /// returning the pruned graph plus the state a caller needs to run those phases itself.
    /// </summary>
    /// <param name = "scorerSupplier">provides vector similarity scoring for graph operations</param>
    /// <param name = "beamWidth">the search beam width for graph construction</param>
    /// <param name = "initializerGraph">the source graph to prune</param>
    /// <param name = "newOrdMap">maps old ordinals to new ordinals; -1 indicates deleted documents</param>
    /// <param name = "totalNumberOfVectors">the total number of vectors in the merged graph</param>
    /// <param name = "abortCheck">optional check invoked during pruning; may be null</param>
    /// <returns>the pruned graph and its deferred repair/rebalance state</returns>
    /// <exception cref = "IOException">if an I/O error occurs while pruning</exception>
    internal static PrunedGraph PruneGraph(IRandomVectorScorerSupplier scorerSupplier, int beamWidth, HnswGraph initializerGraph, int[] newOrdMap, int totalNumberOfVectors, IORunnable abortCheck)
    {
        InitializedHnswGraphBuilder builder = new InitializedHnswGraphBuilder(scorerSupplier, beamWidth, randSeed, new OnHeapHnswGraph(initializerGraph.MaxConn(), totalNumberOfVectors), null);
        if (abortCheck != null)
        {
            builder.SetAbortCheck(abortCheck);
        }

        IntsRef[] disconnectedNodesByLevel = builder.CopyAndPruneGraphStructure(initializerGraph, newOrdMap);
        return new PrunedGraph(builder, disconnectedNodesByLevel, builder.hasDeletes);
    }

    /// <summary>
    /// A pruned graph and the state needed to repair and rebalance it, as produced by <see cref="PruneGraph"/>. Repair and rebalance are deferred so a caller can parallelize the repair phase;
    /// the builder is retained because the serial rebalance runs on it.
    /// </summary>
    internal record PrunedGraph(InitializedHnswGraphBuilder builder, IntsRef[] disconnectedNodesByLevel, bool hasDeletes)
    {
        internal virtual OnHeapHnswGraph Graph()
        {
            return builder.GetGraph();
        }

        internal virtual int NumLevels()
        {
            return disconnectedNodesByLevel.Length;
        }
    }

    /// <summary>
    /// Initializes the graph from the provided initializer graph through a three-phase process:
    ///
    /// <list type="number">
    /// <item><description>Copy the graph structure with ordinal remapping, identifying disconnected nodes</description></item>
    /// <item><description>If deletions occurred, repair disconnected nodes by finding additional neighbors</description></item>
    /// <item><description>If deletions occurred, rebalance the graph hierarchy to maintain proper level
    ///       distribution</description></item>
    /// </list>
    /// </summary>
    /// <param name="initializerGraph">the source graph to copy from</param>
    /// <param name="newOrdMap">ordinal mapping from old to new ordinals</param>
    /// <exception cref="IOException">if an I/O error occurs during initialization</exception>
    private void InitializeFromGraph(HnswGraph initializerGraph, int[] newOrdMap)
    {
        hasDeletes = false;
        // Phase 1: Copy structure and identify nodes that lost too many neighbors
        IntsRef[] disconnectedNodesByLevel = CopyAndPruneGraphStructure(initializerGraph, newOrdMap);
        // Repair graph if it has deletes
        if (hasDeletes)
        {
            // Phase 2: Repair nodes with insufficient connections
            RepairDisconnectedNodes(disconnectedNodesByLevel, initializerGraph.NumLevels());
            // Phase 3: Rebalance graph to maintain proper level distribution
            RebalanceGraph();
        }
    }

    /// <summary>
    /// <para>
    /// Copies the surviving graph structure while pruning deleted nodes and edges and applying ordinal
    /// remapping.
    /// </para>
    /// <para>
    /// Deleted neighbors show up as -1 in newOrdMap and are dropped. A node that loses any this way
    /// is flagged for repair when it crosses one of the two thresholds (<see cref="DISCONNECTED_NODE_FACTOR"/> and <see cref="CUMULATIVE_DEGREE_FLOOR_FACTOR"/>); flagged nodes are
    /// repaired afterwards.
    /// </para>
    /// <para>
    /// <b>Example:</b> at level 0 with <c>M=16</c> (budget <c>2*M = 32</c>), a node that kept 16
    /// of 20 neighbors is flagged by the per-merge check (<c>16/20 = 0.8 &lt; DISCONNECTED_NODE_FACTOR = 0.85</c>); a node that has drifted to 15 neighbors is flagged by the
    /// cumulative check (<c>15 &lt; 32 * CUMULATIVE_DEGREE_FLOOR_FACTOR = 16</c>) even if it lost only
    /// one this merge.
    /// </para>
    /// </summary>
    /// <param name="initializerGraph">the source graph to copy from</param>
    /// <param name="newOrdMap">maps old ordinals to new ordinals; -1 indicates deleted documents</param>
    /// <returns>disconnected node ordinals by level; a null entry means no nodes need repair at that
    /// level</returns>
    /// <exception cref="IOException">if an I/O error occurs during graph traversal</exception>
    private IntsRef[] CopyAndPruneGraphStructure(HnswGraph initializerGraph, int[] newOrdMap)
    {
        int numLevels = initializerGraph.NumLevels();
        levelToNodes = new IntArrayList[numLevels];
        IntsRef[] disconnectedNodesByLevel = new IntsRef[numLevels];
        for (int level = numLevels - 1; level >= 0; level--)
        {
            levelToNodes[level] = new IntArrayList();
            IntsRefBuilder disconnectedNodes = null;
            HnswGraph.NodesIterator it = initializerGraph.GetNodesOnLevel(level);
            while (it.HasNext())
            {
                MaybeAbort();
                int oldOrd = it.NextInt();
                int newOrd = newOrdMap[oldOrd];
                // Skip deleted documents (mapped to -1)
                if (newOrd == -1)
                {
                    hasDeletes = true;
                    continue;
                }

                hnsw.AddNode(level, newOrd);
                levelToNodes[level].Add(newOrd);
                hnsw.TrySetNewEntryNode(newOrd, level);
                // Ahead of Java: #16956, the scorer is not told about the node, because copying does not score
                // Copy neighbors
                NeighborArray newNeighbors = hnsw.GetNeighbors(level, newOrd);
                initializerGraph.Seek(level, oldOrd);
                int oldNeighbourCount = 0;
                for (int oldNeighbor = initializerGraph.NextNeighbor(); oldNeighbor != NO_MORE_DOCS; oldNeighbor = initializerGraph.NextNeighbor())
                {
                    oldNeighbourCount++;
                    int newNeighbor = newOrdMap[oldNeighbor];
                    // Only add neighbors that weren't deleted
                    if (newNeighbor != -1)
                    {
                        newNeighbors.AddOutOfOrder(newNeighbor, float.NaN);
                    }
                }

                // Flag a node that lost neighbors and crossed either disconnection threshold.
                int maxConnOnLevel = newNeighbors.MaxSize() - 1; // M on upper levels, 2*M on level 0
                if (newNeighbors.Size() < oldNeighbourCount * DISCONNECTED_NODE_FACTOR || (newNeighbors.Size() < oldNeighbourCount && newNeighbors.Size() < maxConnOnLevel * CUMULATIVE_DEGREE_FLOOR_FACTOR))
                {
                    if (disconnectedNodes == null)
                    {
                        disconnectedNodes = new IntsRefBuilder();
                    }

                    disconnectedNodes.Append(newOrd);
                }
            }

            if (disconnectedNodes != null)
            {
                disconnectedNodesByLevel[level] = disconnectedNodes.Get();
            }
        }

        return disconnectedNodesByLevel;
    }

    /// <summary>
    /// Repairs disconnected nodes at all levels by finding additional neighbors to restore
    /// connectivity.
    /// </summary>
    /// <param name = "disconnectedNodesByLevel">disconnected node ordinals by level; a null entry means no
    /// nodes need repair at that level</param>
    /// <param name = "numLevels">total number of levels in the graph hierarchy</param>
    /// <exception cref = "IOException">if an I/O error occurs during repair operations</exception>
    private void RepairDisconnectedNodes(IntsRef[] disconnectedNodesByLevel, int numLevels)
    {
        for (int level = numLevels - 1; level >= 0; level--)
        {
            IntsRef disconnectedNodes = disconnectedNodesByLevel[level];
            if (disconnectedNodes != null)
            {
                FixDisconnectedNodes(disconnectedNodes, level, scorer);
            }
        }
    }

    /// <summary>
    /// <para>
    /// Rebalances the graph hierarchy by promoting nodes from lower levels to higher levels to
    /// maintain the expected exponential decay in level sizes according to the HNSW probabilistic
    /// model.
    /// </para>
    /// <para>
    /// The expected number of nodes at each level follows the formula: <br/>
    /// <c>maxNodesAtLevel = totalNodes * (1/M)^level</c>
    /// </para>
    /// <para>
    /// For each level that has fewer nodes than expected, this method randomly promotes nodes from
    /// the level below with probability 1/M until the target count is reached.
    /// </para>
    /// <para>
    /// This rebalancing is necessary during merging graph where deletions may have disrupted the
    /// proper hierarchical distribution, which could degrade semantic matches quality.
    /// </para>
    /// </summary>
    /// <exception cref="IOException">if an I/O error occurs during node promotion</exception>
    internal void RebalanceGraph()
    {
        SplittableRandom random = new SplittableRandom(seed);
        int size = hnsw.Size();
        double invMaxConn = 1.0 / M;
        // Process each level starting from level 1 (level 0 always contains all nodes)
        for (int level = 1; ; level++)
        {
            // Calculate expected number of nodes at this level
            int maxNodesAtLevel = (int)(size * Math.Pow(invMaxConn, level));
            // Stop when expected nodes drops to zero
            if (maxNodesAtLevel <= 0)
                break;
            int currentNodesAtLevel = 0;
            // Expand levelToNodes array if we need to create new levels
            if (level >= levelToNodes.Length)
            {
                levelToNodes = ArrayUtil.GrowExact(levelToNodes, level + 1);
                levelToNodes[level] = new IntArrayList();
            }
            else
            {
                currentNodesAtLevel = levelToNodes[level].Count();
            }

            // Skip if this level already has enough nodes
            if (currentNodesAtLevel >= maxNodesAtLevel)
                continue;
            // Randomly promote nodes from the level below
            IEnumerator<IntCursor> it = levelToNodes[level - 1].GetEnumerator();
            while (it.MoveNext() && currentNodesAtLevel < maxNodesAtLevel)
            {
                int node = it.Current.value;
                // Promote with probability 1/M, matching HNSW's level assignment distribution
                if (random.NextDouble() < invMaxConn && !hnsw.NodeExistAtLevel(level, node))
                {
                    MaybeAbort();
                    scorer.SetScoringOrdinal(node);
                    hnsw.AddNode(level, node);
                    // If this is the first node at this level, try to make it the entry point
                    if (currentNodesAtLevel == 0)
                    {
                        hnsw.TryPromoteNewEntryNode(node, level, hnsw.NumLevels() - 1);
                    }
                    else
                    {
                        // Add connections for non-first nodes
                        AddConnections(node, level, scorer);
                    }

                    levelToNodes[level].Add(node);
                    currentNodesAtLevel++;
                }
            }
        }
    }

    public override void AddGraphNode(int node)
    {
        if (initializedNodes[node])
        {
            return;
        }

        base.AddGraphNode(node);
    }
}
