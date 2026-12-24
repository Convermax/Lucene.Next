namespace Lucene.Util.Hnsw;

/// <summary>
/// <para>
/// A bounded min heap that stores floats. The top element is the lowest value of the heap.
/// </para>
/// <para>
/// A primitive priority queue that maintains a partial ordering of its elements such that the
/// least element can always be found in constant time. Implementation is based on <c>Lucene.Util.LongHeap</c>
/// </para>
/// </summary>
/// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
public sealed class FloatHeap
{
    private readonly int maxSize;
    private readonly float[] heap;
    private int size;
    public FloatHeap(int maxSize)
    {
        this.maxSize = maxSize;
        this.heap = new float[maxSize + 1];
        this.size = 0;
    }

    /// <summary>
    /// <para>
    /// Inserts a value into this heap.
    /// </para>
    /// <para>
    /// If the number of values would exceed the heap's maxSize, the least value is discarded
    /// </para>
    /// </summary>
    /// <param name="value">the value to add</param>
    /// <returns>whether the value was added (unless the heap is full, or the new value is less than the
    ///     top value)</returns>
    public bool Offer(float value)
    {
        if (size >= maxSize)
        {
            if (value < heap[1])
            {
                return false;
            }

            UpdateTop(value);
            return true;
        }

        Push(value);
        return true;
    }

    public float[] GetHeap()
    {
        return ArrayUtil.CopyOfSubArray(this.heap, 1, 1 + size);
    }

    /// <summary>
    /// Removes and returns the head of the heap
    /// </summary>
    /// <returns>the head of the heap, the smallest value</returns>
    /// <exception cref="InvalidOperationException">if the heap is empty</exception>
    public float Poll()
    {
        if (size > 0)
        {
            float result;
            // save first value
            result = heap[1];
            // move last to first
            heap[1] = heap[size];
            size--;
            // adjust heap
            DownHeap(1);
            return result;
        }
        else
        {
            throw new InvalidOperationException("The heap is empty");
        }
    }

    /// <summary>
    /// Retrieves, but does not remove, the head of this heap.
    /// </summary>
    /// <returns>the head of the heap, the smallest value</returns>
    public float Peek()
    {
        return heap[1];
    }

    /// <summary>
    /// Returns the number of elements in this heap.
    /// </summary>
    /// <returns>the number of elements in this heap</returns>
    public int Size()
    {
        return size;
    }

    public void Clear()
    {
        size = 0;
    }

    private void Push(float element)
    {
        size++;
        heap[size] = element;
        UpHeap(size);
    }

    private float UpdateTop(float value)
    {
        heap[1] = value;
        DownHeap(1);
        return heap[1];
    }

    private void DownHeap(int i)
    {
        // save top value
        float value = heap[i];
        // find smaller child
        int j = i << 1;
        int k = j + 1;
        if (k <= size && heap[k] < heap[j])
        {
            j = k;
        }

        while (j <= size && heap[j] < value)
        {
            // shift up child
            heap[i] = heap[j];
            i = j;
            j = i << 1;
            k = j + 1;
            if (k <= size && heap[k] < heap[j])
            {
                j = k;
            }
        }

        // install saved value
        heap[i] = value;
    }

    private void UpHeap(int origPos)
    {
        int i = origPos;
        // save bottom value
        float value = heap[i];
        int j = i >>> 1;
        while (j > 0 && value < heap[j])
        {
            // shift parents down
            heap[i] = heap[j];
            i = j;
            j = j >>> 1;
        }

        // install saved value
        heap[i] = value;
    }
}
