using Org.Apache.Lucene.Index;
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
using System.Diagnostics;
using Xunit;
using Xunit.Abstractions;

namespace Org.Apache.Lucene.Search;
public class ControlledRealTimeReopenThread<T> : ThreadWrapper, IDisposable
{
    private readonly ReferenceManager<T> manager;
    private readonly long targetMaxStaleNS;
    private readonly long targetMinStaleNS;
    private readonly Org.Apache.Lucene.Index.IndexWriter writer;
    private volatile bool finish;
    private volatile long waitingGen;
    private volatile long searchingGen;
    private long refreshStartGen;
    private readonly ReentrantLock reopenLock = new ReentrantLock();
    private readonly Condition reopenCond = reopenLock.NewCondition();
    /// <summary>
    /// Create ControlledRealTimeReopenThread, to periodically reopen the {@link ReferenceManager}.
    /// </summary>
    /// <param name = "targetMaxStaleSec">Maximum time until a new reader must be opened; this sets the upper
    ///     bound on how slowly reopens may occur, when no caller is waiting for a specific generation
    ///     to become visible.</param>
    /// <param name = "targetMinStaleSec">Mininum time until a new reader can be opened; this sets the lower
    ///     bound on how quickly reopens may occur, when a caller is waiting for a specific generation
    ///     to become visible.</param>
    public ControlledRealTimeReopenThread(Org.Apache.Lucene.Index.IndexWriter writer, ReferenceManager<T> manager, double targetMaxStaleSec, double targetMinStaleSec)
    {
        if (targetMaxStaleSec < targetMinStaleSec)
        {
            throw new ArgumentException("targetMaxScaleSec (= " + targetMaxStaleSec + ") < targetMinStaleSec (=" + targetMinStaleSec + ")");
        }

        this.writer = writer;
        this.manager = manager;
        this.targetMaxStaleNS = (long)((1000000000 * targetMaxStaleSec));
        this.targetMinStaleNS = (long)((1000000000 * targetMinStaleSec));
        manager.AddListener(new HandleRefresh());
    }

    private class HandleRefresh : ReferenceManager.RefreshListener
    {
        public virtual void BeforeRefresh()
        {
            this.pclass.// Save the gen as of when we started the reopen; the
            // listener (HandleRefresh above) copies this to
            // searchingGen once the reopen completes:
            refreshStartGen = this.pclass.writer.GetMaxCompletedSequenceNumber();
        }

        public virtual void AfterRefresh(bool didRefresh)
        {
            lock (this)
            {
                this.pclass.searchingGen = this.pclass.refreshStartGen;
                this.NotifyAll();
            }
        }

        private readonly ControlledRealTimeReopenThread pclass;
    }

    public virtual void Dispose()
    {
        lock (this)
        {
            finish = true;
            // So thread wakes up and notices it should finish:
            reopenLock.Lock();
            try
            {
                reopenCond.Signal();
            }
            finally
            {
                reopenLock.Unlock();
            }

            try
            {
                Join();
            }
            catch (InterruptedException ie)
            {
                throw new ThreadInterruptedException(ie);
            }

            // Max it out so any waiting search threads will return:
            searchingGen = long.MaxValue;
            NotifyAll();
        }
    }

    /// <summary>
    /// Waits for the target generation to become visible in the searcher. If the current searcher is
    /// older than the target generation, this method will block until the searcher is reopened, by
    /// another via {@link ReferenceManager#maybeRefresh} or until the {@link ReferenceManager} is
    /// closed.
    /// </summary>
    /// <param name = "targetGen">the generation to wait for</param>
    public virtual void WaitForGeneration(long targetGen)
    {
        WaitForGeneration(targetGen, -1);
    }

    /// <summary>
    /// Waits for the target generation to become visible in the searcher, up to a maximum specified
    /// milli-seconds. If the current searcher is older than the target generation, this method will
    /// block until the searcher has been reopened by another thread via {@link
    /// ReferenceManager#maybeRefresh}, the given waiting time has elapsed, or until the {@link
    /// ReferenceManager} is closed.
    /// 
    /// <p>NOTE: if the waiting time elapses before the requested target generation is available the
    /// current {@link SearcherManager} is returned instead.
    /// </summary>
    /// <param name = "targetGen">the generation to wait for</param>
    /// <param name = "maxMS">maximum milliseconds to wait, or -1 to wait indefinitely</param>
    /// <returns>true if the targetGeneration is now available, or false if maxMS wait time was exceeded</returns>
    public virtual bool WaitForGeneration(long targetGen, int maxMS)
    {
        lock (this)
        {
            if (targetGen > searchingGen)
            {
                // Notify the reopen thread that the waitingGen has
                // changed, so it may wake up and realize it should
                // not sleep for much or any longer before reopening:
                reopenLock.Lock();
                // Need to find waitingGen inside lock as it's used to determine
                // stale time
                waitingGen = Math.Max(waitingGen, targetGen);
                try
                {
                    reopenCond.Signal();
                }
                finally
                {
                    reopenLock.Unlock();
                }

                long startMS = TimeUnit.NANOSECONDS.ToMillis(System.NanoTime());
                while (targetGen > searchingGen)
                {
                    if (maxMS < 0)
                    {
                        Wait();
                    }
                    else
                    {
                        long msLeft = (startMS + maxMS) - TimeUnit.NANOSECONDS.ToMillis(System.NanoTime());
                        if (msLeft <= 0)
                        {
                            return false;
                        }
                        else
                        {
                            Wait(msLeft);
                        }
                    }
                }
            }

            return true;
        }
    }

    public virtual void Run()
    {
        // TODO: maybe use private thread ticktock timer, in
        // case clock shift messes up nanoTime?
        long lastReopenStartNS = System.NanoTime();
        // System.out.println("reopen: start");
        while (!finish)
        {
            // TODO: try to guestimate how long reopen might
            // take based on past data?
            // Loop until we've waiting long enough before the
            // next reopen:
            while (!finish)
            {
                // Need lock before finding out if has waiting
                reopenLock.Lock();
                try
                {
                    // True if we have someone waiting for reopened searcher:
                    bool hasWaiting = waitingGen > searchingGen;
                    long nextReopenStartNS = lastReopenStartNS + (hasWaiting ? targetMinStaleNS : targetMaxStaleNS);
                    long sleepNS = nextReopenStartNS - System.NanoTime();
                    if (sleepNS > 0)
                    {
                        reopenCond.AwaitNanos(sleepNS);
                    }
                    else
                    {
                        break;
                    }
                }
                catch (InterruptedException ie)
                {
                    Thread.CurrentThread().Interrupt();
                    return;
                }
                finally
                {
                    reopenLock.Unlock();
                }
            }

            if (finish)
            {
                break;
            }

            lastReopenStartNS = System.NanoTime();
            try
            {
                manager.MaybeRefreshBlocking();
            }
            catch (System.IO.IOException ioe)
            {
                throw new Exception(ioe);
            }
        }
    }

    /// <summary>
    /// Returns which {@code generation} the current searcher is guaranteed to include.
    /// </summary>
    public virtual long GetSearchingGen()
    {
        return searchingGen;
    }
}