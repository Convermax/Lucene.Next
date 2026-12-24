namespace Lucene.Util;

/// <summary>
/// <para>
/// Java's builtin ThreadLocal has a serious flaw: it can take an arbitrarily long amount of time to
/// dereference the things you had stored in it, even once the ThreadLocal instance itself is no
/// longer referenced. This is because there is single, master map stored for each thread, which all
/// ThreadLocals share, and that master map only periodically purges "stale" entries.
/// </para>
/// <para>
/// While not technically a memory leak, because eventually the memory will be reclaimed, it can
/// take a long time and you can easily hit OutOfMemoryError because from the GC's standpoint the
/// stale entries are not reclaimable.
/// </para>
/// <para>
/// This class works around that, by only enrolling WeakReference values into the ThreadLocal, and
/// separately holding a hard reference to each stored value. When you call <c>Dispose</c>, these
/// hard references are cleared and then GC is freely able to reclaim space by objects stored in it.
/// </para>
/// <para>
/// We can not rely on <c>ThreadLocal.Remove()</c> as it only removes the value for the caller
/// thread, whereas <c>Dispose</c> takes care of all threads. You should not call <c>Dispose</c>
/// until all threads are done using the instance.
/// </para>
/// <para>
/// In contrast to <c>ThreadLocal</c> this class can't be used with value types (Java 28+).
/// Please avoid usage on classes marked with <c>ValueType</c> annotation.
/// </para>
/// </summary>
/// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
public class CloseableThreadLocal<T> : IDisposable
    where T : class
{
    private ThreadLocal<WeakReference<T>> tl = new ThreadLocal<WeakReference<T>>();
    // Use a WeakHashMap so that if a Thread exits and is
    // GC'able, its entry may be removed:
    private IDictionary<Thread, T> hardRefs = new WeakHashMap<Thread, T>();
    // Increase this to decrease frequency of purging in get:
    private static readonly int PURGE_MULTIPLIER = 20;
    // On each get or set we decrement this; when it hits 0 we
    // purge.  After purge, we set this to
    // PURGE_MULTIPLIER * stillAliveCount.  This keeps
    // amortized cost of purging linear.
    private readonly AtomicInt32 countUntilPurge = new AtomicInt32(PURGE_MULTIPLIER);
    protected virtual T? InitialValue()
    {
        return null;
    }

    public virtual T Get()
    {
        WeakReference<T>? weakRef = tl.Value;
        if (weakRef == null)
        {
            T? iv = InitialValue();
            if (iv != null)
            {
                Set(iv);
                return iv;
            }
            else
            {
                return null;
            }
        }
        else
        {
            MaybePurge();
            return weakRef.TryGetTarget(out T val) ? val : null;
        }
    }

    public virtual void Set(T @object)
    {
        tl.Value = new WeakReference<T>(@object);
        lock (hardRefs)
        {
            hardRefs.Put(Thread.CurrentThread, @object);
            MaybePurge();
        }
    }

    private void MaybePurge()
    {
        if (countUntilPurge.GetAndDecrement() == 0)
        {
            Purge();
        }
    }

    // Purge dead threads
    private void Purge()
    {
        lock (hardRefs)
        {
            int stillAliveCount = 0;
            List<Thread> toRemove = new List<Thread>();
            for (IEnumerator<Thread> it = hardRefs.KeySet().GetEnumerator(); it.MoveNext();)
            {
                Thread t = it.Current;
                if (!t.IsAlive)
                {
                    toRemove.Add(t);
                    //it.Remove();
                }
                else
                {
                    stillAliveCount++;
                }
            }

            foreach (var item in toRemove)
            {
                hardRefs.Remove(item);
            }
            int nextCount = (1 + stillAliveCount) * PURGE_MULTIPLIER;
            if (nextCount <= 0)
            {
                // defensive: int overflow!
                nextCount = 1000000;
            }

            countUntilPurge.Set(nextCount);
        }
    }

    public virtual void Dispose()
    {
        // Clear the hard refs; then, the only remaining refs to
        // all values we were storing are weak (unless somewhere
        // else is still using them) and so GC may reclaim them:
        hardRefs = null;
        // Take care of the current thread right now; others will be
        // taken care of via the WeakReferences.
        if (tl != null)
        {
            tl.Value = null;
        }

        tl = null;
    }
}
