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
public class CloseableThreadLocal<T> : IDisposable
    where T : class
{
    private ThreadLocal<WeakReference<T>> tl = new ThreadLocal<WeakReference<T>>();
    // Use a WeakHashMap so that if a Thread exits and is
    // GC'able, its entry may be removed:
    private IDictionary<ThreadWrapper, T> hardRefs = new WeakHashMap<ThreadWrapper, T>();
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
            T iv = InitialValue();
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
        tl.Value = (new WeakReference<T>(@object));
        lock (hardRefs)
        {
            hardRefs.Put<ThreadWrapper, T>(ThreadWrapper.Create(Thread.CurrentThread), @object);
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
            List<ThreadWrapper> toRemove = new List<ThreadWrapper>();
            for (IEnumerator<ThreadWrapper> it = hardRefs.KeySet().GetEnumerator(); it.MoveNext();)
            {
                ThreadWrapper t = it.Current;
                if (!t.IsAlive())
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
        }

        tl = null;
    }
}