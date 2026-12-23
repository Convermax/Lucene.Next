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

namespace Lucene.Index;
internal sealed class ConcurrentApproximatePriorityQueue<T>
{
    internal static readonly int MIN_CONCURRENCY = 1;
    internal static readonly int MAX_CONCURRENCY = 256;
    private static int GetConcurrency()
    {
        int coreCount = Runtime.GetRuntime().AvailableProcessors();
        // Aim for ~4 entries per slot when indexing with one thread per CPU core. The trade-off is
        // that if we set the concurrency too high then we'll completely lose the bias towards larger
        // DWPTs. And if we set it too low then we risk seeing contention.
        int concurrency = coreCount / 4;
        concurrency = Math.Max(MIN_CONCURRENCY, concurrency);
        concurrency = Math.Min(MAX_CONCURRENCY, concurrency);
        return concurrency;
    }

    internal readonly int concurrency;
    internal readonly Lock[] locks;
    internal readonly ApproximatePriorityQueue<T>[] queues;
    internal ConcurrentApproximatePriorityQueue() : this(GetConcurrency())
    {
    }

    internal ConcurrentApproximatePriorityQueue(int concurrency)
    {
        if (concurrency < MIN_CONCURRENCY || concurrency > MAX_CONCURRENCY)
        {
            throw new ArgumentException("concurrency must be in [" + MIN_CONCURRENCY + ", " + MAX_CONCURRENCY + "], got " + concurrency);
        }

        this.concurrency = concurrency;
        locks = new Lock[concurrency];
        ApproximatePriorityQueue<T>[] queues = new ApproximatePriorityQueue<T>[concurrency];
        this.queues = queues;
        for (int i = 0; i < concurrency; ++i)
        {
            locks[i] = new Lock();//new System.Threading.Lock();
            queues[i] = new ApproximatePriorityQueue<T>();
        }
    }

    internal void Add(T entry, long weight)
    {
        // Seed the order in which to look at entries based on the current thread. This helps distribute
        // entries across queues and gives a bit of thread affinity between entries and threads, which
        // can't hurt.
        int threadHash = Thread.CurrentThread.GetHashCode() & 0xFFFF;
        for (int i = 0; i < concurrency; ++i)
        {
            int cindex = (threadHash + i) % concurrency;
            Lock clock = locks[cindex];
            ApproximatePriorityQueue<T> cqueue = queues[cindex];
            if (clock.TryLock())
            {
                try
                {
                    cqueue.Add(entry, weight);
                    return;
                }
                finally
                {
                    clock.Unlock();
                }
            }
        }

        int index = threadHash % concurrency;
        Lock @lock = locks[index];
        ApproximatePriorityQueue<T> queue = queues[index];
        @lock.Lock();
        try
        {
            queue.Add(entry, weight);
        }
        finally
        {
            @lock.Unlock();
        }
    }

    internal object Poll(Predicate<T> predicate)
    {
        int threadHash = Thread.CurrentThread.GetHashCode() & 0xFFFF;
        for (int i = 0; i < concurrency; ++i)
        {
            int index = (threadHash + i) % concurrency;
            Lock @lock = locks[index];
            ApproximatePriorityQueue<T> queue = queues[index];
            if (@lock.TryLock())
            {
                try
                {
                    object? entry = queue.Poll(predicate);
                    if (entry != null)
                    {
                        return entry;
                    }
                }
                finally
                {
                    @lock.Unlock();
                }
            }
        }

        for (int i = 0; i < concurrency; ++i)
        {
            int index = (threadHash + i) % concurrency;
            Lock @lock = locks[index];
            ApproximatePriorityQueue<T> queue = queues[index];
            @lock.Lock();
            try
            {
                object? entry = queue.Poll(predicate);
                if (entry != null)
                {
                    return entry;
                }
            }
            finally
            {
                @lock.Unlock();
            }
        }

        return default;
    }

    // Only used for assertions
    internal bool Contains(object o)
    {
        bool assertionsAreEnabled = false;
        // Intentional side-effect!!!
        if (Asserts.Enabled && !((assertionsAreEnabled = true) == true))
            throw new InvalidOperationException("(assertionsAreEnabled=true)==true");
        if (assertionsAreEnabled == false)
        {
            throw new InvalidOperationException("contains should only be used for assertions");
        }

        for (int i = 0; i < concurrency; ++i)
        {
            Lock @lock = locks[i];
            ApproximatePriorityQueue<T> queue = queues[i];
            @lock.Lock();
            try
            {
                if (queue.Contains(o))
                {
                    return true;
                }
            }
            finally
            {
                @lock.Unlock();
            }
        }

        return false;
    }

    internal bool Remove(T o)
    {
        for (int i = 0; i < concurrency; ++i)
        {
            Lock @lock = locks[i];
            ApproximatePriorityQueue<T> queue = queues[i];
            @lock.Lock();
            try
            {
                if (queue.Remove(o))
                {
                    return true;
                }
            }
            finally
            {
                @lock.Unlock();
            }
        }

        return false;
    }
}