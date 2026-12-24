using Lucene.Internal.Hppc;
using static Lucene.Search.DocIdSetIterator;

namespace Lucene.Util.Hnsw;

/// <summary>
/// <para>
/// Hierarchical Navigable Small World graph. Provides efficient approximate nearest neighbor search
/// for high dimensional vectors. See <see href="https://arxiv.org/abs/1603.09320">Efficient and robust
/// approximate nearest neighbor search using Hierarchical Navigable Small World graphs [2018]</see>
/// paper for details.
/// </para>
/// <para>
/// The nomenclature is a bit different here from what's used in the paper:
///
/// <para><b>Hyperparameters</b></para>
/// </para>
/// <list type="bullet">
/// <item><description><c>beamWidth</c> in <see cref="HnswGraphBuilder"/> has the same meaning as <c>efConst</c> in the paper. It is the number of nearest neighbor candidates to track while
///       searching the graph for each newly inserted node.</description></item>
/// <item><description><c>maxConn</c> has the same meaning as <c>M</c> in the paper; it controls how
///       many of the <c>efConst</c> neighbors are connected to the new node</description></item>
/// </list>
/// <para>
/// Note: The graph may be searched by multiple threads concurrently, but updates are not
/// thread-safe. The search method optionally takes a set of "accepted nodes", which can be used to
/// exclude deleted documents.
/// </para>
/// </summary>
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
    /// Move the pointer to exactly the given <c>level</c>'s <c>target</c>. After this method
    /// returns, call <see cref="NextNeighbor()"/> to return successive (ordered) connected node ordinals.
    /// </summary>
    /// <param name="level">level of the graph</param>
    /// <param name="target">ordinal of a node in the graph, must be ≥ 0 and &lt; <c>Lucene.Index.FloatVectorValues.Size()</c>.</param>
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
    /// NO_MORE_DOCS without calling <see cref="Seek(int, int)"/>, which resets the iterator.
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
    /// <param name="level">level for which to get all nodes</param>
    /// <returns>an iterator over nodes where <c>nextInt</c> returns a next node on the level</returns>
    public abstract HnswGraph.NodesIterator GetNodesOnLevel(int level);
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

        public override HnswGraph.NodesIterator GetNodesOnLevel(int level)
        {
            return DenseNodesIterator.EMPTY;
        }
    }

    public virtual HnswGraph.NodesIterator GetSortedNodes(int level)
    {
        if (level == 0)
        {
            return new DenseNodesIterator(Size());
        }

        HnswGraph.NodesIterator nodesOnLevel = GetNodesOnLevel(level);
        int[] sortedNodes = new int[nodesOnLevel.Size()];
        for (int n = 0; nodesOnLevel.HasNext(); n++)
        {
            sortedNodes[n] = nodesOnLevel.NextInt();
        }

        Arrays.Sort(sortedNodes);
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
    public class ArrayNodesIterator : HnswGraph.NodesIterator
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
    public class DenseNodesIterator : HnswGraph.NodesIterator
    {
        internal static readonly HnswGraph.NodesIterator EMPTY = new DenseNodesIterator(0);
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
    public class CollectionNodesIterator : HnswGraph.NodesIterator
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
