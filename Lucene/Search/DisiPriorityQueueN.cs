using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace Lucene.Search;

internal sealed class DisiPriorityQueueN : DisiPriorityQueue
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

    // The document of each entry, and behind it the place of the entry itself. Java has the entries here, asks each for its document and moves them.
    // In .NET every move of a reference costs a call. So only the first entry may move on while it is in the heap, others have to be added anew.
    private readonly long[] heap;
    private readonly DisiWrapper[] entries;
    private int size;
    internal DisiPriorityQueueN(int maxSize)
    {
        entries = new DisiWrapper[maxSize];
        heap = new long[maxSize];
        Clear();
    }

    private static int Doc(long key)
    {
        return (int)(key >> 32);
    }

    private DisiWrapper Entry(long key)
    {
        return entries[(int)key];
    }

    // Behind the end of the heap are the places that are free.
    private long Put(DisiWrapper entry, int place)
    {
        entries[place] = entry;
        return (long)entry.Doc << 32 | (uint)place;
    }

    public override int Count => size;

    public override DisiWrapper Top => size == 0 ? null : Entry(heap[0]);

    public override DisiWrapper Top2
    {
        get
        {
            switch (Count)
            {
                case 0:
                case 1:
                    return null;
                case 2:
                    return Entry(heap[1]);
                default:
                    if (Doc(heap[1]) <= Doc(heap[2]))
                    {
                        return Entry(heap[1]);
                    }
                    else
                    {
                        return Entry(heap[2]);
                    }
            }
        }
    }

    internal override int Top2Doc
    {
        get
        {
            long[] heap = this.heap;
            return size > 2 ? Math.Min(Doc(heap[1]), Doc(heap[2])) : size == 2 ? Doc(heap[1]) : DocIdSetIterator.NoMoreDocs;
        }
    }

    public override DisiWrapper GetTopList()
    {
        long[] heap = this.heap;
        int size = this.size;
        DisiWrapper list = Entry(heap[0]);
        int doc = list.Doc; // it may have moved since the heap was told, see DisjunctionDISIApproximation
        list.Next = null;
        if (size >= 3)
        {
            list = GetTopList(list, doc, heap, size, 1);
            list = GetTopList(list, doc, heap, size, 2);
        }
        else if (size == 2 && Doc(heap[1]) == doc)
        {
            list = Prepend(Entry(heap[1]), list);
        }

        return list;
    }

    // prepend w1 (iterator) to w2 (list)
    private DisiWrapper Prepend(DisiWrapper w1, DisiWrapper w2)
    {
        w1.Next = w2;
        return w1;
    }

    private DisiWrapper GetTopList(DisiWrapper list, int doc, long[] heap, int size, int i)
    {
        long w = heap[i];
        if (Doc(w) == doc)
        {
            list = Prepend(Entry(w), list);
            int left = LeftNode(i);
            int right = RightNode(left);
            if (right < size)
            {
                list = GetTopList(list, doc, heap, size, left);
                list = GetTopList(list, doc, heap, size, right);
            }
            else if (left < size && Doc(heap[left]) == doc)
            {
                list = Prepend(Entry(heap[left]), list);
            }
        }

        return list;
    }

    public override DisiWrapper Add(DisiWrapper entry)
    {
        long[] heap = this.heap;
        int size = this.size;
        heap[size] = Put(entry, (int)heap[size]);
        UpHeap(size);
        this.size = size + 1;
        return Entry(heap[0]);
    }

    public override void AddAll(DisiWrapper[] entries, int offset, int len)
    {
        // Nothing to do if empty:
        if (len == 0)
        {
            return;
        }

        // Fail early if we're going to over-fill:
        if (size + len > heap.Length)
        {
            throw new IndexOutOfRangeException("Cannot add " + len + " elements to a queue with remaining capacity " + (heap.Length - size));
        }

        // Copy the entries over to our heap array:
        for (int i = 0; i < len; i++)
        {
            heap[size + i] = Put(entries[offset + i], (int)heap[size + i]);
        }

        size += len;
        // Heapify in bulk:
        int firstLeafIndex = size >>> 1;
        for (int rootIndex = firstLeafIndex - 1; rootIndex >= 0; rootIndex--)
        {
            int parentIndex = rootIndex;
            long parent = heap[parentIndex];
            while (parentIndex < firstLeafIndex)
            {
                int childIndex = LeftNode(parentIndex);
                int rightChildIndex = RightNode(childIndex);
                long child = heap[childIndex];
                if (rightChildIndex < size && Doc(heap[rightChildIndex]) < Doc(child))
                {
                    child = heap[rightChildIndex];
                    childIndex = rightChildIndex;
                }

                if (Doc(child) >= Doc(parent))
                {
                    break;
                }

                heap[parentIndex] = child;
                parentIndex = childIndex;
            }

            heap[parentIndex] = parent;
        }
    }

    public override DisiWrapper Pop()
    {
        long[] heap = this.heap;
        int place = (int)heap[0];
        DisiWrapper result = entries[place];
        int i = --size;
        heap[0] = heap[i];
        heap[i] = place;
        entries[place] = null;
        DownHeap(i);
        return result;
    }

    public override DisiWrapper UpdateTop()
    {
        int place = (int)heap[0];
        heap[0] = (long)entries[place].Doc << 32 | (uint)place;
        DownHeap(size);
        return Entry(heap[0]);
    }

    internal override DisiWrapper UpdateTop(DisiWrapper topReplacement)
    {
        entries[(int)heap[0]] = topReplacement;
        return UpdateTop();
    }

    public override void Clear()
    {
        Arrays.Fill(entries, null);
        for (int i = 0; i < heap.Length; i++)
        {
            heap[i] = i;
        }

        size = 0;
    }

    internal void UpHeap(int i)
    {
        long node = heap[i];
        int nodeDoc = Doc(node);
        int j = ParentNode(i);
        while (j >= 0 && nodeDoc < Doc(heap[j]))
        {
            heap[i] = heap[j];
            i = j;
            j = ParentNode(j);
        }

        heap[i] = node;
    }

    internal void DownHeap(int size)
    {
        ref long heap = ref MemoryMarshal.GetArrayDataReference(this.heap);
        int i = 0;
        long node = heap;
        int j = LeftNode(i);
        while (j < size)
        {
            long child = Unsafe.Add(ref heap, j);
            int k = RightNode(j);
            if (k < size)
            {
                long right = Unsafe.Add(ref heap, k);
                if (Doc(right) < Doc(child))
                {
                    child = right;
                    j = k;
                }
            }

            if (Doc(child) >= Doc(node))
            {
                break;
            }

            Unsafe.Add(ref heap, i) = child;
            i = j;
            j = LeftNode(i);
        }

        Unsafe.Add(ref heap, i) = node;
    }

    public override IEnumerator<DisiWrapper> GetEnumerator()
    {
        for (int i = 0; i < size; i++)
        {
            yield return Entry(heap[i]);
        }
    }
}
