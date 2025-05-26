using static Org.Apache.Lucene.Search.DocIdSetIterator;
using Org.Apache.Lucene.Codecs.Hnsw;
using Org.Apache.Lucene.Codecs.Perfield;
using Org.Apache.Lucene.Index;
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
public class HnswUtil
{
    // utility class; only has static methods
    private HnswUtil()
    {
    }

    /*
     For each level, check rooted components from previous level nodes, which are entry
     points with the goal that each node should be reachable from *some* entry point.  For each entry
     point, compute a spanning tree, recording the nodes in a single shared bitset.
     
     Also record a bitset marking nodes that are not full to be used when reconnecting in order to
     limit the search to include non-full nodes only.
     */
    /// <summary>
    /// Returns true if every node on every level is reachable from node 0.
    /// </summary>
    internal static bool IsRooted(HnswGraph knnValues)
    {
        for (int level = 0; level < knnValues.NumLevels(); level++)
        {
            if (Components(knnValues, level, null, 0).Count > 1)
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>
    /// Returns the sizes of the distinct graph components on level 0. If the graph is fully-rooted the
    /// list will have one entry. If it is empty, the returned list will be empty.
    /// </summary>
    internal static IList<int> ComponentSizes(HnswGraph hnsw)
    {
        return ComponentSizes(hnsw, 0);
    }

    /// <summary>
    /// Returns the sizes of the distinct graph components on the given level. The forest starting at
    /// the entry points (nodes in the next highest level) is considered as a single component. If the
    /// entire graph is rooted in the entry points--that is, every node is reachable from at least one
    /// entry point--the returned list will have a single entry. If the graph is empty, the returned
    /// list will be empty.
    /// </summary>
    internal static IList<int> ComponentSizes(HnswGraph hnsw, int level)
    {
        return Components(hnsw, level, null, 0).Stream().Map(Component.Size()).ToList();
    }

    // Finds orphaned components on the graph level.
    internal static IList<Component> Components(HnswGraph hnsw, int level, FixedBitSet notFullyConnected, int maxConn)
    {
        IList<Component> components = new List();
        FixedBitSet connectedNodes = new FixedBitSet(hnsw.Count);
        if (!(hnsw.Count() == hnsw.GetNodesOnLevel(0).Count()))
            Debug.Fail("hnsw.Count==hnsw.GetNodesOnLevel(0).Count");
        int total = 0;
        if (level >= hnsw.NumLevels())
        {
            throw new ArgumentException("Level " + level + " too large for graph with " + hnsw.NumLevels() + " levels");
        }

        HnswGraph.NodesIterator entryPoints;
        // System.out.println("components level=" + level);
        if (level == hnsw.NumLevels() - 1)
        {
            entryPoints = new HnswGraph.ArrayNodesIterator(new int[] { hnsw.EntryNode() }, 1);
        }
        else
        {
            entryPoints = hnsw.GetNodesOnLevel(level + 1);
        }

        while (entryPoints.HasNext())
        {
            int entryPoint = entryPoints.NextInt();
            Component component = MarkRooted(hnsw, level, connectedNodes, notFullyConnected, maxConn, entryPoint);
            total += component.Count();
        }

        int entryPoint;
        if (notFullyConnected != null)
        {
            entryPoint = notFullyConnected.NextSetBit(0);
        }
        else
        {
            entryPoint = connectedNodes.NextSetBit(0);
        }

        components.Add(new Component(entryPoint, total));
        if (level == 0)
        {
            int nextClear = NextClearBit(connectedNodes, 0);
            while (nextClear != NO_MORE_DOCS)
            {
                Component component = MarkRooted(hnsw, level, connectedNodes, notFullyConnected, maxConn, nextClear);
                if (!(component.Count() > 0))
                    Debug.Fail("component.Count>0");
                components.Add(component);
                total += component.Count();
                nextClear = NextClearBit(connectedNodes, component.Start());
            }
        }
        else
        {
            HnswGraph.NodesIterator nodes = hnsw.GetNodesOnLevel(level);
            while (nodes.HasNext())
            {
                int nextClear = nodes.NextInt();
                if (connectedNodes[nextClear])
                {
                    continue;
                }

                Component component = MarkRooted(hnsw, level, connectedNodes, notFullyConnected, maxConn, nextClear);
                if (!(component.Count() > 0))
                    Debug.Fail("component.Count>0");
                components.Add(component);
                total += component.Count();
            }
        }

        if (!(total == hnsw.GetNodesOnLevel(level).Count()))
            Debug.Fail("total=" + total + " level nodes on level " + level + " = " + hnsw.GetNodesOnLevel(level).Count());
        return components;
    }

    /// <summary>
    /// Count the nodes in a rooted component of the graph and set the bits of its nodes in
    /// connectedNodes bitset. Rooted means nodes that can be reached from a root node.
    /// </summary>
    /// <param name = "hnswGraph">the graph to check</param>
    /// <param name = "level">the level of the graph to check</param>
    /// <param name = "connectedNodes">a bitset the size of the entire graph with 1's indicating nodes that have
    ///     been marked as connected. This method updates the bitset.</param>
    /// <param name = "notFullyConnected">a bitset the size of the entire graph. On output, we mark nodes
    ///     visited having fewer than maxConn connections. May be null.</param>
    /// <param name = "maxConn">the maximum number of connections for any node (aka M).</param>
    /// <param name = "entryPoint">a node id to start at</param>
    private static Component MarkRooted(HnswGraph hnswGraph, int level, FixedBitSet connectedNodes, FixedBitSet notFullyConnected, int maxConn, int entryPoint)
    {
        // Start at entry point and search all nodes on this level
        // System.out.println("markRooted level=" + level + " entryPoint=" + entryPoint);
        Deque<int> stack = new ArrayDeque();
        stack.Push(entryPoint);
        int count = 0;
        while (!stack.IsEmpty())
        {
            int node = stack.Pop();
            if (connectedNodes[node])
            {
                continue;
            }

            count++;
            connectedNodes.Set(node);
            hnswGraph.Seek(level, node);
            int friendOrd;
            int friendCount = 0;
            while ((friendOrd = hnswGraph.NextNeighbor()) != NO_MORE_DOCS)
            {
                ++friendCount;
                stack.Push(friendOrd);
            }

            if (friendCount < maxConn && notFullyConnected != null)
            {
                notFullyConnected.Set(node);
            }
        }

        return new Component(entryPoint, count);
    }

    private static int NextClearBit(FixedBitSet bits, int index)
    {
        // Does not depend on the ghost bits being clear!
        long[] barray = bits.GetBits();
        if (!(index >= 0 && index < bits.Length()))
            Debug.Fail("index=" + index + ", numBits=" + bits.Length());
        int i = index >> 6;
        // skip all the bits to the right of index
        long word = ~(barray[i] >> index);
        int next = NO_MORE_DOCS;
        if (word != 0)
        {
            next = index + Long.NumberOfTrailingZeros(word);
        }
        else
        {
            while (++i < barray.Length)
            {
                word = ~barray[i];
                if (word != 0)
                {
                    next = (i << 6) + Long.NumberOfTrailingZeros(word);
                    break;
                }
            }
        }

        if (next >= bits.Length())
        {
            return NO_MORE_DOCS;
        }
        else
        {
            return next;
        }
    }

    /// <summary>
    /// In graph theory, "connected components" are really defined only for undirected (ie
    /// bidirectional) graphs. Our graphs are directed, because of pruning, but they are *mostly*
    /// undirected. In this case we compute components starting from a single node so what we are
    /// really measuring is whether the graph is a "rooted graph". TODO: measure whether the graph is
    /// "strongly connected" ie there is a path from every node to every other node.
    /// </summary>
    public static bool GraphIsRooted(IndexReader reader, string vectorField)
    {
        foreach (LeafReaderContext ctx in reader.Leaves())
        {
            CodecReader codecReader = (CodecReader)(FilterLeafReader.Unwrap(ctx.Reader()));
            HnswGraph graph = ((HnswGraphProvider)(((PerFieldKnnVectorsFormat.FieldsReader)(codecReader.GetVectorReader())).GetFieldReader(vectorField))).GetGraph(vectorField);
            if (IsRooted(graph) == false)
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>
    /// A component (also "connected component") of an undirected graph is a collection of nodes that
    /// are connected by neighbor links: every node in a connected component is reachable from every
    /// other node in the component. See https://en.wikipedia.org/wiki/Component_(graph_theory). Such a
    /// graph is said to be "fully connected" <i>iff</i> it has a single component, or it is empty.
    /// </summary>
    /// <param name = "start">the lowest-numbered node in the component</param>
    /// <param name = "size">the number of nodes in the component</param>
    record Component(int start, int size)
    {
    }
}
