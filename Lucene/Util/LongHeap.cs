namespace Lucene.Util;

/// <summary>
/// A min heap that stores longs; a primitive priority queue that like all priority queues maintains
/// a partial ordering of its elements such that the least element can always be found in constant
/// time. Put()'s and pop()'s require log(size). This heap provides unbounded growth via <c>Push(long)</c>, and bounded-size insertion based on its initial capacity via <c>InsertWithOverflow(long)</c>. The heap is a min heap, meaning that the top element is the lowest
/// value of the heap. LongHeap implements 2-ary heap.
/// </summary>
/// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
public sealed class LongHeap
{
    private readonly int initialCapacity;
    private long[] heap;
    private int size = 0;
    /// <summary>
    /// Constructs a heap with specified size and initializes all elements with the given value.
    /// </summary>
    /// <param name = "size">the number of elements to initialize in the heap.</param>
    /// <param name = "initialValue">the value to fill the heap with.</param>
    public LongHeap(int size, long initialValue) : this(size)
    {
        Arrays.Fill(heap, 1, size + 1, initialValue);
        this.size = size;
    }

    /// <summary>
    /// Create an empty priority queue of the configured initial size.
    /// </summary>
    /// <param name = "initialCapacity">the initial capacity of the heap</param>
    public LongHeap(int initialCapacity)
    {
        int heapSize;
        if (initialCapacity < 1 || initialCapacity >= ArrayUtil.MAX_ARRAY_LENGTH)
        {
            // Throw exception to prevent confusing OOME:
            throw new ArgumentException("initialCapacity must be > 0 and < " + (ArrayUtil.MAX_ARRAY_LENGTH - 1) + "; got: " + initialCapacity);
        }

        // NOTE: we add +1 because all access to heap is 1-based not 0-based.  heap[0] is unused.
        heapSize = initialCapacity + 1;
        this.initialCapacity = initialCapacity;
        this.heap = new long[heapSize];
    }

    /// <summary>
    /// Adds a value in log(size) time. Grows unbounded as needed to accommodate new values.
    /// </summary>
    /// <returns>the new 'top' element in the queue.</returns>
    public long Push(long element)
    {
        size++;
        if (size == heap.Length)
        {
            heap = ArrayUtil.Grow(heap, (size * 3 + 1) / 2);
        }

        heap[size] = element;
        UpHeap(size);
        return heap[1];
    }

    /// <summary>
    /// Adds a value to an LongHeap in log(size) time. If the number of values would exceed the heap's
    /// initialCapacity, the least value is discarded.
    /// </summary>
    /// <returns>whether the value was added (unless the heap is full, or the new value is less than the
    ///     top value)</returns>
    public bool InsertWithOverflow(long value)
    {
        if (size >= initialCapacity)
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

    /// <summary>
    /// Returns the least element of the LongHeap in constant time. It is up to the caller to verify
    /// that the heap is not empty; no checking is done, and if no elements have been added, 0 is
    /// returned.
    /// </summary>
    public long Top()
    {
        return heap[1];
    }

    /// <summary>
    /// Removes and returns the least element of the PriorityQueue in log(size) time.
    /// </summary>
    /// <exception cref="InvalidOperationException">if the LongHeap is empty.</exception>
    public long Pop()
    {
        if (size > 0)
        {
            // save first value
            long result = heap[1];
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
    /// Replace the top of the pq with <c>newTop</c>. Should be called when the top value changes.
    /// Still log(n) worst case, but it's at least twice as fast to
    ///
    /// <code>
    /// pq.updateTop(value);
    /// </code>
    ///
    /// instead of
    ///
    /// <code>
    /// pq.pop();
    /// pq.push(value);
    /// </code>
    ///
    /// Calling this method on an empty LongHeap has no visible effect.
    /// </summary>
    /// <param name="value">the new element that is less than the current top.</param>
    /// <returns>the new 'top' element after shuffling the heap.</returns>
    public long UpdateTop(long value)
    {
        heap[1] = value;
        DownHeap(1);
        return heap[1];
    }

    /// <summary>
    /// Returns the number of elements currently stored in the PriorityQueue.
    /// </summary>
    public int Size()
    {
        return size;
    }

    /// <summary>
    /// Removes all entries from the PriorityQueue.
    /// </summary>
    public void Clear()
    {
        size = 0;
    }

    private void UpHeap(int origPos)
    {
        int i = origPos;
        // save bottom value
        long value = heap[i];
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

    private void DownHeap(int i)
    {
        // save top value
        long value = heap[i];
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

    public void PushAll(LongHeap other)
    {
        for (int i = 1; i <= other.size; i++)
        {
            Push(other.heap[i]);
        }
    }

    /// <summary>
    /// Return the element at the ith location in the heap array. Use for iterating over elements when
    /// the order doesn't matter. Note that the valid arguments range from [1, size].
    /// </summary>
    public long Get(int i)
    {
        return heap[i];
    }

    // pkg-private for testing
    /// <summary>
    /// This method returns the internal heap array.
    /// </summary>
    /// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
    internal long[] GetHeapArray()
    {
        return heap;
    }
}
