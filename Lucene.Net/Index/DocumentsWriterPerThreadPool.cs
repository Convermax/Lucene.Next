using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Util;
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
using Xunit;
using Xunit.Abstractions;

namespace Org.Apache.Lucene.Index;
internal sealed class DocumentsWriterPerThreadPool : IEnumerable<DocumentsWriterPerThread>, IDisposable
{
    private readonly HashSet<DocumentsWriterPerThread> dwpts = Collections.NewSetFromMap(new IdentityHashMap());
    private readonly LockableConcurrentApproximatePriorityQueue<DocumentsWriterPerThread> freeList = new LockableConcurrentApproximatePriorityQueue();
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
            // point
            if (!(takenWriterPermits >= 0))
                throw new InvalidOperationException();
            takenWriterPermits++;
        }
    }

    internal void UnlockNewWriters()
    {
        lock (this)
        {
            if (!(takenWriterPermits > 0))
                throw new InvalidOperationException();
            takenWriterPermits--;
            if (takenWriterPermits == 0)
            {
                NotifyAll();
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
            if (!(takenWriterPermits >= 0))
                throw new InvalidOperationException();
            while (takenWriterPermits > 0)
            {
                // we can't create new DWPTs while not all permits are available
                try
                {
                    Wait();
                }
                catch (InterruptedException ie)
                {
                    throw new ThreadInterruptedException(ie);
                }
            }

            // pool is closed
            EnsureOpen();
            DocumentsWriterPerThread dwpt = dwptFactory.Get();
            // lock so nobody else will get this DWPT
            dwpt.Lock();
            dwpts.Add(dwpt);
            return dwpt;
        }
    }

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
        if (!(state.IsFlushPending() == false && state.IsAborted() == false && state.IsQueueAdvanced() == false))
            throw new InvalidOperationException("DWPT has pending flush: " + state.IsFlushPending() + " aborted=" + state.IsAborted() + " queueAdvanced=" + state.IsQueueAdvanced());
        if (!(Contains(state)))
            throw new InvalidOperationException("we tried to add a DWPT back to the pool but the pool doesn't know about this DWPT");
        freeList.AddAndUnlock(state, ramBytesUsed);
    }

    public IEnumerator<DocumentsWriterPerThread> GetEnumerator()
    {
        lock (this)
        {
            // copy on read - this is a quick op since num states is low
            return List.CopyOf(dwpts).GetEnumerator();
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
        IList<DocumentsWriterPerThread> list = new List();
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
            // check if the DWPT is available.
            if (!(perThread.IsHeldByCurrentThread()))
                throw new InvalidOperationException();
            if (dwpts.Remove(perThread))
            {
                freeList.Remove(perThread);
            }
            else
            {
                if (!(freeList.Contains(perThread) == false))
                    throw new InvalidOperationException();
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