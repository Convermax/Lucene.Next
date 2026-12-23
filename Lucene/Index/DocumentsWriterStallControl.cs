using Lucene.Util;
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
public sealed class DocumentsWriterStallControl
{
    private volatile bool stalled;
    // only with assert
    private int numWaiting;
    // only with assert
    private bool wasStalled;
    // only with assert
    private readonly Dictionary<ThreadWrapper, bool> waiting = new IdentityHashMap<ThreadWrapper, bool>();
    /// <summary>
    /// Update the stalled flag status. This method will set the stalled flag to <code>true</code> iff
    /// the number of flushing {@link DocumentsWriterPerThread} is greater than the number of active
    /// {@link DocumentsWriterPerThread}. Otherwise it will reset the {@link
    /// DocumentsWriterStallControl} to healthy and release all threads waiting on {@link
    /// #waitIfStalled()}
    /// </summary>
    internal void UpdateStalled(bool stalled)
    {
        lock (this)
        {
            if (this.stalled != stalled)
            {
                this.stalled = stalled;
                if (stalled)
                {
                    wasStalled = true;
                }

                this.NotifyAll();
            }
        }
    }

    /// <summary>
    /// Blocks if documents writing is currently in a stalled state.
    /// </summary>
    internal void WaitIfStalled()
    {
        if (stalled)
        {
            lock (this)
            {
                if (stalled)
                {
                    // react on the first wakeup call!
                    // don't loop here, higher level logic will re-stall!
                    try
                    {
                        IncWaiters();
                        // Defensive, in case we have a concurrency bug that fails to .notify/All our thread:
                        // just wait for up to 1 second here, and let caller re-stall if it's still needed:
                        this.Wait(1000);
                        DecrWaiters();
                    }
                    catch (System.Threading.ThreadInterruptedException e)
                    {
                        throw new Util.ThreadInterruptedException(e);
                    }
                }
            }
        }
    }

    internal bool AnyStalledThreads()
    {
        return stalled;
    }

    private void IncWaiters()
    {
        numWaiting++;
        if (Asserts.Enabled && !(waiting.Put(Thread.CurrentThread, true) == null))
            throw new InvalidOperationException("waiting.Put(Thread.CurrentThread(),true)==null");
        if (Asserts.Enabled && !(numWaiting > 0))
            throw new InvalidOperationException("numWaiting>0");
    }

    private void DecrWaiters()
    {
        numWaiting--;
        if (Asserts.Enabled && !(waiting.Remove(Thread.CurrentThread) != null))
            throw new InvalidOperationException("waiting.Remove(Thread.CurrentThread())!=null");
        if (Asserts.Enabled && !(numWaiting >= 0))
            throw new InvalidOperationException("numWaiting>=0");
    }

    internal bool HasBlocked()
    {
        lock (this)
        {
            // for tests
            return numWaiting > 0;
        }
    }

    internal int GetNumWaiting()
    {
        lock (this)
        {
            // for tests
            return numWaiting;
        }
    }

    internal bool IsHealthy()
    {
        // for tests
        // volatile read!
        return !stalled;
    }

    internal bool IsThreadQueued(ThreadWrapper t)
    {
        lock (this)
        {
            // for tests
            return waiting.ContainsKey(t);
        }
    }

    internal bool WasStalled()
    {
        lock (this)
        {
            // for tests
            return wasStalled;
        }
    }
}