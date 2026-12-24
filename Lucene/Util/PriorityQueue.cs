using System.Collections;

namespace Lucene.Util;

/// <summary>
/// <para>
/// A priority queue maintains a partial ordering of its elements such that the least element can
/// always be found in constant time. Put()'s and pop()'s require log(size) time.
/// </para>
/// <para>
/// <b>NOTE</b>: This class pre-allocates an array of length <c>maxSize+1</c> and pre-fills it
/// with elements if instantiated via the <c>PriorityQueue(int, LessThan, Func)</c> constructor.
/// </para>
/// <para>
/// <b>NOTE</b>: Iteration order is not specified.
/// </para>
/// </summary>
/// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
public class PriorityQueue
{
    /// <summary>
    /// Represents a <c>&lt;</c> operation, which is less prescriptive than <see cref="IComparer{T}"/>
    /// </summary>
    public delegate bool LessThan<TQ>(TQ a, TQ b);

    /// <summary>
    /// Create a <c>PriorityQueue</c> that orders elements using the specified <c>comparator</c>
    /// </summary>
    public static PriorityQueue<T> UsingComparator<T>(int maxSize, IComparer<T> comparator)
    {
        return PriorityQueue<T>.UsingComparator(maxSize, comparator);
    }

    /// <summary>
    /// Create a <c>PriorityQueue</c> that orders elements using the specified <c>lessThan</c>
    /// </summary>
    public static PriorityQueue<T> UsingLessThan<T>(int maxSize, LessThan<T> lessThan)
    {
        return PriorityQueue<T>.UsingLessThan(maxSize, lessThan);
    }
}

/// <summary>
/// <para>
/// A priority queue maintains a partial ordering of its elements such that the least element can
/// always be found in constant time. Put()'s and pop()'s require log(size) time.
/// </para>
/// <para>
/// <b>NOTE</b>: This class pre-allocates an array of length <c>maxSize+1</c> and pre-fills it
/// with elements if instantiated via the <see cref="PriorityQueue"/> constructor.
/// </para>
/// <para>
/// <b>NOTE</b>: Iteration order is not specified.
/// </para>
/// </summary>
/// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
public class PriorityQueue<T> : IEnumerable<T>
{
    /// <summary>
    /// Create a <c>PriorityQueue</c> that orders elements using the specified <c>lessThan</c>
    /// </summary>
    public static PriorityQueue<TVal> UsingLessThan<TVal>(int maxSize, PriorityQueue.LessThan<TVal> lessThan)
    {
        return new PriorityQueue<TVal>(maxSize, lessThan);
    }

    /// <summary>
    /// Create a <c>PriorityQueue</c> that orders elements using the specified <c>lessThan</c>
    /// </summary>
    public static PriorityQueue<T> UsingLessThan<T>(int maxSize, Func<T> sentinelObjectSupplier, PriorityQueue.LessThan<T> lessThan)
    {
        return new PriorityQueue<T>(maxSize, lessThan, sentinelObjectSupplier);
    }

    /// <summary>
    /// Create a <c>PriorityQueue</c> that orders elements using the specified <c>comparator</c>
    /// </summary>
    public static PriorityQueue<T> UsingComparator<T>(int maxSize, IComparer<T> comparator)
    {
        return new PriorityQueue<T>(maxSize, (a, b) => comparator.Compare(a, b) < 0);
    }

    /// <summary>
    /// Create a <c>PriorityQueue</c> that orders elements using the specified <c>comparator</c>
    /// </summary>
    public static PriorityQueue<T> UsingComparator<T>(int maxSize, Func<T> sentinelObjectSupplier, IComparer<T> comparator)
    {
        return new PriorityQueue<T>(maxSize, (a, b) => comparator.Compare(a, b) < 0, sentinelObjectSupplier);
    }

    protected int size = 0;
    private readonly int maxSize;
    private readonly T[] heap;
    private readonly PriorityQueue.LessThan<T> lessThan;
    /// <summary>
    /// Create an empty priority queue of the configured size using the specified <c>LessThan{T}</c>.
    /// </summary>
    public PriorityQueue(int maxSize, PriorityQueue.LessThan<T> lessThan) : this(maxSize, lessThan, null)
    {
    }

    /// <summary>
    /// <para>
    /// Create a priority queue that is pre-filled with sentinel objects, so that the code which uses
    /// that queue can always assume it's full and only change the top without attempting to insert any
    /// new object.
    /// </para>
    /// <para>
    /// Those sentinel values should always compare worse than any non-sentinel value (i.e., <c>LessThan</c> should always favor the non-sentinel values).
    /// </para>
    /// <para>
    /// By default, the supplier returns null, which means the queue will not be filled with
    /// sentinel values. Otherwise, the value returned will be used to pre-populate the queue.
    /// </para>
    /// <para>
    /// If this method is extended to return a non-null value, then the following usage pattern is
    /// recommended:
    /// </para>
    /// <code>
    /// PriorityQueue&lt;MyObject&gt; pq = new PriorityQueue&lt;MyObject&gt;(numHits, lessThan);
    /// // save the 'top' element, which is guaranteed to not be null.
    /// MyObject pqTop = pq.top();
    /// &lt;...&gt;
    /// // now in order to add a new element, which is 'better' than top (after
    /// // you've verified it is better), it is as simple as:
    /// pqTop.change().
    /// pqTop = pq.updateTop();
    /// </code>
    /// <para>
    /// <b>NOTE:</b> the given supplier will be called <c>maxSize</c> times, relying on a new object
    /// to be returned and will not check if it's null again. Therefore you should ensure any call to
    /// this method creates a new instance and behaves consistently, e.g., it cannot return null if it
    /// previously returned non-null and all returned instances must compare equal.
    /// </para>
    /// </summary>
    public PriorityQueue(int maxSize, PriorityQueue.LessThan<T> lessThan, Func<T>? sentinelObjectSupplier)
    {
        int heapSize;
        if (0 == maxSize)
        {
            // We allocate 1 extra to avoid if statement in top()
            heapSize = 2;
        }
        else
        {
            if ((maxSize < 0) || (maxSize >= ArrayUtil.MAX_ARRAY_LENGTH))
            {
                // Throw exception to prevent confusing OOME:
                throw new ArgumentException("maxSize must be >= 0 and < " + ArrayUtil.MAX_ARRAY_LENGTH + "; got: " + maxSize);
            }

            // NOTE: we add +1 because all access to heap is
            // 1-based not 0-based.  heap[0] is unused.
            heapSize = maxSize + 1;
        }

        // T is an unbounded type, so this unchecked cast works always.
        T[] h = (T[])(new T[heapSize]);
        this.heap = h;
        this.maxSize = maxSize;
        this.lessThan = lessThan;
        if (sentinelObjectSupplier is null)
        {
            return;
        }

        // If sentinel objects are supported, populate the queue with them
        T? sentinel = sentinelObjectSupplier.Get();
        if (sentinel != null)
        {
            heap[1] = sentinel;
            for (int i = 2; i < heap.Length; i++)
            {
                heap[i] = sentinelObjectSupplier.Get();
            }

            size = maxSize;
        }
    }

    /// <summary>
    /// <para>
    /// Adds all elements of the collection into the queue. This method should be preferred over
    /// calling <see cref="Add(T)"/> in loop if all elements are known in advance as it builds queue
    /// faster.
    /// </para>
    /// <para>
    /// If one tries to add more objects than the maxSize passed in the constructor, an <see cref="IndexOutOfRangeException"/> is thrown. Which may result in parts of elements added into the
    /// queue, but the heap is still stay in correct state. In this case, if caller wants to readd or
    /// <see cref="UpdateTop(T)"/> with remaining elements, it should skip(continue) consumed elements
    /// with the delta size of queue.
    /// </para>
    /// </summary>
    public virtual void AddAll(ICollection<T> elements)
    {
        // Heap with size S always takes first S elements of the array,
        // and thus it's safe to fill array further - no actual non-sentinel value will be overwritten.
        try
        {
            foreach (T element in elements)
            {
                this.heap[size + 1] = element;
                this.size++;
            }
        }
        finally
        {
            // The loop goes down to 1 as heap is 1-based not 0-based.
            for (int i = (size >>> 1); i >= 1; i--)
            {
                DownHeap(i);
            }
        }
    }

    /// <summary>
    /// <para>
    /// Adds all elements of the stream into the queue. This method should be preferred over calling
    /// <see cref="Add(T)"/> in loop if all elements are known in advance as it builds queue faster.
    /// </para>
    /// <para>
    /// If one needs to map or filter element in the iteration of elements in this method, call this
    /// method with elements wrapped by <c>Stream.Map(Func)</c> or <c>Stream.Filter(Predicate)</c>, etc. In these cases, this method should be preferred over calling
    /// <see cref="AddAll(Stream{T})"/>.
    /// </para>
    /// <para>
    /// If one tries to add more objects than the maxSize passed in the constructor, an <see cref="IndexOutOfRangeException"/> is thrown. Which may result in parts of elements added into the
    /// queue, but the heap is still stay in correct state. In this case, if caller wants to readd or
    /// <see cref="UpdateTop(T)"/> with remaining elements, it should use a new stream, and use <c>Stream.Skip(long)</c> to skip consumed elements with the delta size of queue.
    /// </para>
    /// </summary>
    public virtual void AddAll(Stream<T> elements)
    {
        // Heap with size S always takes first S elements of the array,
        // and thus it's safe to fill array further - no actual non-sentinel value will be overwritten.
        try
        {
            elements.ForEachOrdered((element) =>
            {
                this.heap[size + 1] = element;
                this.size++;
            });
        }
        finally
        {
            // The loop goes down to 1 as heap is 1-based not 0-based.
            for (int i = (size >>> 1); i >= 1; i--)
            {
                DownHeap(i);
            }
        }
    }

    /// <summary>
    /// Adds an Object to a PriorityQueue in log(size) time. If one tries to add more objects than
    /// maxSize from initialize an <see cref="IndexOutOfRangeException"/> is thrown.
    /// </summary>
    /// <returns>the new 'top' element in the queue.</returns>
    public T? Add(T element)
    {
        // don't modify size until we know heap access didn't throw AIOOB.
        int index = size + 1;
        heap[index] = element;
        size = index;
        UpHeap(index);
        return heap[1];
    }

    /// <summary>
    /// Adds an Object to a PriorityQueue in log(size) time. It returns the object (if any) that was
    /// dropped off the heap because it was full. This can be the given parameter (in case it is
    /// smaller than the full heap's minimum, and couldn't be added), or another object that was
    /// previously the smallest value in the heap and now has been replaced by a larger one, or null if
    /// the queue wasn't yet full with maxSize elements.
    /// </summary>
    public virtual T? InsertWithOverflow(T element)
    {
        if (size < maxSize)
        {
            Add(element);
            return default(T);
        }
        else if (size > 0 && lessThan(heap[1], element))
        {
            T? ret = heap[1];
            heap[1] = element;
            UpdateTop();
            return ret;
        }
        else
        {
            return element;
        }
    }

    /// <summary>
    /// Returns the least element of the PriorityQueue in constant time.
    /// </summary>
    public T? Top()
    {
        // We don't need to check size here: if maxSize is 0,
        // then heap is length 2 array with both entries null.
        // If size is 0 then heap[1] is already null.
        return heap[1];
    }

    /// <summary>
    /// Removes and returns the least element of the PriorityQueue in log(size) time.
    /// </summary>
    public T? Pop()
    {
        if (size > 0)
        {
            // save first value
            T? result = heap[1];
            // move last to first
            heap[1] = heap[size];
            // permit GC of objects
            heap[size] = default(T);
            size--;
            // adjust heap
            DownHeap(1);
            return result;
        }
        else
        {
            return default(T);
        }
    }

    /// <summary>
    /// Should be called when the Object at top changes values. Still log(n) worst case, but it's at
    /// least twice as fast to
    ///
    /// <code>
    /// pq.top().change();
    /// pq.updateTop();
    /// </code>
    ///
    /// instead of
    ///
    /// <code>
    /// o = pq.pop();
    /// o.change();
    /// pq.push(o);
    /// </code>
    /// </summary>
    /// <returns>the new 'top' element.</returns>
    public T? UpdateTop()
    {
        DownHeap(1);
        return heap[1];
    }

    /// <summary>
    /// Replace the top of the pq with <c>newTop</c> and run <see cref="UpdateTop()"/>.
    /// </summary>
    public T? UpdateTop(T newTop)
    {
        heap[1] = newTop;
        return UpdateTop();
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
        Arrays.Fill(heap, 0, size + 1, default(T));
        size = 0;
    }

    /// <summary>
    /// Moves the contents of this queue into a new array created by <c>newArray</c>, lowest items
    /// first
    /// </summary>
    public virtual T[] DrainToArrayLowestFirst(IntFunction<T[]> newArray)
    {
        T[] array = newArray(size);
        for (int i = 0; i < array.Length; i++)
        {
            array[i] = Pop();
        }

        return array;
    }

    /// <summary>
    /// Moves the contents of this queue into a new array created by <c>newArray</c>, highest items
    /// first
    /// </summary>
    public virtual T[] DrainToArrayHighestFirst(IntFunction<T[]> newArray)
    {
        T[] array = newArray(size);
        for (int i = array.Length - 1; i >= 0; i--)
        {
            array[i] = Pop();
        }

        return array;
    }

    protected virtual bool UpHeap(int origPos)
    {
        int i = origPos;
        // save bottom node
        T? node = heap[i];
        int j = i >>> 1;
        while (j > 0 && lessThan(node, heap[j]))
        {
            // shift parents down
            heap[i] = heap[j];
            i = j;
            j = j >>> 1;
        }

        // install saved node
        heap[i] = node;
        return i != origPos;
    }

    protected virtual void DownHeap(int i)
    {
        // save top node
        T? node = heap[i];
        // find smaller child
        int j = i << 1;
        int k = j + 1;
        if (k <= size && lessThan(heap[k], heap[j]))
        {
            j = k;
        }

        while (j <= size && lessThan(heap[j], node))
        {
            // shift up child
            heap[i] = heap[j];
            i = j;
            j = i << 1;
            k = j + 1;
            if (k <= size && lessThan(heap[k], heap[j]))
            {
                j = k;
            }
        }

        // install saved node
        heap[i] = node;
    }

    /// <summary>
    /// This method returns the internal heap array as Object[].
    /// </summary>
    /// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
    protected internal T?[] GetHeapArray()
    {
        return heap;
    }

    public virtual IPeekableEnumerator<T?> GetEnumerator()
    {
        return new AnonymousIEnumerator(this);
    }

    IEnumerator<T> IEnumerable<T>.GetEnumerator()
    {
        return GetEnumerator();
    }

    IEnumerator IEnumerable.GetEnumerator()
    {
        return GetEnumerator();
    }

    private sealed class AnonymousIEnumerator : JavaIteratorAdapter<T?>
    {
        internal int i = 1;
        public override bool HasNext()
        {
            return i <= this.pclass.size;
        }

        public override T? Next()
        {
            if (HasNext() == false)
            {
                throw new NoSuchElementException();
            }

            return this.pclass.heap[i++];
        }

        private readonly PriorityQueue<T> pclass;
        public AnonymousIEnumerator(PriorityQueue<T> pclass)
        {
            this.pclass = pclass;
        }
    }
}
