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
public abstract class PriorityQueue<T> : IEnumerable<T>
{
    private int size = 0;
    private readonly int maxSize;
    private readonly T[] heap;
    /// <summary>
    /// Create an empty priority queue of the configured size.
    /// </summary>
    public PriorityQueue(int maxSize) : this(maxSize, (() => null))
    {
    }

    /// <summary>
    /// Create a priority queue that is pre-filled with sentinel objects, so that the code which uses
    /// that queue can always assume it's full and only change the top without attempting to insert any
    /// new object.
    /// 
    /// <p>Those sentinel values should always compare worse than any non-sentinel value (i.e., {@link
    /// #lessThan} should always favor the non-sentinel values).
    /// 
    /// <p>By default, the supplier returns null, which means the queue will not be filled with
    /// sentinel values. Otherwise, the value returned will be used to pre-populate the queue.
    /// 
    /// <p>If this method is extended to return a non-null value, then the following usage pattern is
    /// recommended:
    /// 
    /// <pre class="prettyprint">
    /// PriorityQueue&lt;MyObject&gt; pq = new MyQueue&lt;MyObject&gt;(numHits);
    /// // save the 'top' element, which is guaranteed to not be null.
    /// MyObject pqTop = pq.top();
    /// &lt;...&gt;
    /// // now in order to add a new element, which is 'better' than top (after
    /// // you've verified it is better), it is as simple as:
    /// pqTop.change().
    /// pqTop = pq.updateTop();
    /// </pre>
    /// 
    /// <b>NOTE:</b> the given supplier will be called {@code maxSize} times, relying on a new object
    /// to be returned and will not check if it's null again. Therefore you should ensure any call to
    /// this method creates a new instance and behaves consistently, e.g., it cannot return null if it
    /// previously returned non-null and all returned instances must {@link #lessThan compare equal}.
    /// </summary>
    public PriorityQueue(int maxSize, Func<T> sentinelObjectSupplier)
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
                throw new ArgumentException("maxSize must be >= 0 and < " + (ArrayUtil.MAX_ARRAY_LENGTH) + "; got: " + maxSize);
            }

            // NOTE: we add +1 because all access to heap is
            // 1-based not 0-based.  heap[0] is unused.
            heapSize = maxSize + 1;
        }

        // T is an unbounded type, so this unchecked cast works always.
        T[] h = (T[])(new object[heapSize]);
        this.heap = h;
        this.maxSize = maxSize;
        // If sentinel objects are supported, populate the queue with them
        T sentinel = sentinelObjectSupplier.Get();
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
    /// Adds all elements of the collection into the queue. This method should be preferred over
    /// calling {@link #add(Object)} in loop if all elements are known in advance as it builds queue
    /// faster.
    /// 
    /// <p>If one tries to add more objects than the maxSize passed in the constructor, an {@link
    /// ArrayIndexOutOfBoundsException} is thrown.
    /// </summary>
    public virtual void AddAll(Collection<T> elements)
    {
        if (this.size + elements.Count > this.maxSize)
        {
            throw new IndexOutOfBoundsException("Cannot add " + elements.Count + " elements to a queue with remaining capacity: " + (maxSize - size));
        }

        // Heap with size S always takes first S elements of the array,
        // and thus it's safe to fill array further - no actual non-sentinel value will be overwritten.
        IEnumerator<T> iterator = elements.GetEnumerator();
        while (iterator.HasNext())
        {
            this.heap[size + 1] = iterator.Next();
            this.size++;
        }

        // The loop goes down to 1 as heap is 1-based not 0-based.
        for (int i = (size >>> 1); i >= 1; i--)
        {
            DownHeap(i);
        }
    }

    /// <summary>
    /// Determines the ordering of objects in this priority queue. Subclasses must define this one
    /// method.
    /// </summary>
    /// <returns><code>true</code> iff parameter <code>a</code> is less than parameter <code>b</code>.</returns>
    protected abstract bool LessThan(T a, T b);
    /// <summary>
    /// Adds an Object to a PriorityQueue in log(size) time. If one tries to add more objects than
    /// maxSize from initialize an {@link ArrayIndexOutOfBoundsException} is thrown.
    /// </summary>
    /// <returns>the new 'top' element in the queue.</returns>
    public T Add(T element)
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
    public virtual T InsertWithOverflow(T element)
    {
        if (size < maxSize)
        {
            Add(element);
            return null;
        }
        else if (size > 0 && LessThan(heap[1], element))
        {
            T ret = heap[1];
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
    public T Top()
    {
        // We don't need to check size here: if maxSize is 0,
        // then heap is length 2 array with both entries null.
        // If size is 0 then heap[1] is already null.
        return heap[1];
    }

    /// <summary>
    /// Removes and returns the least element of the PriorityQueue in log(size) time.
    /// </summary>
    public T Pop()
    {
        if (size > 0)
        {
            // save first value
            T result = heap[1];
            // move last to first
            heap[1] = heap[size];
            // permit GC of objects
            heap[size] = null;
            size--;
            // adjust heap
            DownHeap(1);
            return result;
        }
        else
        {
            return null;
        }
    }

    /// <summary>
    /// Should be called when the Object at top changes values. Still log(n) worst case, but it's at
    /// least twice as fast to
    /// 
    /// <pre class="prettyprint">
    /// pq.top().change();
    /// pq.updateTop();
    /// </pre>
    /// 
    /// instead of
    /// 
    /// <pre class="prettyprint">
    /// o = pq.pop();
    /// o.change();
    /// pq.push(o);
    /// </pre>
    /// </summary>
    /// <returns>the new 'top' element.</returns>
    public T UpdateTop()
    {
        DownHeap(1);
        return heap[1];
    }

    /// <summary>
    /// Replace the top of the pq with {@code newTop} and run {@link #updateTop()}.
    /// </summary>
    public T UpdateTop(T newTop)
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
        for (int i = 0; i <= size; i++)
        {
            heap[i] = null;
        }

        size = 0;
    }

    /// <summary>
    /// Removes an existing element currently stored in the PriorityQueue. Cost is linear with the size
    /// of the queue. (A specialization of PriorityQueue which tracks element positions would provide a
    /// constant remove time but the trade-off would be extra cost to all additions/insertions)
    /// </summary>
    public bool Remove(T element)
    {
        for (int i = 1; i <= size; i++)
        {
            if (heap[i] == element)
            {
                heap[i] = heap[size];
                // permit GC of objects
                heap[size] = null;
                size--;
                if (i <= size)
                {
                    if (!UpHeap(i))
                    {
                        DownHeap(i);
                    }
                }

                return true;
            }
        }

        return false;
    }

    private bool UpHeap(int origPos)
    {
        int i = origPos;
        // save bottom node
        T node = heap[i];
        int j = i >>> 1;
        while (j > 0 && LessThan(node, heap[j]))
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

    private void DownHeap(int i)
    {
        // save top node
        T node = heap[i];
        // find smaller child
        int j = i << 1;
        int k = j + 1;
        if (k <= size && LessThan(heap[k], heap[j]))
        {
            j = k;
        }

        while (j <= size && LessThan(heap[j], node))
        {
            // shift up child
            heap[i] = heap[j];
            i = j;
            j = i << 1;
            k = j + 1;
            if (k <= size && LessThan(heap[k], heap[j]))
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
    /// <remarks>@lucene.internal</remarks>
    protected object[] GetHeapArray()
    {
        return heap;
    }

    public virtual IEnumerator<T> GetEnumerator()
    {
        return new AnonymousIEnumerator(this);
    }

    private sealed class AnonymousIEnumerator : IEnumerator<T>
    {
        internal int i = 1;
        public bool HasNext()
        {
            return i <= this.pclass.size;
        }

        public T Next()
        {
            if (HasNext() == false)
            {
                throw new NoSuchElementException();
            }

            return this.pclass.heap[i++];
        }

        T System.Collections.Generic.IEnumerator<T>.Current
        {
            get
            {
                throw new NotImplementedException();
            }
        }

        public bool MoveNext()
        {
            throw new NotImplementedException();
        }

        public void Reset()
        {
            throw new NotImplementedException();
        }

        object System.Collections.IEnumerator.Current
        {
            get
            {
                throw new NotImplementedException();
            }
        }

        public void Dispose()
        {
            throw new NotImplementedException();
        }

        private readonly PriorityQueue pclass;
        public AnonymousIEnumerator(PriorityQueue pclass)
        {
            this.pclass = pclass;
        }
    }

    System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator()
    {
        return GetEnumerator();
    }
}