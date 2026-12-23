using static Lucene.Search.DocIdSetIterator;
using Lucene.Internal.Hppc;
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
public sealed class InitializedHnswGraphBuilder : HnswGraphBuilder
{
    /// <summary>
    /// Tracks which nodes have already been initialized from the source graph. These nodes will be
    /// skipped during subsequent {@link #addGraphNode(int)} calls to avoid duplicate processing.
    /// </summary>
    private readonly Lucene.Util.BitSet initializedNodes;
    /// <summary>
    /// Maps each level in the graph hierarchy to the list of node ordinals present at that level. Used
    /// during graph rebalancing to identify candidates for promotion to higher levels.
    /// </summary>
    private IntArrayList[] levelToNodes;
    /// <summary>
    /// The threshold factor for determining if a node is disconnected. A node is considered
    /// disconnected if its new neighbor count is less than {@code (old neighbor count *
    /// DISCONNECTED_NODE_FACTOR)}.
    /// 
    /// <p>This helps identify nodes that have lost a significant portion of their neighbors (typically
    /// due to document deletions) and need additional connections to maintain graph connectivity and
    /// search performance.
    /// </summary>
    private readonly double DISCONNECTED_NODE_FACTOR = 0.85;

    /// <summary>
    /// The cumulative disconnection threshold. A node is disconnected when its out-degree falls below
    /// this fraction of the level's connection budget ({@code M} on upper levels, {@code 2*M} at level
    /// 0). Because the budget is fixed, the check holds a node to the same target on every merge, so
    /// it catches out-degree that drifts down gradually across many merges rather than in a single
    /// one.
    /// </summary>
    private readonly double CUMULATIVE_DEGREE_FLOOR_FACTOR = 0.5;

    // Tracks if the graph has deletes
    private bool hasDeletes = false;
    /// <summary>
    /// Creates an initialized HNSW graph builder from an existing graph.
    /// 
    /// <p>This factory method constructs a new graph builder, initializes it with the structure from
    /// the provided graph (applying ordinal remapping), and returns the builder ready for additional
    /// operations.
    /// </summary>
    /// <param name = "scorerSupplier">provides vector similarity scoring for graph operations</param>
    /// <param name = "beamWidth">the search beam width for finding neighbors during graph construction</param>
    /// <param name = "seed">random seed for level assignment and node promotion during rebalancing</param>
    /// <param name = "initializerGraph">the source graph to copy structure from</param>
    /// <param name = "newOrdMap">maps old ordinals in the initializer graph to new ordinals in the merged
    ///     graph; -1 indicates a deleted document that should be skipped</param>
    /// <param name = "initializedNodes">bit set marking which nodes are already initialized (can be null if not
    ///     tracking)</param>
    /// <param name = "totalNumberOfVectors">the total number of vectors in the merged graph (used for
    ///     pre-allocation)</param>
    /// <param name = "abortCheck">optional check polled during graph construction, i.e. while copying,
    /// repairing and rebalancing the initializer graph and before each node insertion; may throw
    /// {@link org.apache.lucene.index.MergePolicy.MergeAbortedException} to abort the build when
    /// the surrounding merge has been aborted, or null</param>
    /// <returns>a new builder initialized with the provided graph structure</returns>
    /// <exception cref = "IOException">if an I/O error occurs during graph initialization</exception>
    public static InitializedHnswGraphBuilder FromGraph(RandomVectorScorerSupplier scorerSupplier, int beamWidth, long seed, HnswGraph initializerGraph, int[] newOrdMap, Lucene.Util.BitSet initializedNodes, int totalNumberOfVectors, IORunnable abortCheck)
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
    /// Same as {@link #fromGraph(RandomVectorScorerSupplier, int, long, HnswGraph, int[], BitSet, int,
    /// IORunnable)} but without an abort check.
    /// </summary>
    public static InitializedHnswGraphBuilder FromGraph(RandomVectorScorerSupplier scorerSupplier, int beamWidth, long seed, HnswGraph initializerGraph, int[] newOrdMap, Lucene.Util.BitSet initializedNodes, int totalNumberOfVectors)
    {
        return FromGraph(scorerSupplier, beamWidth, seed, initializerGraph, newOrdMap, initializedNodes, totalNumberOfVectors, null);
    }

    /// <summary>
    /// Convenience method to create a fully initialized on-heap HNSW graph without tracking
    /// initialized nodes. This is useful when you just need the resulting graph structure without
    /// planning to add additional nodes incrementally.
    /// </summary>
    /// <param name = "initializerGraph">the source graph to copy structure from</param>
    /// <param name = "newOrdMap">maps old ordinals to new ordinals; -1 indicates deleted documents</param>
    /// <param name = "totalNumberOfVectors">the total number of vectors in the merged graph</param>
    /// <param name = "beamWidth">the search beam width for graph construction</param>
    /// <param name = "scorerSupplier">provides vector similarity scoring</param>
    /// <param name = "abortCheck">optional check polled during graph construction, i.e. while copying,
    /// repairing and rebalancing the initializer graph and before each node insertion; may throw
    /// {@link org.apache.lucene.index.MergePolicy.MergeAbortedException} to abort the build when
    /// the surrounding merge has been aborted, or null</param>
    /// <returns>a fully initialized on-heap HNSW graph</returns>
    /// <exception cref = "IOException">if an I/O error occurs during graph initialization</exception>
    public static OnHeapHnswGraph InitGraph(HnswGraph initializerGraph, int[] newOrdMap, int totalNumberOfVectors, int beamWidth, RandomVectorScorerSupplier scorerSupplier, IORunnable abortCheck)
    {
        InitializedHnswGraphBuilder builder = FromGraph(scorerSupplier, beamWidth, randSeed, initializerGraph, newOrdMap, null, totalNumberOfVectors, abortCheck);
        return builder.GetGraph();
    }

    /// <summary>
    /// Same as {@link #initGraph(HnswGraph, int[], int, int, RandomVectorScorerSupplier, IORunnable)}
    /// but without an abort check.
    /// </summary>
    public static OnHeapHnswGraph InitGraph(HnswGraph initializerGraph, int[] newOrdMap, int totalNumberOfVectors, int beamWidth, RandomVectorScorerSupplier scorerSupplier)
    {
        return InitGraph(initializerGraph, newOrdMap, totalNumberOfVectors, beamWidth, scorerSupplier, null);
    }

    private InitializedHnswGraphBuilder(RandomVectorScorerSupplier scorerSupplier, int beamWidth, long seed, OnHeapHnswGraph initializedGraph, Lucene.Util.BitSet initializedNodes) : base(scorerSupplier, beamWidth, seed, initializedGraph)
    {
        this.initializedNodes = initializedNodes;
    }

    /// <summary>
    /// Initializes the graph from the provided initializer graph through a three-phase process:
    /// 
    /// <ol>
    ///   <li>Copy the graph structure with ordinal remapping, identifying disconnected nodes
    ///   <li>If deletions occurred, repair disconnected nodes by finding additional neighbors
    ///   <li>If deletions occurred, rebalance the graph hierarchy to maintain proper level
    ///       distribution
    /// </ol>
    /// </summary>
    /// <param name = "initializerGraph">the source graph to copy from</param>
    /// <param name = "newOrdMap">ordinal mapping from old to new ordinals</param>
    /// <exception cref = "IOException">if an I/O error occurs during initialization</exception>
    private void InitializeFromGraph(HnswGraph initializerGraph, int[] newOrdMap)
    {
        hasDeletes = false;
        // Phase 1: Copy structure and identify nodes that lost too many neighbors
        Dictionary<int, IList<int>> disconnectedNodesByLevel = CopyGraphStructure(initializerGraph, newOrdMap);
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
    /// Copies the graph structure from the initializer graph, applying ordinal remapping and
    /// identifying nodes that have lost neighbors.
    /// 
    /// <p>Deleted neighbors show up as -1 in newOrdMap and are dropped. A node that loses any this way
    /// is flagged for repair when it crosses one of the two thresholds ({@link
    /// #DISCONNECTED_NODE_FACTOR} and {@link #CUMULATIVE_DEGREE_FLOOR_FACTOR}); flagged nodes are
    /// repaired afterwards.
    /// 
    /// <p><b>Example:</b> at level 0 with {@code M=16} (budget {@code 2*M = 32}), a node that kept 16
    /// of 20 neighbors is flagged by the per-merge check ({@code 16/20 = 0.8 <
    /// DISCONNECTED_NODE_FACTOR = 0.85}); a node that has drifted to 15 neighbors is flagged by the
    /// cumulative check ({@code 15 < 32 * CUMULATIVE_DEGREE_FLOOR_FACTOR = 16}) even if it lost only
    /// one this merge.
    /// </summary>
    /// <param name = "initializerGraph">the source graph to copy from</param>
    /// <param name = "newOrdMap">maps old ordinals to new ordinals; -1 indicates deleted documents</param>
    /// <returns>map of level to list of disconnected node ordinals at that level</returns>
    /// <exception cref = "IOException">if an I/O error occurs during graph traversal</exception>
    private Dictionary<int, IList<int>> CopyGraphStructure(HnswGraph initializerGraph, int[] newOrdMap)
    {
        int numLevels = initializerGraph.NumLevels();
        levelToNodes = new IntArrayList[numLevels];
        Dictionary<int, IList<int>> disconnectedNodesByLevel = new Dictionary<int, IList<int>>(numLevels);
        for (int level = numLevels - 1; level >= 0; level--)
        {
            levelToNodes[level] = new IntArrayList();
            IList<int> disconnectedNodes = new List<int>();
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
                scorer.SetScoringOrdinal(newOrd);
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
                    disconnectedNodes.Add(newOrd);
                }
            }

            disconnectedNodesByLevel.Put(level, disconnectedNodes);
        }

        return disconnectedNodesByLevel;
    }

    /// <summary>
    /// Repairs disconnected nodes at all levels by finding additional neighbors to restore
    /// connectivity.
    /// </summary>
    /// <param name = "disconnectedNodesByLevel">map of level to disconnected nodes at that level</param>
    /// <param name = "numLevels">total number of levels in the graph hierarchy</param>
    /// <exception cref = "IOException">if an I/O error occurs during repair operations</exception>
    private void RepairDisconnectedNodes(Dictionary<int, IList<int>> disconnectedNodesByLevel, int numLevels)
    {
        for (int level = numLevels - 1; level >= 0; level--)
        {
            FixDisconnectedNodes(disconnectedNodesByLevel[level], level, scorer);
        }
    }

    /// <summary>
    /// Fixes disconnected nodes at a specific level by performing graph searches from their existing
    /// neighbors to find additional connections.
    /// 
    /// <p>For each disconnected node:
    /// 
    /// <ol>
    ///   <li>Use existing neighbors as entry points for graph search
    ///   <li>Search the level to find candidate neighbors
    ///   <li>Add diverse neighbors using the HNSW heuristic selection algorithm
    /// </ol>
    /// 
    /// <p>If a node has no neighbors at all, it cannot be repaired at this level and will rely on the
    /// rebalancing phase.
    /// </summary>
    /// <param name = "disconnectedNodes">list of node ordinals that need additional neighbors</param>
    /// <param name = "level">the level at which to repair connections</param>
    /// <param name = "scorer">vector similarity scorer for distance calculations</param>
    /// <exception cref = "IOException">if an I/O error occurs during search operations</exception>
    private void FixDisconnectedNodes(IList<int> disconnectedNodes, int level, UpdateableRandomVectorScorer scorer)
    {
        if (disconnectedNodes.IsEmpty())
            return;
        int beamWidth = beamCandidates.K();
        GraphBuilderKnnCollector candidates = new GraphBuilderKnnCollector(beamWidth);
        NeighborArray scratchArray = new NeighborArray(beamWidth, false);
        foreach (int node in disconnectedNodes)
        {
            MaybeAbort();
            scorer.SetScoringOrdinal(node);
            NeighborArray existingNeighbors = hnsw.GetNeighbors(level, node);
            // Only repair if node has at least one neighbor to use as entry point
            if (existingNeighbors.Size() > 0)
            {
                // Use all existing neighbors as entry points for search
                int[] entryPoints = new int[existingNeighbors.Size()];
                Array.Copy(existingNeighbors.Nodes(), 0, entryPoints, 0, existingNeighbors.Size());
                // Search from entry points to find candidate neighbors
                graphSearcher.SearchLevel(candidates, scorer, level, entryPoints, hnsw, null);
                PopToScratch(candidates, scratchArray);
                // Add diverse neighbors using HNSW heuristic (prunes similar neighbors)
                AddDiverseNeighbors(level, node, scratchArray, scorer, true);
            }
            else
            {
                // Node has no nighbors, add connections from scratch
                AddConnections(node, level, scorer);
            }

            // Clear for next iteration
            scratchArray.Clear();
            candidates.Clear();
        }
    }

    /// <summary>
    /// Rebalances the graph hierarchy by promoting nodes from lower levels to higher levels to
    /// maintain the expected exponential decay in level sizes according to the HNSW probabilistic
    /// model.
    /// 
    /// <p>The expected number of nodes at each level follows the formula: <br>
    /// {@code maxNodesAtLevel = totalNodes * (1/M)^level}
    /// 
    /// <p>For each level that has fewer nodes than expected, this method randomly promotes nodes from
    /// the level below with probability 1/M until the target count is reached.
    /// 
    /// <p>This rebalancing is necessary during merging graph where deletions may have disrupted the
    /// proper hierarchical distribution, which could degrade semantic matches quality.
    /// </summary>
    /// <exception cref = "IOException">if an I/O error occurs during node promotion</exception>
    private void RebalanceGraph()
    {
        SplittableRandom random = new SplittableRandom();
        int size = hnsw.Size();
        double invMaxConn = 1.0 / M;
        // Process each level starting from level 1 (level 0 always contains all nodes)
        for (int level = 1;; level++)
        {
            // Calculate expected number of nodes at this level
            int maxNodesAtLevel = (int)((size * Math.Pow(invMaxConn, level)));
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

    /// <summary>
    /// Adds connections for an existing node at a specific level in the graph hierarchy.
    /// 
    /// <p>The process involves:
    /// 
    /// <ol>
    ///   <li>Navigate down from the top level to find the closest node at the target level
    ///   <li>Perform a full search at the target level to find neighbors
    ///   <li>Add diverse neighbors using the HNSW heuristic selection
    /// </ol>
    /// </summary>
    /// <param name = "node">the node ordinal to add connections for</param>
    /// <param name = "targetLevel">the level to add connections at</param>
    /// <param name = "scorer">vector similarity scorer for distance calculations</param>
    /// <exception cref = "IOException">if an I/O error occurs during search or neighbor addition</exception>
    private void AddConnections(int node, int targetLevel, UpdateableRandomVectorScorer scorer)
    {
        int beamWidth = beamCandidates.K();
        GraphBuilderKnnCollector candidates = new GraphBuilderKnnCollector(beamWidth);
        int[] eps = new[]
        {
            hnsw.EntryNode()
        };
        // Navigate down from top to target level, greedily moving toward the new node
        for (int level = hnsw.NumLevels() - 1; level > targetLevel; level--)
        {
            graphSearcher.SearchLevel(candidates, scorer, level, eps, hnsw, null);
            eps[0] = candidates.PopNode();
            candidates.Clear();
        }

        // Perform full search at target level to find neighbors
        graphSearcher.SearchLevel(candidates, scorer, targetLevel, eps, hnsw, null);
        NeighborArray scratchArray = new NeighborArray(beamWidth, false);
        PopToScratch(candidates, scratchArray);
        // Add diverse neighbors and establish bidirectional connections
        AddDiverseNeighbors(targetLevel, node, scratchArray, scorer, true);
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
