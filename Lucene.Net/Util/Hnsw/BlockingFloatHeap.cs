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

namespace Org.Apache.Lucene.Util.Hnsw;
public sealed class BlockingFloatHeap
{
    private readonly int maxSize;
    private readonly float[] heap;
    private readonly ReentrantLock @lock;
    private int size;
    public BlockingFloatHeap(int maxSize)
    {
        this.maxSize = maxSize;
        this.heap = new float[maxSize + 1];
        this.@lock = new ReentrantLock();
        this.size = 0;
    }

    /// <summary>
    /// Inserts a value into this heap.
    /// 
    /// <p>If the number of values would exceed the heap's maxSize, the least value is discarded
    /// </summary>
    /// <param name = "value">the value to add</param>
    /// <returns>the new 'top' element in the queue.</returns>
    public float Offer(float value)
    {
        @lock.Lock();
        try
        {
            if (size < maxSize)
            {
                Push(value);
                return heap[1];
            }
            else
            {
                if (value >= heap[1])
                {
                    UpdateTop(value);
                }

                return heap[1];
            }
        }
        finally
        {
            @lock.Unlock();
        }
    }

    /// <summary>
    /// Inserts array of values into this heap.
    /// 
    /// <p>Values must be sorted in ascending order.
    /// </summary>
    /// <param name = "values">a set of values to insert, must be sorted in ascending order</param>
    /// <param name = "len">number of values from the {@code values} array to insert</param>
    /// <returns>the new 'top' element in the queue.</returns>
    public float Offer(float[] values, int len)
    {
        @lock.Lock();
        try
        {
            for (int i = len - 1; i >= 0; i--)
            {
                if (size < maxSize)
                {
                    Push(values[i]);
                }
                else
                {
                    if (values[i] >= heap[1])
                    {
                        UpdateTop(values[i]);
                    }
                    else
                    {
                        break;
                    }
                }
            }

            return heap[1];
        }
        finally
        {
            @lock.Unlock();
        }
    }

    /// <summary>
    /// Removes and returns the head of the heap
    /// </summary>
    /// <returns>the head of the heap, the smallest value</returns>
    /// <exception cref = "IllegalStateException">if the heap is empty</exception>
    public float Poll()
    {
        if (size > 0)
        {
            float result;
            @lock.Lock();
            try
            {
                // save first value
                result = heap[1];
                // move last to first
                heap[1] = heap[size];
                size--;
                // adjust heap
                DownHeap(1);
            }
            finally
            {
                @lock.Unlock();
            }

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
        @lock.Lock();
        try
        {
            return heap[1];
        }
        finally
        {
            @lock.Unlock();
        }
    }

    /// <summary>
    /// Returns the number of elements in this heap.
    /// </summary>
    /// <returns>the number of elements in this heap</returns>
    public int Size()
    {
        @lock.Lock();
        try
        {
            return size;
        }
        finally
        {
            @lock.Unlock();
        }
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