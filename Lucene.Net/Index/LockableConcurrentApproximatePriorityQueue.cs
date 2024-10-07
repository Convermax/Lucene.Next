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
internal sealed class LockableConcurrentApproximatePriorityQueue<T>
    where T : class, IDummyLockLike
{
    private readonly ConcurrentApproximatePriorityQueue<T> queue;
    private readonly AtomicInt32 addAndUnlockCounter = new AtomicInt32();
    internal LockableConcurrentApproximatePriorityQueue(int concurrency)
    {
        this.queue = new ConcurrentApproximatePriorityQueue<T>(concurrency);
    }

    internal LockableConcurrentApproximatePriorityQueue()
    {
        this.queue = new ConcurrentApproximatePriorityQueue<T>();
    }

    /// <summary>
    /// Lock an entry, and poll it from the queue, in that order. If no entry can be found and locked,
    /// {@code null} is returned.
    /// </summary>
    internal T LockAndPoll()
    {
        int addAndUnlockCount;
        do
        {
            addAndUnlockCount = addAndUnlockCounter.Get();
            T entry = queue.Poll(v=>v.TryLock());
            if (entry != null)
            {
                return entry;
            } // If an entry has been added to the queue in the meantime, try again.
        }
        while (addAndUnlockCount != addAndUnlockCounter.Get());
        return null;
    }

    /// <summary>
    /// Remove an entry from the queue.
    /// </summary>
    internal bool Remove(object o)
    {
        return queue.Remove(o);
    }

    // Only used for assertions
    internal bool Contains(object o)
    {
        return queue.Contains(o);
    }

    /// <summary>
    /// Add an entry to the queue and unlock it, in that order.
    /// </summary>
    internal void AddAndUnlock(T entry, long weight)
    {
        queue.Add(entry, weight);
        entry.Unlock();
        addAndUnlockCounter.IncrementAndGet();
    }
}
public interface IDummyLockLike
{
    void Unlock();
    bool TryLock();
}