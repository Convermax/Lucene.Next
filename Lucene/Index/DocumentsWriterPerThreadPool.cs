using Lucene.Store;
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
internal sealed class DocumentsWriterPerThreadPool : IEnumerable<DocumentsWriterPerThread>, IDisposable
{
    private readonly HashSet<DocumentsWriterPerThread> dwpts = Collections.NewSetFromMap(new IdentityHashMap<DocumentsWriterPerThread, DocumentsWriterPerThread>());
    private readonly LockableConcurrentApproximatePriorityQueue<DocumentsWriterPerThread> freeList = new LockableConcurrentApproximatePriorityQueue<DocumentsWriterPerThread>();
    private readonly Func<DocumentsWriterPerThread> dwptFactory;
    private int takenWriterPermits = 0;
    private volatile bool closed;
    internal DocumentsWriterPerThreadPool(Func<DocumentsWriterPerThread> dwptFactory)
    {
        this.dwptFactory = dwptFactory;
    }

    /// <summary>
    /// Returns the active number of {@link DocumentsWriterPerThread} instances.
    /// </summary>
    internal int Size()
    {
        lock (this)
        {
            return dwpts.Count;
        }
    }

    internal void LockNewWriters()
    {
        lock (this)
        {
            // this is similar to a semaphore - we need to acquire all permits ie. takenWriterPermits must
            // be == 0
            // any call to lockNewWriters() must be followed by unlockNewWriters() otherwise we will
            // deadlock at some
            // point
            if (Asserts.Enabled && !(takenWriterPermits >= 0))
                throw new InvalidOperationException("takenWriterPermits>=0");
            takenWriterPermits++;
        }
    }

    internal void UnlockNewWriters()
    {
        lock (this)
        {
            if (Asserts.Enabled && !(takenWriterPermits > 0))
                throw new InvalidOperationException("takenWriterPermits>0");
            takenWriterPermits--;
            if (takenWriterPermits == 0)
            {
                this.NotifyAll();
            }
        }
    }

    /// <summary>
    /// Returns a new already locked {@link DocumentsWriterPerThread}
    /// </summary>
    /// <returns>a new {@link DocumentsWriterPerThread}</returns>
    private DocumentsWriterPerThread NewWriter()
    {
        lock (this)
        {
            if (Asserts.Enabled && !(takenWriterPermits >= 0))
                throw new InvalidOperationException("takenWriterPermits>=0");
            while (takenWriterPermits > 0)
            {
                // we can't create new DWPTs while not all permits are available
                try
                {
                    this.Wait();
                }
                catch (System.Threading.ThreadInterruptedException ie)
                {
                    throw new Util.ThreadInterruptedException(ie);
                }
            }

            // we must check if we are closed since this might happen while we are waiting for the writer
            // permit
            // and if we miss that we might release a new DWPT even though the pool is closed. Yet, that
            // wouldn't be the
            // end of the world it's violating the contract that we don't release any new DWPT after this
            // pool is closed
            EnsureOpen();
            DocumentsWriterPerThread dwpt = dwptFactory.Get();
            // lock so nobody else will get this DWPT
            dwpt.Lock();
            dwpts.Add(dwpt);
            return dwpt;
        }
    }

    // TODO: maybe we should try to do load leveling here: we want roughly even numbers
    // of items (docs, deletes, DV updates) to most take advantage of concurrency while flushing
    /// <summary>
    /// This method is used by DocumentsWriter/FlushControl to obtain a DWPT to do an indexing
    /// operation (add/updateDocument).
    /// </summary>
    internal DocumentsWriterPerThread GetAndLock()
    {
        EnsureOpen();
        DocumentsWriterPerThread dwpt = freeList.LockAndPoll();
        if (dwpt != null)
        {
            return dwpt;
        }

        // newWriter() adds the DWPT to the `dwpts` set as a side-effect. However it is not added to
        // `freeList` at this point, it will be added later on once DocumentsWriter has indexed a
        // document into this DWPT and then gives it back to the pool by calling
        // #marksAsFreeAndUnlock.
        return NewWriter();
    }

    private void EnsureOpen()
    {
        if (closed)
        {
            throw new ObjectDisposedException("DWPTPool is already closed");
        }
    }

    private bool Contains(DocumentsWriterPerThread state)
    {
        lock (this)
        {
            return dwpts.Contains(state);
        }
    }

    internal void MarksAsFreeAndUnlock(DocumentsWriterPerThread state)
    {
        long ramBytesUsed = state.RamBytesUsed();
        if (Asserts.Enabled && !(state.IsFlushPending() == false && state.IsAborted() == false && state.IsQueueAdvanced() == false))
            throw new InvalidOperationException("DWPT has pending flush: " + state.IsFlushPending() + " aborted=" + state.IsAborted() + " queueAdvanced=" + state.IsQueueAdvanced());
        if (Asserts.Enabled && !(Contains(state)))
            throw new InvalidOperationException("we tried to add a DWPT back to the pool but the pool doesn't know about this DWPT");
        freeList.AddAndUnlock(state, ramBytesUsed);
    }

    public IEnumerator<DocumentsWriterPerThread> GetEnumerator()
    {
        lock (this)
        {
            // copy on read - this is a quick op since num states is low
            return ListUtils.CopyOf(dwpts).GetEnumerator();
        }
    }

    /// <summary>
    /// Filters all DWPTs the given predicate applies to and that can be checked out of the pool via
    /// {@link #checkout(DocumentsWriterPerThread)}. All DWPTs returned from this method are already
    /// locked and {@link #isRegistered(DocumentsWriterPerThread)} will return <code>true</code> for
    /// all returned DWPTs
    /// </summary>
    internal IList<DocumentsWriterPerThread> FilterAndLock(Predicate<DocumentsWriterPerThread> predicate)
    {
        List<DocumentsWriterPerThread> list = new List<DocumentsWriterPerThread>();
        foreach (DocumentsWriterPerThread perThread in this)
        {
            if (predicate.Test(perThread))
            {
                perThread.Lock();
                if (IsRegistered(perThread))
                {
                    list.Add(perThread);
                }
                else
                {
                    // somebody else has taken this DWPT out of the pool.
                    // unlock and let it go
                    perThread.Unlock();
                }
            }
        }

        return Collections.UnmodifiableList(list);
    }

    /// <summary>
    /// Removes the given DWPT from the pool unless it's already been removed before.
    /// </summary>
    /// <returns><code>true</code> iff the given DWPT has been removed. Otherwise <code>false</code></returns>
    internal bool Checkout(DocumentsWriterPerThread perThread)
    {
        lock (this)
        {
            // The DWPT must be held by the current thread. This guarantees that concurrent calls to
            // #getAndLock cannot pull this DWPT out of the pool since #getAndLock does a DWPT#tryLock to
            // check if the DWPT is available.
            if (Asserts.Enabled && !(perThread.IsHeldByCurrentThread()))
                throw new InvalidOperationException("perThread.IsHeldByCurrentThread()");
            if (dwpts.Remove(perThread))
            {
                freeList.Remove(perThread);
            }
            else
            {
                if (Asserts.Enabled && !(freeList.Contains(perThread) == false))
                    throw new InvalidOperationException("freeList.Contains(perThread)==false");
                return false;
            }

            return true;
        }
    }

    /// <summary>
    /// Returns <code>true</code> if this DWPT is still part of the pool
    /// </summary>
    internal bool IsRegistered(DocumentsWriterPerThread perThread)
    {
        lock (this)
        {
            return dwpts.Contains(perThread);
        }
    }

    public void Dispose()
    {
        lock (this)
        {
            this.closed = true;
        }
    }

    System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator()
    {
        return GetEnumerator();
    }
}