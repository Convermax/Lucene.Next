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

namespace Org.Apache.Lucene.Util;
public sealed class LongHeap
{
    private readonly int maxSize;
    private long[] heap;
    private int size = 0;
    /// <summary>
    /// Create an empty priority queue of the configured initial size.
    /// </summary>
    /// <param name = "maxSize">the maximum size of the heap, or if negative, the initial size of an unbounded
    ///     heap</param>
    public LongHeap(int maxSize)
    {
        int heapSize;
        if (maxSize < 1 || maxSize >= ArrayUtil.MAX_ARRAY_LENGTH)
        {
            // Throw exception to prevent confusing OOME:
            throw new ArgumentException("maxSize must be > 0 and < " + (ArrayUtil.MAX_ARRAY_LENGTH - 1) + "; got: " + maxSize);
        }

        // NOTE: we add +1 because all access to heap is 1-based not 0-based.  heap[0] is unused.
        heapSize = maxSize + 1;
        this.maxSize = maxSize;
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
    /// maxSize, the least value is discarded.
    /// </summary>
    /// <returns>whether the value was added (unless the heap is full, or the new value is less than the
    ///     top value)</returns>
    public bool InsertWithOverflow(long value)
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
    /// <exception cref = "IllegalStateException">if the LongHeap is empty.</exception>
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
    /// Replace the top of the pq with {@code newTop}. Should be called when the top value changes.
    /// Still log(n) worst case, but it's at least twice as fast to
    /// 
    /// <pre class="prettyprint">
    /// pq.updateTop(value);
    /// </pre>
    /// 
    /// instead of
    /// 
    /// <pre class="prettyprint">
    /// pq.pop();
    /// pq.push(value);
    /// </pre>
    /// 
    /// Calling this method on an empty LongHeap has no visible effect.
    /// </summary>
    /// <param name = "value">the new element that is less than the current top.</param>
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

    /// <summary>
    /// This method returns the internal heap array.
    /// </summary>
    /// <remarks>@lucene.internal</remarks>
     // pkg-private for testing
    internal long[] GetHeapArray()
    {
        return heap;
    }

    public long this[int i]
    {
        get
        {
            return Get(i);
        }
    }
}