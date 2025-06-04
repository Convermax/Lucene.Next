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

namespace Lucene.Util;
public sealed class TernaryLongHeap
{
    private readonly int initialCapacity;
    private long[] heap;
    private int size = 0;
    private static readonly int ARITY = 3;
    /// <summary>
    /// Constructs a heap with specified size and initializes all elements with the given value.
    /// </summary>
    /// <param name = "size">the number of elements to initialize in the heap.</param>
    /// <param name = "initialValue">the value to fill the heap with.</param>
    public TernaryLongHeap(int size, long initialValue) : this(size <= 0 ? 1 : size)
    {
        DummyArrays.Fill(heap, 1, size + 1, initialValue);
        this.size = size;
    }

    /// <summary>
    /// Create an empty priority queue of the configured initial size.
    /// </summary>
    /// <param name = "initialCapacity">the initial capacity of the heap</param>
    public TernaryLongHeap(int initialCapacity)
    {
        if (initialCapacity < 1 || initialCapacity >= ArrayUtil.MAX_ARRAY_LENGTH)
        {
            // Throw exception to prevent confusing OOME:
            throw new ArgumentException("initialCapacity must be > 0 and < " + (ArrayUtil.MAX_ARRAY_LENGTH - 1) + "; got: " + initialCapacity);
        }

        // NOTE: we add +1 because all access to heap is 1-based not 0-based.  heap[0] is unused.
        int heapSize = initialCapacity + 1;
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
        TernaryLongHeap.UpHeap(heap, size, ARITY);
        return heap[1];
    }

    /// <summary>
    /// Adds a value to an TernaryLongHeap in log(size) time. If the number of values would exceed the
    /// heap's initialCapacity, the least value is discarded.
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
    /// Returns the least element of the TernaryLongHeap in constant time. It is up to the caller to
    /// verify that the heap is not empty; no checking is done, and if no elements have been added, 0
    /// is returned.
    /// </summary>
    public long Top()
    {
        return heap[1];
    }

    /// <summary>
    /// Removes and returns the least element of the PriorityQueue in log(size) time.
    /// </summary>
    /// <exception cref = "IllegalStateException">if the TernaryLongHeap is empty.</exception>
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
            TernaryLongHeap.DownHeap(heap, 1, size, ARITY);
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
    /// <pre><code class="language-java">
    /// pq.updateTop(value);
    /// </code></pre>
    /// 
    /// <p>instead of
    /// 
    /// <pre><code class="language-java">
    /// pq.pop();
    /// pq.push(value);
    /// </code></pre>
    /// 
    /// <p>Calling this method on an empty TernaryLongHeap has no visible effect.
    /// </summary>
    /// <param name = "value">the new element that is less than the current top.</param>
    /// <returns>the new 'top' element after shuffling the heap.</returns>
    public long UpdateTop(long value)
    {
        heap[1] = value;
        TernaryLongHeap.DownHeap(heap, 1, size, ARITY);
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

    public void PushAll(TernaryLongHeap other)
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

    /// <summary>
    /// Restores heap order by moving an element up the heap until it finds its proper position. Works
    /// with heaps of any arity (number of children per node).
    /// </summary>
    /// <param name = "heap">the heap array (1-based indexing)</param>
    /// <param name = "i">the index of the element to move up</param>
    /// <param name = "arity">the number of children each node can have</param>
    internal static void UpHeap(long[] heap, int i, int arity)
    {
        // save bottom value
        long value = heap[i];
        while (i > 1)
        {
            // parent formula for 1-based indexing
            int parent = ((i - 2) / arity) + 1;
            long parentVal = heap[parent];
            if (value >= parentVal)
                break;
            // shift parent down
            heap[i] = parentVal;
            i = parent;
        }

        // install saved value
        heap[i] = value;
    }

    /// <summary>
    /// Restores heap order by moving an element down the heap until it finds its proper position.
    /// Works with heaps of any arity (number of children per node).
    /// </summary>
    /// <param name = "heap">the heap array (1-based indexing)</param>
    /// <param name = "i">the index of the element to move down</param>
    /// <param name = "size">the current size of the heap</param>
    /// <param name = "arity">the number of children each node can have</param>
    internal static void DownHeap(long[] heap, int i, int size, int arity)
    {
        // save top value
        long value = heap[i];
        for (;;)
        {
            // first child formula for 1-based indexing
            int firstChild = arity * (i - 1) + 2;
            // i is a leaf
            if (firstChild > size)
                break;
            int lastChild = Math.Min(firstChild + arity - 1, size);
            // find the smallest child in [firstChild, lastChild]
            int best = firstChild;
            long bestVal = heap[firstChild];
            for (int c = firstChild + 1; c <= lastChild; c++)
            {
                long v = heap[c];
                if (v < bestVal)
                {
                    bestVal = v;
                    best = c;
                }
            }

            if (bestVal >= value)
                break;
            heap[i] = bestVal;
            i = best;
        }

        // install saved value
        heap[i] = value;
    }

    public long this[int i]
    {
        get
        {
            return Get(i);
        }
    }
}