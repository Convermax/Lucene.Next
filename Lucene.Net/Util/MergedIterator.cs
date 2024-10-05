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
using System.Collections;

namespace Lucene.Util;
public sealed class MergedIterator<T> : IEnumerator<T>
    where T: IComparable<T>
{
    private T current;
    private readonly PriorityQueue<SubIterator<T>> queue;
    private readonly SubIterator<T>[] top;
    private readonly bool removeDuplicates;
    private int numTop;

    public T Current => throw new NotImplementedException();

    object IEnumerator.Current => throw new NotImplementedException();

    public MergedIterator(params IEnumerator<T>[] iterators) : this(true, iterators)
    {
    }

    public MergedIterator(bool removeDuplicates, params IEnumerator<T>[] iterators)
    {
        this.removeDuplicates = removeDuplicates;
        queue = PriorityQueue.UsingComparator(iterators.Length, Comparator.Comparing(((it) => it.current)).ThenComparingInt(((it) => it.index)));
        top = new SubIterator[iterators.Length];
        int index = 0;
        foreach (IEnumerator<T> iterator in iterators)
        {
            if (iterator.HasNext())
            {
                SubIterator<T> sub = new SubIterator<T>();
                sub.current = iterator.Next();
                sub.iterator = iterator;
                sub.index = index++;
                queue.Add(sub);
            }
        }
    }

    public bool HasNext()
    {
        if (queue.Count() > 0)
        {
            return true;
        }

        for (int i = 0; i < numTop; i++)
        {
            if (top[i].iterator.HasNext())
            {
                return true;
            }
        }

        return false;
    }

    public T Next()
    {
        // restore queue
        PushTop();
        // gather equal top elements
        if (queue.Count() > 0)
        {
            PullTop();
        }
        else
        {
            current = default(T);
        }

        if (current == null)
        {
            throw new NoSuchElementException();
        }

        return current;
    }

    public void Remove()
    {
        throw new NotSupportedException();
    }

    private void PullTop()
    {
        if (!(numTop == 0))
            Debug.Fail("numTop==0");
        top[numTop++] = queue.Pop();
        if (removeDuplicates)
        {
            // extract all subs from the queue that have the same top element
            while (queue.Count() != 0 && queue.Top().current.Equals(top[0].current))
            {
                top[numTop++] = queue.Pop();
            }
        }

        current = top[0].current;
    }

    private void PushTop()
    {
        // call next() on each top, and put back into queue
        for (int i = 0; i < numTop; i++)
        {
            if (top[i].iterator.HasNext())
            {
                top[i].current = top[i].iterator.Next();
                queue.Add(top[i]);
            }
            else
            {
                // no more elements
                top[i].current = default(T);
            }
        }

        numTop = 0;
    }

    public bool MoveNext()
    {
        throw new NotImplementedException();
    }

    public void Reset()
    {
        throw new NotImplementedException();
    }

    public void Dispose()
    {
        throw new NotImplementedException();
    }

    private class SubIterator<I>
    {
        internal IEnumerator<I> iterator;
        internal I current;
        internal int index;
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
}
