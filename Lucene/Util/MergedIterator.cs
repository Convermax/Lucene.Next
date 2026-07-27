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
public sealed class MergedIterator<T> : Java2CSAdapterIterator<T>, IPeekableEnumerator<T>
    where T: IComparable<T>
{
    private T current;
    private readonly PriorityQueue<SubIterator<T>> queue;
    private readonly SubIterator<T>[] top;
    private readonly bool removeDuplicates;
    private int numTop;

    public MergedIterator(params IPeekableEnumerator<T>[] iterators) : this(true, iterators)
    {
    }

    public MergedIterator(bool removeDuplicates, params IPeekableEnumerator<T>[] iterators)
    {
        this.removeDuplicates = removeDuplicates;
        queue = PriorityQueue<SubIterator<T>>.UsingComparator(iterators.Length, Comparator.Comparing(((SubIterator<T> it) => it.current)).ThenComparingInt(((it) => it.index)));
        top = new SubIterator<T>[iterators.Length];
        int index = 0;
        foreach (IPeekableEnumerator<T> iterator in iterators)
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

    public override bool HasNext()
    {
        if (queue.Size() > 0)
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

    public override T Next()
    {
        // restore queue
        PushTop();
        // gather equal top elements
        if (queue.Size() > 0)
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
            Trace.Fail("numTop==0");
        top[numTop++] = queue.Pop();
        if (removeDuplicates)
        {
            // extract all subs from the queue that have the same top element
            while (queue.Size() != 0 && queue.Top().current.Equals(top[0].current))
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


    private class SubIterator<I>
        where I: IComparable<I>
    {
        internal IPeekableEnumerator<I> iterator;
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
}
