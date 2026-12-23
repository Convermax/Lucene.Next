using Lucene.Store;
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

namespace Lucene.Search;
public abstract class ReferenceManager<G> : IDisposable 
    where G : class
{
    private static readonly string REFERENCE_MANAGER_IS_CLOSED_MSG = "this ReferenceManager is closed";
    protected volatile G current;
    private readonly System.Threading.Lock refreshLock = new System.Threading.Lock();
    private readonly IList<RefreshListener> refreshListeners = new CopyOnWriteArrayList<RefreshListener>();
    private void EnsureOpen()
    {
        if (current == null)
        {
            throw new ObjectDisposedException(REFERENCE_MANAGER_IS_CLOSED_MSG);
        }
    }

    private void SwapReference(G newReference)
    {
        lock (this)
        {
            EnsureOpen();
            G oldReference = current;
            current = newReference;
            Release(oldReference);
        }
    }

    /// <summary>
    /// Decrement reference counting on the given reference.
    /// </summary>
    /// <exception cref = "IOException">if reference decrement on the given resource failed.</exception>
    protected abstract void DecRef(G reference);
    /// <summary>
    /// Refresh the given reference if needed. Returns {@code null} if no refresh was needed, otherwise
    /// a new refreshed reference.
    /// </summary>
    /// <exception cref = "AlreadyClosedException">if the reference manager has been {@link #close() closed}.</exception>
    /// <exception cref = "IOException">if the refresh operation failed</exception>
    protected abstract G RefreshIfNeeded(G referenceToRefresh);
    /// <summary>
    /// Try to increment reference counting on the given reference. Return true if the operation was
    /// successful.
    /// </summary>
    /// <exception cref = "AlreadyClosedException">if the reference manager has been {@link #close() closed}.</exception>
    protected abstract bool TryIncRef(G reference);
    /// <summary>
    /// Obtain the current reference. You must match every call to acquire with one call to {@link
    /// #release}; it's best to do so in a finally clause, and set the reference to {@code null} to
    /// prevent accidental usage after it has been released.
    /// </summary>
    /// <exception cref = "AlreadyClosedException">if the reference manager has been {@link #close() closed}.</exception>
    public G Acquire()
    {
        G @ref;
        do
        {
            if ((@ref = current) == null)
            {
                throw new ObjectDisposedException(REFERENCE_MANAGER_IS_CLOSED_MSG);
            }

            if (TryIncRef(@ref))
            {
                return @ref;
            }

            if (GetRefCount(@ref) == 0 && current == @ref)
            {
                if (Asserts.Enabled && !(@ref != null))
                    throw new InvalidOperationException("@ref!=null");
                /* if we can't increment the reader but we are
                 still the current reference the RM is in an
                 illegal state since we can't make any progress
                 anymore. The reference is closed but the RM still
                 holds on to it as the actual instance.
                 This can only happen if somebody outside of the RM
                 decrements the refcount without a corresponding increment
                 since the RM assigns the new reference before counting down
                 the reference. */
                throw new InvalidOperationException("The managed reference has already closed - this is likely a bug when the reference count is modified outside of the ReferenceManager");
            }
        }
        while (true);
    }

    /// <summary>
    /// Closes this ReferenceManager to prevent future {@link #acquire() acquiring}. A reference
    /// manager should be closed if the reference to the managed resource should be disposed or the
    /// application using the {@link ReferenceManager} is shutting down. The managed resource might not
    /// be released immediately, if the {@link ReferenceManager} user is holding on to a previously
    /// {@link #acquire() acquired} reference. The resource will be released once when the last
    /// reference is {@link #release(Object) released}. Those references can still be used as if the
    /// manager was still active.
    /// 
    /// <p>Applications should not {@link #acquire() acquire} new references from this manager once
    /// this method has been called. {@link #acquire() Acquiring} a resource on a closed {@link
    /// ReferenceManager} will throw an {@link AlreadyClosedException}.
    /// </summary>
    /// <exception cref = "IOException">if the underlying reader of the current reference could not be closed</exception>
    public void Dispose()
    {
        lock (this)
        {
            if (current != null)
            {
                // make sure we can call this more than once
                // closeable javadoc says:
                // if this is already closed then invoking this method has no effect.
                SwapReference(null);
                AfterClose();
            }
        }
    }

    /// <summary>
    /// Returns the current reference count of the given reference.
    /// </summary>
    protected abstract int GetRefCount(G reference);
    /// <summary>
    /// Called after close(), so subclass can free any resources.
    /// </summary>
    /// <exception cref = "IOException">if the after close operation in a sub-class throws an {@link IOException}</exception>
    protected virtual void AfterClose()
    {
    }

    private void DoMaybeRefresh()
    {
        // it's ok to call lock() here (blocking) because we're supposed to get here
        // from either maybeRefresh() or maybeRefreshBlocking(), after the lock has
        // already been obtained. Doing that protects us from an accidental bug
        // where this method will be called outside the scope of refreshLock.
        // Per ReentrantLock's javadoc, calling lock() by the same thread more than
        // once is ok, as long as unlock() is called a matching number of times.
        refreshLock.Lock();
        bool refreshed = false;
        try
        {
            G reference = Acquire();
            try
            {
                NotifyRefreshListenersBefore();
                G newReference = RefreshIfNeeded(reference);
                if (newReference != null)
                {
                    if (Asserts.Enabled && !(newReference != reference))
                        throw new InvalidOperationException("refreshIfNeeded should return null if refresh wasn't needed");
                    try
                    {
                        SwapReference(newReference);
                        refreshed = true;
                    }
                    finally
                    {
                        if (!refreshed)
                        {
                            Release(newReference);
                        }
                    }
                }
            }
            finally
            {
                Release(reference);
                NotifyRefreshListenersRefreshed(refreshed);
            }

            AfterMaybeRefresh();
        }
        finally
        {
            refreshLock.Unlock();
        }
    }

    /// <summary>
    /// You must call this (or {@link #maybeRefreshBlocking()}), periodically, if you want that {@link
    /// #acquire()} will return refreshed instances.
    /// 
    /// <p><b>Threads</b>: it's fine for more than one thread to call this at once. Only the first
    /// thread will attempt the refresh; subsequent threads will see that another thread is already
    /// handling refresh and will return immediately. Note that this means if another thread is already
    /// refreshing then subsequent threads will return right away without waiting for the refresh to
    /// complete.
    /// 
    /// <p>If this method returns true it means the calling thread either refreshed or that there were
    /// no changes to refresh. If it returns false it means another thread is currently refreshing.
    /// </summary>
    /// <exception cref = "IOException">if refreshing the resource causes an {@link IOException}</exception>
    /// <exception cref = "AlreadyClosedException">if the reference manager has been {@link #close() closed}.</exception>
    public bool MaybeRefresh()
    {
        EnsureOpen();
        // Ensure only 1 thread does refresh at once; other threads just return immediately:
        bool doTryRefresh = refreshLock.TryLock();
        if (doTryRefresh)
        {
            try
            {
                DoMaybeRefresh();
            }
            finally
            {
                refreshLock.Unlock();
            }
        }

        return doTryRefresh;
    }

    /// <summary>
    /// You must call this (or {@link #maybeRefresh()}), periodically, if you want that {@link
    /// #acquire()} will return refreshed instances.
    /// 
    /// <p><b>Threads</b>: unlike {@link #maybeRefresh()}, if another thread is currently refreshing,
    /// this method blocks until that thread completes. It is useful if you want to guarantee that the
    /// next call to {@link #acquire()} will return a refreshed instance. Otherwise, consider using the
    /// non-blocking {@link #maybeRefresh()}.
    /// </summary>
    /// <exception cref = "IOException">if refreshing the resource causes an {@link IOException}</exception>
    /// <exception cref = "AlreadyClosedException">if the reference manager has been {@link #close() closed}.</exception>
    public void MaybeRefreshBlocking()
    {
        EnsureOpen();
        // Ensure only 1 thread does refresh at once
        refreshLock.Lock();
        try
        {
            DoMaybeRefresh();
        }
        finally
        {
            refreshLock.Unlock();
        }
    }

    /// <summary>
    /// Called after a refresh was attempted, regardless of whether a new reference was in fact
    /// created.
    /// </summary>
    /// <exception cref = "IOException">if a low level I/O exception occurs</exception>
    protected virtual void AfterMaybeRefresh()
    {
    }

    /// <summary>
    /// Release the reference previously obtained via {@link #acquire()}.
    /// 
    /// <p><b>NOTE:</b> it's safe to call this after {@link #close()}.
    /// </summary>
    /// <exception cref = "IOException">if the release operation on the given resource throws an {@link
    ///     IOException}</exception>
    public void Release(G reference)
    {
        if (Asserts.Enabled && !(reference != null))
            throw new InvalidOperationException("reference!=null");
        DecRef(reference);
    }

    private void NotifyRefreshListenersBefore()
    {
        foreach (RefreshListener refreshListener in refreshListeners)
        {
            refreshListener.BeforeRefresh();
        }
    }

    private void NotifyRefreshListenersRefreshed(bool didRefresh)
    {
        foreach (RefreshListener refreshListener in refreshListeners)
        {
            refreshListener.AfterRefresh(didRefresh);
        }
    }

    /// <summary>
    /// Adds a listener, to be notified when a reference is refreshed/swapped.
    /// </summary>
    public virtual void AddListener(RefreshListener listener)
    {
        if (listener == null)
        {
            throw new NullReferenceException("Listener must not be null");
        }

        refreshListeners.Add(listener);
    }

    /// <summary>
    /// Remove a listener added with {@link #addListener(RefreshListener)}.
    /// </summary>
    public virtual void RemoveListener(RefreshListener listener)
    {
        if (listener == null)
        {
            throw new NullReferenceException("Listener must not be null");
        }

        refreshListeners.Remove(listener);
    }

    /// <summary>
    /// Use to receive notification when a refresh has finished. See {@link #addListener}.
    /// </summary>
    public interface RefreshListener
    {
        /// <summary>
        /// Called right before a refresh attempt starts.
        /// </summary>
        void BeforeRefresh();
        /// <summary>
        /// Called after the attempted refresh; if the refresh did open a new reference then didRefresh
        /// will be true and {@link #acquire()} is guaranteed to return the new reference.
        /// </summary>
        void AfterRefresh(bool didRefresh);
    }
}