namespace Lucene.Util.Hnsw;

/// <summary>
/// NeighborQueue uses a <see cref="Lucene.Util.TernaryLongHeap"/> to store lists of arcs in an HNSW graph, represented
/// as a neighbor node id with an associated score packed together as a sortable long, which is
/// sorted primarily by score. The queue provides both fixed-size and unbounded operations via <c>InsertWithOverflow(int, float)</c> and <c>Add(int, float)</c>, and provides MIN and MAX heap
/// subclasses.
/// </summary>
public class NeighborQueue
{
    internal enum Order
    {
        // MIN_HEAP {
        //
        //     @Override
        //     long apply(long v) {
        //         return v;
        //     }
        // }
        //
        MIN_HEAP,
        // MAX_HEAP {
        //
        //     @Override
        //     long apply(long v) {
        //         // This cannot be just `-v` since long.MinValue doesn't have a positive counterpart. It
        //         // needs a function that returns MAX_VALUE for MIN_VALUE and vice-versa.
        //         return -1 - v;
        //     }
        // }
        //
        MAX_HEAP
        // --------------------
        // TODO enum body members
        // abstract long apply(long v);
        // --------------------
    }

    private readonly TernaryLongHeap heap;
    private readonly Order order;
    // Used to track the number of neighbors visited during a single graph traversal
    private int visitedCount;
    // Whether the search stopped early because it reached the visited nodes limit
    private bool incomplete;
    public NeighborQueue(int initialSize, bool maxHeap)
    {
        this.heap = new TernaryLongHeap(initialSize);
        this.order = maxHeap ? Order.MAX_HEAP : Order.MIN_HEAP;
    }

    /// <summary>
    /// </summary>
    /// <returns>the number of elements in the heap</returns>
    public virtual int Size()
    {
        return heap.Size();
    }

    /// <summary>
    /// Adds a new graph arc, extending the storage as needed.
    /// </summary>
    /// <param name = "newNode">the neighbor node id</param>
    /// <param name = "newScore">the score of the neighbor, relative to some other node</param>
    public virtual void Add(int newNode, float newScore)
    {
        heap.Push(Encode(newNode, newScore));
    }

    /// <summary>
    /// If the heap is not full (size is less than the initialSize provided to the constructor), adds a
    /// new node-and-score element. If the heap is full, compares the score against the current top
    /// score, and replaces the top element if newScore is better than (greater than unless the heap is
    /// reversed), the current top score.
    /// </summary>
    /// <param name = "newNode">the neighbor node id</param>
    /// <param name = "newScore">the score of the neighbor, relative to some other node</param>
    public virtual bool InsertWithOverflow(int newNode, float newScore)
    {
        return heap.InsertWithOverflow(Encode(newNode, newScore));
    }

    /// <summary>
    /// <para>
    /// Encodes the node ID and its similarity score as long, preserving the Lucene tie-breaking rule
    /// that when two scores are equal, the smaller node ID must win.
    /// </para>
    /// <para>
    /// The most significant 32 bits represent the float score, encoded as a sortable int.
    /// </para>
    /// <para>
    /// The least significant 32 bits represent the node ID.
    /// </para>
    /// <para>
    /// The bits representing the node ID are complemented to guarantee the win for the smaller node
    /// Id.
    /// </para>
    /// <para>
    /// The AND with 0xFFFFFFFFL (a long with first 32 bits as 1) is necessary to obtain a long that
    /// has:
    /// &lt;li&gt;The most significant 32 bits set to 0
    /// &lt;li&gt;The least significant 32 bits represent the node ID.
    /// </para>
    /// </summary>
    /// <param name="node">the node ID</param>
    /// <param name="score">the node score</param>
    /// <returns>the encoded score, node ID</returns>
    private long Encode(int node, float score)
    {
        return order.Apply((((long)NumericUtils.FloatToSortableInt(score)) << 32) | (0xFFFFFFFFL & ~node));
    }

    private float DecodeScore(long heapValue)
    {
        return NumericUtils.SortableIntToFloat((int)(order.Apply(heapValue) >> 32));
    }

    private int DecodeNodeId(long heapValue)
    {
        return (int)~order.Apply(heapValue);
    }

    /// <summary>
    /// Removes the top element and returns its node id.
    /// </summary>
    public virtual int Pop()
    {
        return DecodeNodeId(heap.Pop());
    }

    public virtual int[] Nodes()
    {
        int size = Size();
        int[] nodes = new int[size];
        for (int i = 0; i < size; i++)
        {
            nodes[i] = DecodeNodeId(heap[i + 1]);
        }

        return nodes;
    }

    /// <summary>
    /// Returns the top element's node id.
    /// </summary>
    public virtual int TopNode()
    {
        return DecodeNodeId(heap.Top());
    }

    /// <summary>
    /// Returns the top element's node score. For the min heap this is the minimum score. For the max
    /// heap this is the maximum score.
    /// </summary>
    public virtual float TopScore()
    {
        return DecodeScore(heap.Top());
    }

    public virtual void Clear()
    {
        heap.Clear();
        visitedCount = 0;
        incomplete = false;
    }

    public virtual int VisitedCount()
    {
        return visitedCount;
    }

    public virtual void SetVisitedCount(int visitedCount)
    {
        this.visitedCount = visitedCount;
    }

    public virtual bool Incomplete()
    {
        return incomplete;
    }

    public virtual void MarkIncomplete()
    {
        this.incomplete = true;
    }

    public override string ToString()
    {
        return "Neighbors[" + heap.Size() + "]";
    }
}

internal static class OrderUtils
{
    public static long Apply(this NeighborQueue.Order order, long v)
    {
        switch (order)
        {
            case NeighborQueue.Order.MAX_HEAP:
                return -1 - v;
            case NeighborQueue.Order.MIN_HEAP:
                return v;
            default:
                throw new NotImplementedException();
        }
    }
}
