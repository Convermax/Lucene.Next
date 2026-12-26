namespace Lucene.Support;

/// <summary>
/// A binary heap, as in Java. .NET's <see cref="PriorityQueue{TElement, TPriority}"/> has four children to a node, so it hands out
/// equal elements in another order, and where a queue is cut to a size it drops another one of them.
/// </summary>
public class JavaPriorityQueue<T>
{
    private readonly List<T> heap = [];
    private readonly IComparer<T> comparer;

    public JavaPriorityQueue() : this(Comparator.Natural<T>())
    {
    }

    public JavaPriorityQueue(IComparer<T> comparer)
    {
        this.comparer = comparer;
    }

    public int Count => heap.Count;

    public bool IsEmpty => heap.Count == 0;

    public void Offer(T cell)
    {
        if (cell is null)
            throw new NullReferenceException();
        int at = heap.Count;
        heap.Add(cell);
        while (at > 0)
        {
            int parent = (at - 1) / 2;
            if (comparer.Compare(cell, heap[parent]) >= 0)
                break;
            heap[at] = heap[parent];
            at = parent;
        }

        heap[at] = cell;
    }

    public T Peek() => heap.Count == 0 ? default! : heap[0];

    public T Poll()
    {
        if (heap.Count == 0)
            return default!;
        T first = heap[0], last = heap[^1];
        heap.RemoveAt(heap.Count - 1);
        if (heap.Count == 0)
            return first;

        // the last one sinks from the top until neither child is before it
        int at = 0;
        for (int child = 1; child < heap.Count; child = 2 * at + 1)
        {
            if (child + 1 < heap.Count && comparer.Compare(heap[child], heap[child + 1]) > 0)
                child++;
            if (comparer.Compare(last, heap[child]) <= 0)
                break;
            heap[at] = heap[child];
            at = child;
        }

        heap[at] = last;
        return first;
    }

    public T[] ToArray() => heap.ToArray();

    public override string ToString() => JavaText.FormatCollection(heap);
}
