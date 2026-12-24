using System.Collections;

namespace Lucene.Queries.Spans;

/// <summary>
/// A priority queue of DocIdSetIterators that orders by current doc ID. This specialization is
/// needed over <c>PriorityQueue</c> because the pluggable comparison function makes the rebalancing
/// quite slow.
/// </summary>
/// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
internal sealed class SpanDisiPriorityQueue : IEnumerable<SpanDisiWrapper>
{
    internal static int LeftNode(int node)
    {
        return ((node + 1) << 1) - 1;
    }

    internal static int RightNode(int leftNode)
    {
        return leftNode + 1;
    }

    internal static int ParentNode(int node)
    {
        return ((node + 1) >>> 1) - 1;
    }

    private readonly SpanDisiWrapper[] heap;
    private int size;
    public SpanDisiPriorityQueue(int maxSize)
    {
        heap = new SpanDisiWrapper[maxSize];
        size = 0;
    }

    public int Size()
    {
        return size;
    }

    public SpanDisiWrapper Top()
    {
        return heap[0];
    }

    /// <summary>
    /// Get the list of scorers which are on the current doc.
    /// </summary>
    public SpanDisiWrapper TopList()
    {
        SpanDisiWrapper[] heap = this.heap;
        int size = this.size;
        SpanDisiWrapper list = heap[0];
        list.next = null;
        if (size >= 3)
        {
            list = TopList(list, heap, size, 1);
            list = TopList(list, heap, size, 2);
        }
        else if (size == 2 && heap[1].doc == list.doc)
        {
            list = Prepend(heap[1], list);
        }

        return list;
    }

    // prepend w1 (iterator) to w2 (list)
    private SpanDisiWrapper Prepend(SpanDisiWrapper w1, SpanDisiWrapper w2)
    {
        w1.next = w2;
        return w1;
    }

    private SpanDisiWrapper TopList(SpanDisiWrapper list, SpanDisiWrapper[] heap, int size, int i)
    {
        SpanDisiWrapper w = heap[i];
        if (w.doc == list.doc)
        {
            list = Prepend(w, list);
            int left = LeftNode(i);
            int right = left + 1;
            if (right < size)
            {
                list = TopList(list, heap, size, left);
                list = TopList(list, heap, size, right);
            }
            else if (left < size && heap[left].doc == list.doc)
            {
                list = Prepend(heap[left], list);
            }
        }

        return list;
    }

    public SpanDisiWrapper Add(SpanDisiWrapper entry)
    {
        SpanDisiWrapper[] heap = this.heap;
        int size = this.size;
        heap[size] = entry;
        UpHeap(size);
        this.size = size + 1;
        return heap[0];
    }

    public SpanDisiWrapper Pop()
    {
        SpanDisiWrapper[] heap = this.heap;
        SpanDisiWrapper result = heap[0];
        int i = --size;
        heap[0] = heap[i];
        heap[i] = null;
        DownHeap(i);
        return result;
    }

    public SpanDisiWrapper UpdateTop()
    {
        DownHeap(size);
        return heap[0];
    }

    internal SpanDisiWrapper UpdateTop(SpanDisiWrapper topReplacement)
    {
        heap[0] = topReplacement;
        return UpdateTop();
    }

    internal void UpHeap(int i)
    {
        SpanDisiWrapper node = heap[i];
        int nodeDoc = node.doc;
        int j = ParentNode(i);
        while (j >= 0 && nodeDoc < heap[j].doc)
        {
            heap[i] = heap[j];
            i = j;
            j = ParentNode(j);
        }

        heap[i] = node;
    }

    internal void DownHeap(int size)
    {
        int i = 0;
        SpanDisiWrapper node = heap[0];
        int j = LeftNode(i);
        if (j < size)
        {
            int k = RightNode(j);
            if (k < size && heap[k].doc < heap[j].doc)
            {
                j = k;
            }

            if (heap[j].doc < node.doc)
            {
                do
                {
                    heap[i] = heap[j];
                    i = j;
                    j = LeftNode(i);
                    k = RightNode(j);
                    if (k < size && heap[k].doc < heap[j].doc)
                    {
                        j = k;
                    }
                }
                while (j < size && heap[j].doc < node.doc);
                heap[i] = node;
            }
        }
    }

    public IEnumerator<SpanDisiWrapper> GetEnumerator()
    {
        return Arrays.AsList(heap).SubList(0, size).GetEnumerator();
    }

    IEnumerator IEnumerable.GetEnumerator()
    {
        return GetEnumerator();
    }
}
