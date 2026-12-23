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
public sealed class OnHeapHnswGraph : HnswGraph, Accountable
{
    // shallow estimate of the statically used on-heap memory.
    private static readonly long RAM_BYTES_USED = RamUsageEstimator.ShallowSizeOfInstance(typeof(OnHeapHnswGraph));
    private static readonly int INIT_SIZE = 128;
    private readonly AtomicReference<EntryNodeRecord> entryNode;
    // the internal graph representation where the first dimension is node id and second dimension is
    // level
    // e.g. graph[1][2] is all the neighbours of node 1 at level 2
    private NeighborArray[][] graph;
    // essentially another 2d map in which the first dimension is level and second dimension is node
    // id, this is only generated on demand when there's someone calling getNodeOnLevel on a
    // non-zero level
    private IntArrayList[] levelToNodes;
    private int lastFreezeSize; // remember the size we are at last time to freeze the graph and generate
    // levelToNodes
    private readonly AtomicInt32 size = new AtomicInt32(0); // graph size, which is number of nodes in level 0
    private readonly AtomicInt32 maxNodeId = new AtomicInt32(-1);
    // neighbour array size at non-zero level
    private readonly int nsize;
    // neighbour array size at zero level
    private readonly int nsize0;
    private readonly bool noGrowth; // if an initial size is passed in, we don't expect the graph to grow itself
    // KnnGraphValues iterator members
    private int upto;
    private NeighborArray cur;
    private readonly LongAdder graphRamBytesUsed = new LongAdder();
    /// <summary>
    /// ctor
    /// </summary>
    /// <param name = "numNodes">number of nodes that will be added to this graph, passing in -1 means unbounded
    ///     while passing in a non-negative value will lock the whole graph and disable the graph from
    ///     growing itself (you cannot add a node with id >= numNodes)</param>
    internal OnHeapHnswGraph(int M, int numNodes)
    {
        this.entryNode = new AtomicReference<EntryNodeRecord>(new EntryNodeRecord(-1, 1));
        // Neighbours' size on upper levels (nsize) and level 0 (nsize0)
        // We allocate extra space for neighbours, but then prune them to keep allowed maximum
        this.nsize = M + 1;
        this.nsize0 = (M * 2 + 1);
        noGrowth = numNodes != -1;
        if (noGrowth == false)
        {
            numNodes = INIT_SIZE;
        }

        this.graph = new NeighborArray[numNodes][];
        this.graphRamBytesUsed.Add(RAM_BYTES_USED + RamUsageEstimator.ShallowSizeOf(graph));
    }

    /// <summary>
    /// Returns the {@link NeighborArray} connected to the given node.
    /// </summary>
    /// <param name = "level">level of the graph</param>
    /// <param name = "node">the node whose neighbors are returned, represented as an ordinal on the level 0.</param>
    public NeighborArray GetNeighbors(int level, int node)
    {
        if (Asserts.Enabled && !(node < graph.Length))
            throw new InvalidOperationException("node<graph.length");
        if (Asserts.Enabled && !(level < graph[node].Length))
            throw new InvalidOperationException("level=" + level + ", node " + node + " has only " + graph[node].Length + " levels for graph " + this);
        if (Asserts.Enabled && !(graph[node][level] != null))
            throw new InvalidOperationException("node=" + node + ", level=" + level);
        return graph[node][level];
    }

    public override int Size()
    {
        return size.Get();
    }

    /// <summary>
    /// When we initialize from another graph, the max node id is different from {@link #size()},
    /// because we will add nodes out of order, such that we need two method for each
    /// </summary>
    /// <returns>max node id (inclusive)</returns>
    public override int MaxNodeId()
    {
        if (noGrowth)
        {
            // we know the eventual graph size and the graph can possibly
            // being concurrently modified
            return graph.Length - 1;
        }
        else
        {
            // The graph cannot be concurrently modified (and searched) if
            // we don't know the size beforehand, so it's safe to return the
            // actual maxNodeId
            return maxNodeId.Get();
        }
    }

    /// <summary>
    /// Add node on the given level. Nodes can be inserted out of order, but it requires that the nodes
    /// preceded by the node inserted out of order are eventually added.
    /// 
    /// <p>NOTE: You must add a node starting from the node's top level
    /// </summary>
    /// <param name = "level">level to add a node on</param>
    /// <param name = "node">the node to add, represented as an ordinal on the level 0.</param>
    public void AddNode(int level, int node)
    {
        if (node >= graph.Length)
        {
            if (noGrowth)
            {
                throw new InvalidOperationException("The graph does not expect to grow when an initial size is given");
            }

            graph = ArrayUtil.Grow(graph, node + 1);
        }

        if (Asserts.Enabled && !(graph[node] == null || graph[node].Length >= level))
            throw new InvalidOperationException("node must be inserted from the top level: ");
        if (graph[node] == null)
        {
            graph[node] = new NeighborArray[level + 1];
            size.IncrementAndGet();
        }
        else if (graph[node].Length <= level)
        {
            graph[node] = ArrayUtil.GrowExact(graph[node], level + 1);
        }

        graph[node][level] = new NeighborArray(level == 0 ? nsize0 : nsize, true, ((l) =>
        {
            if (Asserts.Enabled && !(l > 0))
                throw new InvalidOperationException("l>0");
            graphRamBytesUsed.Add(l);
        }));
        maxNodeId.AccumulateAndGet(node, Math.Max);
    }

    public override void Seek(int level, int targetNode)
    {
        cur = GetNeighbors(level, targetNode);
        upto = -1;
    }

    public override int NeighborCount()
    {
        return cur.Size();
    }

    public override int NextNeighbor()
    {
        if (++upto < cur.Size())
        {
            return cur.Nodes()[upto];
        }

        return NO_MORE_DOCS;
    }

    /// <summary>
    /// Returns the current number of levels in the graph
    /// </summary>
    /// <returns>the current number of levels in the graph</returns>
    public override int NumLevels()
    {
        return entryNode.Get().level + 1;
    }

    public override int MaxConn()
    {
        return nsize - 1;
    }

    public bool NodeExistAtLevel(int level, int node)
    {
        return graph[node] != null && graph[node].Length > level;
    }

    /// <summary>
    /// Returns the graph's current entry node on the top level shown as ordinals of the nodes on 0th
    /// level
    /// </summary>
    /// <returns>the graph's current entry node on the top level</returns>
    public override int EntryNode()
    {
        return entryNode.Get().node;
    }

    /// <summary>
    /// Try to set the entry node if the graph does not have one
    /// </summary>
    /// <returns>True if the entry node is set to the provided node. False if the entry node already
    ///     exists</returns>
    public bool TrySetNewEntryNode(int node, int level)
    {
        EntryNodeRecord current = entryNode.Get();
        if (current.node == -1)
        {
            return entryNode.CompareAndSet(current, new EntryNodeRecord(node, level));
        }

        return false;
    }

    /// <summary>
    /// Try to promote the provided node to the entry node
    /// </summary>
    /// <param name = "level">should be larger than expectedOldLevel</param>
    /// <param name = "expectOldLevel">is the old entry node level the caller expect to be, the actual graph
    ///     level can be different due to concurrent modification</param>
    /// <returns>True if the entry node is set to the provided node. False if expectOldLevel is not the
    ///     same as the current entry node level. Even if the provided node's level is still higher
    ///     than the current entry node level, the new entry node will not be set and false will be
    ///     returned.</returns>
    public bool TryPromoteNewEntryNode(int node, int level, int expectOldLevel)
    {
        if (Asserts.Enabled && !(level > expectOldLevel))
            throw new InvalidOperationException("level>expectOldLevel");
        EntryNodeRecord currentEntry = entryNode.Get();
        if (currentEntry.level == expectOldLevel)
        {
            return entryNode.CompareAndSet(currentEntry, new EntryNodeRecord(node, level));
        }

        return false;
    }

    /// <summary>
    /// WARN: calling this method will essentially iterate through all nodes at level 0 (even if you're
    /// not getting node at level 0), we have built some caching mechanism such that if graph is not
    /// changed only the first non-zero level call will pay the cost. So it is highly NOT recommended
    /// to call this method while the graph is still building.
    /// 
    /// <p>NOTE: calling this method while the graph is still building is prohibited
    /// </summary>
    public override Lucene.Util.Hnsw.HnswGraph.NodesIterator GetNodesOnLevel(int level)
    {
        if (Size() != MaxNodeId() + 1)
        {
            throw new InvalidOperationException("graph build not complete, size=" + Size() + " maxNodeId=" + MaxNodeId());
        }

        if (level == 0)
        {
            return new DenseNodesIterator(Size());
        }
        else
        {
            GenerateLevelToNodes();
            return new CollectionNodesIterator(levelToNodes[level]);
        }
    }

    private void GenerateLevelToNodes()
    {
        if (lastFreezeSize == Size())
        {
            return;
        }

        int maxLevels = NumLevels();
        levelToNodes = new IntArrayList[maxLevels];
        for (int i = 1; i < maxLevels; i++)
        {
            levelToNodes[i] = new IntArrayList();
        }

        int nonNullNode = 0;
        for (int node = 0; node < graph.Length; node++)
        {
            // when we init from another graph, we could have holes where some slot is null
            if (graph[node] == null)
            {
                continue;
            }

            nonNullNode++;
            for (int i = 1; i < graph[node].Length; i++)
            {
                levelToNodes[i].Add(node);
            }

            if (nonNullNode == Size())
            {
                break;
            }
        }

        lastFreezeSize = Size();
    }

    /// <summary>
    /// Provides an estimate of the current on-heap memory usage of the graph. This is not threadsafe,
    /// meaning the heap utilization if building the graph concurrently may be inaccurate. The main
    /// purpose of this method is during initial document indexing and flush.
    /// </summary>
    public long RamBytesUsed()
    {
        return graphRamBytesUsed.Sum();
    }

    public override string ToString()
    {
        return "OnHeapHnswGraph(size=" + Size() + ", numLevels=" + NumLevels() + ", entryNode=" + EntryNode() + ")";
    }

    private record EntryNodeRecord(int node, int level)
    {
    }
}
