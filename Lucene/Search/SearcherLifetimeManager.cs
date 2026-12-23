using Lucene.Index;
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

namespace Lucene.Search;
public class SearcherLifetimeManager : IDisposable
{
    internal static readonly double NANOS_PER_SEC = 1000000000.0;
    private class SearcherTracker : IComparable<SearcherTracker>, IDisposable
    {
        public readonly IndexSearcher searcher;
        public readonly double recordTimeSec;
        public readonly long version;
        public SearcherTracker(IndexSearcher searcher)
        {
            this.searcher = searcher;
            version = ((Lucene.Index.DirectoryReader)(searcher.GetIndexReader())).GetVersion();
            searcher.GetIndexReader().IncRef();
            // Use nanoTime not currentTimeMillis since it [in
            // theory] reduces risk from clock shift
            recordTimeSec = DummySystem.NanoTime() / NANOS_PER_SEC;
        }

        // Newer searchers are sort before older ones:
        public virtual int CompareTo(SearcherTracker other)
        {
            return DoubleUtils.Compare(other.recordTimeSec, recordTimeSec);
        }

        public virtual void Dispose()
        {
            lock (this)
            {
                searcher.GetIndexReader().DecRef();
            }
        }
    }

    private volatile bool closed;
    // TODO: we could get by w/ just a "set"; need to have
    // Tracker hash by its version and have compareTo(Long)
    // compare to its version
    private readonly ConcurrentDictionary<long, SearcherTracker> searchers = new ConcurrentDictionary<long, SearcherTracker>();
    private void EnsureOpen()
    {
        if (closed)
        {
            throw new ObjectDisposedException("this SearcherLifetimeManager instance is closed");
        }
    }

    /// <summary>
    /// Records that you are now using this IndexSearcher. Always call this when you've obtained a
    /// possibly new {@link IndexSearcher}, for example from {@link SearcherManager}. It's fine if you
    /// already passed the same searcher to this method before.
    /// 
    /// <p>This returns the long token that you can later pass to {@link #acquire} to retrieve the same
    /// IndexSearcher. You should record this long token in the search results sent to your user, such
    /// that if the user performs a follow-on action (clicks next page, drills down, etc.) the token is
    /// returned.
    /// </summary>
    public virtual long Record(IndexSearcher searcher)
    {
        EnsureOpen();
        // TODO: we don't have to use IR.getVersion to track;
        // could be risky (if it's buggy); we could get better
        // bug isolation if we assign our own private ID:
        long version = ((Lucene.Index.DirectoryReader)(searcher.GetIndexReader())).GetVersion();
        SearcherTracker tracker = searchers.GetValueOrDefault(version);
        if (tracker == null)
        {
            // System.out.println("RECORD version=" + version + " ms=" + System.currentTimeMillis());
            tracker = new SearcherTracker(searcher);
            if (searchers.PutIfAbsent(version, tracker) != null)
            {
                // Another thread beat us -- must decRef to undo
                // incRef done by SearcherTracker ctor:
                tracker.Dispose();
            }
        }
        else if (tracker.searcher != searcher)
        {
            throw new ArgumentException("the provided searcher has the same underlying reader version yet the searcher instance differs from before (new=" + searcher + " vs old=" + tracker.searcher);
        }

        return version;
    }

    /// <summary>
    /// Retrieve a previously recorded {@link IndexSearcher}, if it has not yet been closed
    /// 
    /// <p><b>NOTE</b>: this may return null when the requested searcher has already timed out. When
    /// this happens you should notify your user that their session timed out and that they'll have to
    /// restart their search.
    /// 
    /// <p>If this returns a non-null result, you must match later call {@link #release} on this
    /// searcher, best from a finally clause.
    /// </summary>
    public virtual IndexSearcher Acquire(long version)
    {
        EnsureOpen();
        SearcherTracker tracker = searchers.GetValueOrDefault(version);
        if (tracker != null && tracker.searcher.GetIndexReader().TryIncRef())
        {
            return tracker.searcher;
        }

        return null;
    }

    /// <summary>
    /// Release a searcher previously obtained from {@link #acquire}.
    /// 
    /// <p><b>NOTE</b>: it's fine to call this after close.
    /// </summary>
    public virtual void Release(IndexSearcher s)
    {
        s.GetIndexReader().DecRef();
    }

    /// <summary>
    /// See {@link #prune}.
    /// </summary>
    public interface Pruner
    {
        /// <summary>
        /// Return true if this searcher should be removed.
        /// </summary>
        /// <param name = "ageSec">how much time has passed since this searcher was the current (live) searcher</param>
        /// <param name = "searcher">Searcher</param>
        bool DoPrune(double ageSec, IndexSearcher searcher);
    }

    /// <summary>
    /// Simple pruner that drops any searcher older by more than the specified seconds, than the newest
    /// searcher.
    /// </summary>
    public sealed class PruneByAge : Pruner
    {
        private readonly double maxAgeSec;
        public PruneByAge(double maxAgeSec)
        {
            if (maxAgeSec < 0)
            {
                throw new ArgumentException("maxAgeSec must be > 0 (got " + maxAgeSec + ")");
            }

            this.maxAgeSec = maxAgeSec;
        }

        public bool DoPrune(double ageSec, IndexSearcher searcher)
        {
            return ageSec > maxAgeSec;
        }
    }

    /// <summary>
    /// Calls provided {@link Pruner} to prune entries. The entries are passed to the Pruner in sorted
    /// (newest to oldest IndexSearcher) order.
    /// 
    /// <p><b>NOTE</b>: you must periodically call this, ideally from the same background thread that
    /// opens new searchers.
    /// </summary>
    public virtual void Prune(Pruner pruner)
    {
        lock (this)
        {
            // Cannot just pass searchers.values() to ArrayList ctor
            // (not thread-safe since the values can change while
            // ArrayList is init'ing itself); must instead iterate
            // ourselves:
            IList<SearcherTracker> trackers = new List<SearcherTracker>();
            foreach (SearcherTracker tracker in searchers.Values())
            {
                trackers.Add(tracker);
            }

            Collections.Sort(trackers);
            double lastRecordTimeSec = 0.0;
            double now = DummySystem.NanoTime() / NANOS_PER_SEC;
            foreach (SearcherTracker tracker in trackers)
            {
                double ageSec;
                if (lastRecordTimeSec == 0.0)
                {
                    ageSec = 0.0;
                }
                else
                {
                    ageSec = now - lastRecordTimeSec;
                }

                // First tracker is always age 0.0 sec, since it's
                // still "live"; second tracker's age (= seconds since
                // it was "live") is now minus first tracker's
                // recordTime, etc:
                if (pruner.DoPrune(ageSec, tracker.searcher))
                {
                    // System.out.println("PRUNE version=" + tracker.version + " age=" + ageSec + " ms=" +
                    // System.currentTimeMillis());
                    searchers.RemoveAt(tracker.version);
                    tracker.Dispose();
                }

                lastRecordTimeSec = tracker.recordTimeSec;
            }
        }
    }

    /// <summary>
    /// Close this to future searching; any searches still in process in other threads won't be
    /// affected, and they should still call {@link #release} after they are done.
    /// 
    /// <p><b>NOTE</b>: you must ensure no other threads are calling {@link #record} while you call
    /// close(); otherwise it's possible not all searcher references will be freed.
    /// </summary>
    public virtual void Dispose()
    {
        lock (this)
        {
            closed = true;
            IList<SearcherTracker> toClose = new List<SearcherTracker>(searchers.Values());
            // Remove up front in case exc below, so we don't
            // over-decRef on double-close:
            foreach (SearcherTracker tracker in toClose)
            {
                searchers.RemoveAt(tracker.version);
            }

            IOUtils.Dispose(toClose);
            // Make some effort to catch mis-use:
            if (searchers.Count != 0)
            {
                throw new InvalidOperationException("another thread called record while this SearcherLifetimeManager instance was being closed; not all searchers were closed");
            }
        }
    }
}