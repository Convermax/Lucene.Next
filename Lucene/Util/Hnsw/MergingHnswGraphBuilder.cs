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
public sealed class MergingHnswGraphBuilder : HnswGraphBuilder
{
    private readonly HnswGraph[] graphs;
    private readonly int[][] ordMaps;
    private readonly Lucene.Util.BitSet initializedNodes;
    private MergingHnswGraphBuilder(RandomVectorScorerSupplier scorerSupplier, int beamWidth, long seed, OnHeapHnswGraph initializedGraph, HnswGraph[] graphs, int[][] ordMaps, Lucene.Util.BitSet initializedNodes) : base(scorerSupplier, beamWidth, seed, initializedGraph)
    {
        this.graphs = graphs;
        this.ordMaps = ordMaps;
        this.initializedNodes = initializedNodes;
    }

    /// <summary>
    /// Create a new HnswGraphBuilder that is initialized with the provided HnswGraph.
    /// </summary>
    /// <param name = "scorerSupplier">the scorer to use for vectors</param>
    /// <param name = "beamWidth">the number of nodes to explore in the search</param>
    /// <param name = "seed">the seed for the random number generator</param>
    /// <param name = "graphs">the graphs to merge</param>
    /// <param name = "ordMaps">the ordinal maps for the graphs</param>
    /// <param name = "totalNumberOfVectors">the total number of vectors in the new graph, this should include
    ///     all vectors expected to be added to the graph in the future</param>
    /// <param name = "initializedNodes">the nodes will be initialized through the merging, if null, all nodes
    ///     should be already initialized after {@link #updateGraph(HnswGraph, int[])} being called</param>
    /// <param name = "abortCheck">optional check invoked during the graph-join initialization/repair of the
    /// base graph; may throw {@link org.apache.lucene.index.MergePolicy.MergeAbortedException} to
    /// abort a cancelled merge promptly rather than only during subsequent node insertion, or null</param>
    /// <returns>a new HnswGraphBuilder that is initialized with the provided HnswGraph</returns>
    /// <exception cref = "IOException">when reading the graph fails</exception>
    public static MergingHnswGraphBuilder FromGraphs(RandomVectorScorerSupplier scorerSupplier, int beamWidth, long seed, HnswGraph[] graphs, int[][] ordMaps, int totalNumberOfVectors, Lucene.Util.BitSet initializedNodes, IORunnable abortCheck)
    {
        OnHeapHnswGraph graph = InitializedHnswGraphBuilder.InitGraph(graphs[0], ordMaps[0], totalNumberOfVectors, beamWidth, scorerSupplier, abortCheck);
        return new MergingHnswGraphBuilder(scorerSupplier, beamWidth, seed, graph, graphs, ordMaps, initializedNodes);
    }

    /// <summary>
    /// Same as {@link #fromGraphs(RandomVectorScorerSupplier, int, long, HnswGraph[], int[][], int,
    /// BitSet, IORunnable)} but without an abort check.
    ///
    /// <p>This parameter-less overload is kept deliberately so the abort-check change stays purely
    /// additive: existing call sites keep compiling unchanged, which keeps the backport to 10.5
    /// minimal. New callers should prefer the {@code abortCheck} overload so a cancelled merge can be
    /// aborted during the graph-join initialization/repair phase.
    /// </summary>
    public static MergingHnswGraphBuilder FromGraphs(RandomVectorScorerSupplier scorerSupplier, int beamWidth, long seed, HnswGraph[] graphs, int[][] ordMaps, int totalNumberOfVectors, Lucene.Util.BitSet initializedNodes)
    {
        return FromGraphs(scorerSupplier, beamWidth, seed, graphs, ordMaps, totalNumberOfVectors, initializedNodes, null);
    }

    public override OnHeapHnswGraph Build(int maxOrd)
    {
        if (frozen)
        {
            throw new InvalidOperationException("This HnswGraphBuilder is frozen and cannot be updated");
        }

        long startTimeNs = DummySystem.NanoTime();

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
            double elapsedMs = (DummySystem.NanoTime() - startTimeNs) / 1_000_000.0;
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
        DummyArrays.Sort(nodes);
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
