using static Org.Apache.Lucene.Search.DocIdSetIterator;
using Org.Apache.Lucene.Util;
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

namespace Org.Apache.Lucene.Util.Hnsw;
public sealed class InitializedHnswGraphBuilder : HnswGraphBuilder
{
    /// <summary>
    /// Create a new HnswGraphBuilder that is initialized with the provided HnswGraph.
    /// </summary>
    /// <param name = "scorerSupplier">the scorer to use for vectors</param>
    /// <param name = "M">the number of connections to keep per node</param>
    /// <param name = "beamWidth">the number of nodes to explore in the search</param>
    /// <param name = "seed">the seed for the random number generator</param>
    /// <param name = "initializerGraph">the graph to initialize the new graph builder</param>
    /// <param name = "newOrdMap">a mapping from the old node ordinal to the new node ordinal</param>
    /// <param name = "initializedNodes">a bitset of nodes that are already initialized in the initializerGraph</param>
    /// <param name = "totalNumberOfVectors">the total number of vectors in the new graph, this should include
    ///     all vectors expected to be added to the graph in the future</param>
    /// <returns>a new HnswGraphBuilder that is initialized with the provided HnswGraph</returns>
    /// <exception cref = "IOException">when reading the graph fails</exception>
    public static InitializedHnswGraphBuilder FromGraph(RandomVectorScorerSupplier scorerSupplier, int M, int beamWidth, long seed, HnswGraph initializerGraph, int[] newOrdMap, Org.Apache.Lucene.Util.BitSet initializedNodes, int totalNumberOfVectors)
    {
        return new InitializedHnswGraphBuilder(scorerSupplier, M, beamWidth, seed, InitGraph(M, initializerGraph, newOrdMap, totalNumberOfVectors), initializedNodes);
    }

    public static OnHeapHnswGraph InitGraph(int M, HnswGraph initializerGraph, int[] newOrdMap, int totalNumberOfVectors)
    {
        OnHeapHnswGraph hnsw = new OnHeapHnswGraph(M, totalNumberOfVectors);
        for (int level = initializerGraph.NumLevels() - 1; level >= 0; level--)
        {
            HnswGraph.NodesIterator it = initializerGraph.GetNodesOnLevel(level);
            while (it.HasNext())
            {
                int oldOrd = it.NextInt();
                int newOrd = newOrdMap[oldOrd];
                hnsw.AddNode(level, newOrd);
                hnsw.TrySetNewEntryNode(newOrd, level);
                NeighborArray newNeighbors = hnsw.GetNeighbors(level, newOrd);
                initializerGraph.Seek(level, oldOrd);
                for (int oldNeighbor = initializerGraph.NextNeighbor(); oldNeighbor != NO_MORE_DOCS; oldNeighbor = initializerGraph.NextNeighbor())
                {
                    int newNeighbor = newOrdMap[oldNeighbor];
                    // we will compute these scores later when we need to pop out the non-diverse nodes
                    newNeighbors.AddOutOfOrder(newNeighbor, Float.NaN);
                }
            }
        }

        return hnsw;
    }

    private readonly Org.Apache.Lucene.Util.BitSet initializedNodes;
    public InitializedHnswGraphBuilder(RandomVectorScorerSupplier scorerSupplier, int M, int beamWidth, long seed, OnHeapHnswGraph initializedGraph, Org.Apache.Lucene.Util.BitSet initializedNodes) : base(scorerSupplier, M, beamWidth, seed, initializedGraph)
    {
        this.initializedNodes = initializedNodes;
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