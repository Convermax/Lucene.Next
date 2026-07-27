using static Lucene.Search.DocIdSetIterator;
using Lucene.Index;
using Lucene.Internal.Hppc;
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
public abstract class HnswGraph
{
    public static readonly int UNKNOWN_MAX_CONN = -1;
    /// <summary>
    /// Sole constructor
    /// </summary>
    protected HnswGraph()
    {
    }

    /// <summary>
    /// Move the pointer to exactly the given {@code level}'s {@code target}. After this method
    /// returns, call {@link #nextNeighbor()} to return successive (ordered) connected node ordinals.
    /// </summary>
    /// <param name = "level">level of the graph</param>
    /// <param name = "target">ordinal of a node in the graph, must be &ge; 0 and &lt; {@link
    ///     FloatVectorValues#size()}.</param>
    public abstract void Seek(int level, int target);
    /// <summary>
    /// Returns the number of nodes in the graph
    /// </summary>
    public abstract int Size();
    /// <summary>
    /// Returns max node id, inclusive. Normally this value will be size - 1.
    /// </summary>
    public virtual int MaxNodeId()
    {
        return Size() - 1;
    }

    /// <summary>
    /// Iterates over the neighbor list. It is illegal to call this method after it returns
    /// NO_MORE_DOCS without calling {@link #seek(int, int)}, which resets the iterator.
    /// </summary>
    /// <returns>a node ordinal in the graph, or NO_MORE_DOCS if the iteration is complete.</returns>
    public abstract int NextNeighbor();
    /// <summary>
    /// Returns the number of levels of the graph
    /// </summary>
    public abstract int NumLevels();
    /// <summary>
    /// returns M, the maximum number of connections for a node.
    /// </summary>
    public abstract int MaxConn();
    /// <summary>
    /// Returns graph's entry point on the top level *
    /// </summary>
    public abstract int EntryNode();
    /// <summary>
    /// Get all nodes on a given level as node 0th ordinals. The nodes are NOT guaranteed to be
    /// presented in any particular order.
    /// </summary>
    /// <param name = "level">level for which to get all nodes</param>
    /// <returns>an iterator over nodes where {@code nextInt} returns a next node on the level</returns>
    public abstract Lucene.Util.Hnsw.HnswGraph.NodesIterator GetNodesOnLevel(int level);
    public abstract int NeighborCount();
    /// <summary>
    /// Empty graph value
    /// </summary>
    public static readonly HnswGraph EMPTY = new AnonymousHnswGraph();
    private sealed class AnonymousHnswGraph : HnswGraph
    {
        public override int NextNeighbor()
        {
            return NO_MORE_DOCS;
        }

        public override void Seek(int level, int target)
        {
        }

        public override int Size()
        {
            return 0;
        }

        public override int NumLevels()
        {
            return 0;
        }

        public override int EntryNode()
        {
            return 0;
        }

        public override int NeighborCount()
        {
            return 0;
        }

        public override int MaxConn()
        {
            return UNKNOWN_MAX_CONN;
        }

        public override Lucene.Util.Hnsw.HnswGraph.NodesIterator GetNodesOnLevel(int level)
        {
            return DenseNodesIterator.EMPTY;
        }
    }

    public virtual Lucene.Util.Hnsw.HnswGraph.NodesIterator GetSortedNodes(int level)
    {
        if (level == 0)
        {
            return new DenseNodesIterator(Size());
        }

        Lucene.Util.Hnsw.HnswGraph.NodesIterator nodesOnLevel = GetNodesOnLevel(level);
        int[] sortedNodes = new int[nodesOnLevel.Size()];
        for (int n = 0; nodesOnLevel.HasNext(); n++)
        {
            sortedNodes[n] = nodesOnLevel.NextInt();
        }

        DummyArrays.Sort(sortedNodes);
        return new ArrayNodesIterator(sortedNodes);
    }

    /// <summary>
    /// Iterator over the graph nodes on a certain level. Iterator also provides the size – the total
    /// number of nodes to be iterated over. The nodes are NOT guaranteed to be presented in any
    /// particular order.
    /// </summary>
    public abstract class NodesIterator : PrimitiveIterator.OfInt
    {
        protected readonly int size;
        /// <summary>
        /// Constructor for iterator based on the size
        /// </summary>
        public NodesIterator(int size)
        {
            this.size = size;
        }

        /// <summary>
        /// The number of elements in this iterator *
        /// </summary>
        public virtual int Size()
        {
            return size;
        }

        /// <summary>
        /// Consume integers from the iterator and place them into the `dest` array.
        /// </summary>
        /// <param name = "dest">where to put the integers</param>
        /// <returns>The number of integers written to `dest`</returns>
        public abstract int Consume(int[] dest);
    }

    /// <summary>
    /// NodesIterator that accepts nodes as an integer array.
    /// </summary>
    public class ArrayNodesIterator : Lucene.Util.Hnsw.HnswGraph.NodesIterator
    {
        private readonly int[] nodes;
        private int cur = 0;
        /// <summary>
        /// Normal constructor
        /// </summary>
        public ArrayNodesIterator(int[] nodes) : this(nodes, nodes.Length)
        {
        }

        /// <summary>
        /// Constructor that allows overriding size, used only for back-compat
        /// </summary>
        public ArrayNodesIterator(int[] nodes, int size) : base(size)
        {
            this.nodes = nodes;
        }

        public override int Consume(int[] dest)
        {
            if (HasNext() == false)
            {
                throw new NoSuchElementException();
            }

            int numToCopy = Math.Min(size - cur, dest.Length);
            Array.Copy(nodes, cur, dest, 0, numToCopy);
            cur += numToCopy;
            return numToCopy;
        }

        public override int NextInt()
        {
            if (HasNext() == false)
            {
                throw new NoSuchElementException();
            }

            return nodes[cur++];
        }

        public override bool HasNext()
        {
            return cur < size;
        }
    }

    /// <summary>
    /// NodesIterator that enumerates [0, size)
    /// </summary>
    public class DenseNodesIterator : Lucene.Util.Hnsw.HnswGraph.NodesIterator
    {
        internal static readonly Lucene.Util.Hnsw.HnswGraph.NodesIterator EMPTY = new DenseNodesIterator(0);
        private int cur = 0;
        /// <summary>
        /// Sole constructor
        /// </summary>
        public DenseNodesIterator(int size) : base(size)
        {
        }

        public override int Consume(int[] dest)
        {
            if (HasNext() == false)
            {
                throw new NoSuchElementException();
            }

            int numToCopy = Math.Min(size - cur, dest.Length);
            for (int i = 0; i < numToCopy; i++)
            {
                dest[i] = cur + i;
            }

            return numToCopy;
        }

        public override int NextInt()
        {
            if (HasNext() == false)
            {
                throw new NoSuchElementException();
            }

            return cur++;
        }

        public override bool HasNext()
        {
            return cur < size;
        }
    }

    /// <summary>
    /// Nodes iterator based on set representation of nodes.
    /// </summary>
    public class CollectionNodesIterator : Lucene.Util.Hnsw.HnswGraph.NodesIterator
    {
        internal IPeekableEnumerator<IntCursor> nodes;
        /// <summary>
        /// Constructor for iterator based on collection representing nodes
        /// </summary>
        public CollectionNodesIterator(IntArrayList nodes) : base(nodes.Size())
        {
            this.nodes = nodes.GetPeekableEnumerator();
        }

        public override int Consume(int[] dest)
        {
            if (HasNext() == false)
            {
                throw new NoSuchElementException();
            }

            int destIndex = 0;
            while (HasNext() && destIndex < dest.Length)
            {
                dest[destIndex++] = NextInt();
            }

            return destIndex;
        }

        public override int NextInt()
        {
            if (HasNext() == false)
            {
                throw new NoSuchElementException();
            }

            return nodes.Next().value;
        }

        public override bool HasNext()
        {
            return nodes.HasNext();
        }
    }
}
