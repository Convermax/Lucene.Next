namespace Lucene.Index;

/// <summary>
/// A <see cref="ConcurrentApproximatePriorityQueue{T}"/> of <c>Lock</c> objects.
/// </summary>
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
    /// <c>null</c> is returned.
    /// </summary>
    internal T LockAndPoll()
    {
        int addAndUnlockCount;
        do
        {
            addAndUnlockCount = addAndUnlockCounter.Get();
            T? entry = (T?)queue.Poll(v => v.TryLock());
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
    internal bool Remove(T o)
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
