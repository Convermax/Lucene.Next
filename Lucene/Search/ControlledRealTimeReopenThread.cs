using Lucene.Index;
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
public class ControlledRealTimeReopenThread<T> : ThreadWrapper, IDisposable
    where T:class
{
    private readonly ReferenceManager<T> manager;
    private readonly long targetMaxStaleNS;
    private readonly long targetMinStaleNS;
    private readonly Lucene.Index.IndexWriter writer;
    private volatile bool finish;
    private readonly AtomicInt64 waitingGen = new AtomicInt64(0);
    private /*volatile*/ long searchingGen;
    /// <summary>
    /// /// Releasing a permit to this semaphore is a signal to the background thread to check again.
    /// </summary>
    private readonly Special.Semaphore reloadRequests = new Special.Semaphore(0);
    private readonly object waitingRoom = new object ();
    /// <summary>
    /// Create a new thread instance.
    /// 
    /// <p>Potentially mark it as {@linkplain #setDaemon(boolean) a daemon} and {@link #start()} it
    /// subsequently. Call {@link #close()} to cleanly stop this thread.
    /// </summary>
    /// <param name = "targetMaxStale">Maximum time until a new reader must be opened; this sets the upper bound
    ///     on how slowly reopens may occur, when no caller is waiting for a specific generation to
    ///     become visible.</param>
    /// <param name = "targetMinStale">Minimum time until a new reader can be opened; if a refresh occurred
    ///     recently, it will wait at least this time until another refresh, even if a thread is
    ///     waiting for it.</param>
    public ControlledRealTimeReopenThread(Lucene.Index.IndexWriter writer, ReferenceManager<T> manager, Duration targetMaxStale, Duration targetMinStale)
    {
        this.writer = writer;
        this.manager = manager;
        this.targetMaxStaleNS = targetMaxStale.ToNanos();
        this.targetMinStaleNS = targetMinStale.ToNanos();
        if (targetMaxStaleNS < targetMinStaleNS)
        {
            throw new ArgumentException("targetMaxScaleSec (= " + targetMaxStale + ") < targetMinStaleSec (=" + targetMinStale + ")");
        }

        manager.AddListener(new HandleRefresh(this));
    }

    private class HandleRefresh : ReferenceManager<T>.RefreshListener
    {
        private long refreshStartGen;
        public virtual void BeforeRefresh()
        {
            // Save the gen as of when we started the reopen; the
            // listener (HandleRefresh above) copies this to
            // searchingGen once the reopen completes:
            refreshStartGen = this.pclass.writer.GetMaxCompletedSequenceNumber();
        }

        public virtual void AfterRefresh(bool didRefresh)
        {
            lock (this.pclass.waitingRoom)
            {
                Volatile.Write(ref this.pclass.searchingGen, refreshStartGen);
                this.pclass.waitingRoom.NotifyAll();
            }
        }

        private readonly ControlledRealTimeReopenThread<T> pclass;
        public HandleRefresh(ControlledRealTimeReopenThread<T> pclass)
        {
            this.pclass = pclass;
        }
    }

    /// <summary>
    /// Stop this thread. Blocks until it terminates.
    /// </summary>
    public virtual void Dispose()
    {
        finish = true;
        // Wake up the background thread.
        reloadRequests.Release();
        try
        {
            Join();
        }
        catch (System.Threading.ThreadInterruptedException ie)
        {
            throw new Lucene.Util.ThreadInterruptedException(ie);
        }

        // Max it out so any waiting search threads will return:
        Volatile.Write(ref searchingGen, long.MaxValue);
        // Wake up waiters.
        lock (waitingRoom)
        {
            waitingRoom.NotifyAll();
        }
    }

    /// <summary>
    /// Waits for the target generation to become visible in the searcher. If the current searcher is
    /// older than the target generation, this method will block until the searcher is reopened by
    /// another thread calling {@link ReferenceManager#maybeRefresh}, or until the {@link
    /// ReferenceManager} is closed.
    /// </summary>
    /// <param name = "targetGen">the generation to wait for</param>
    public virtual void WaitForGeneration(long targetGen)
    {
        WaitForGeneration(targetGen, -1);
    }

    /// <summary>
    /// Waits for the target generation to become visible in the searcher, up to a maximum specified
    /// milliseconds. If the current searcher is older than the target generation, this method will
    /// block until the searcher has been reopened by another thread calling {@link
    /// ReferenceManager#maybeRefresh}, the given waiting time has elapsed, or until the {@link
    /// ReferenceManager} is closed.
    /// 
    /// <p>NOTE: if the waiting time elapses before the requested target generation is available, false
    /// is returned.
    /// </summary>
    /// <param name = "targetGen">the generation to wait for</param>
    /// <param name = "maxMS">maximum milliseconds to wait, or -1 to wait indefinitely</param>
    /// <returns>true if the targetGen is now available, or false if maxMS wait time was exceeded or
    ///     this instance was closed. True might also be returned if this call returned due to a {@link
    ///     #close()}</returns>
    public virtual bool WaitForGeneration(long targetGen, int maxMS)
    {
        lock (waitingRoom)
        {
            if (targetGen > Volatile.Read(ref searchingGen))
            {
                waitingGen.UpdateAndGet(((v) => Math.Max(v, targetGen)));
                // Notify the reopen thread that the waitingGen has
                // changed, so it may wake up and realize it should
                // not sleep for much or any longer before reopening:
                reloadRequests.Release();
                long startNS = DummySystem.NanoTime();
                while (targetGen > Volatile.Read(ref searchingGen))
                {
                    if (maxMS < 0)
                    {
                        waitingRoom.Wait();
                    }
                    else
                    {
                        long msLeft = maxMS - TimeUnit.NANOSECONDS.ToMillis(DummySystem.NanoTime() - startNS);
                        if (msLeft <= 0)
                        {
                            return false;
                        }
                        else
                        {
                            waitingRoom.Wait(msLeft);
                        }
                    }
                }
            }

            return true;
        }
    }

    public override void Run()
    {
        long lastReopenStartNS = DummySystem.NanoTime();
        while (!finish)
        {
            // TODO: try to guesstimate how long reopen might take based on past data?
            // True if we have someone waiting for reopened searcher:
            bool hasWaiting = waitingGen.Get() > Volatile.Read(ref searchingGen);
            long nextReopenStartNS = lastReopenStartNS + (hasWaiting ? targetMinStaleNS : targetMaxStaleNS);
            long sleepNS = nextReopenStartNS - DummySystem.NanoTime();
            if (sleepNS > 0)
            {
                try
                {
                    reloadRequests.TryAcquire(sleepNS, TimeUnit.NANOSECONDS);
                    reloadRequests.DrainPermits();
                }
                catch (System.Threading.ThreadInterruptedException e)
                {
                    throw new Lucene.Util.ThreadInterruptedException(e);
                }
            }
            else
            {
                lastReopenStartNS = DummySystem.NanoTime();
                try
                {
                    manager.MaybeRefreshBlocking();
                }
                catch (System.IO.IOException ioe)
                {
                    throw new Exception(nameof(IOException), ioe);
                }
            }
        }
    }

    /// <summary>
    /// Returns which {@code generation} the current searcher is guaranteed to include.
    /// </summary>
    public virtual long GetSearchingGen()
    {
        return Volatile.Read(ref searchingGen);
    }
}