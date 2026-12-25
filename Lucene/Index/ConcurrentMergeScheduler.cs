using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text;
using Lucene.Internal.Tests;
using Lucene.Store;
using Lucene.Util;

namespace Lucene.Index;

/// <summary>
/// <para>
/// A <see cref="MergeScheduler"/> that runs each merge using a separate thread.
/// </para>
/// <para>
/// Specify the max number of threads that may run at once, and the maximum number of simultaneous
/// merges with <c>SetMaxMergesAndThreads</c>.
/// </para>
/// <para>
/// If the number of merges exceeds the max number of threads then the largest merges are paused
/// until one of the smaller merges completes.
/// </para>
/// <para>
/// If more than <c>GetMaxMergeCount</c> merges are requested then this class will forcefully
/// throttle the incoming threads by pausing until one more merges complete.
/// </para>
/// <para>
/// This class sets defaults based on Java's view of the cpu count, and it assumes a solid state
/// disk (or similar). If you have a spinning disk and want to maximize performance, use <c>SetDefaultMaxMergesAndThreads(bool)</c>.
/// </para>
/// </summary>
public class ConcurrentMergeScheduler : MergeScheduler
{
    /// <summary>
    /// Dynamic default for <c>maxThreadCount</c> and <c>maxMergeCount</c>, based on CPU core count.
    /// <c>maxThreadCount</c> is set to <c>max(1, min(4, cpuCoreCount/2))</c>. <c>maxMergeCount</c>
    /// is set to <c>maxThreadCount + 5</c>.
    /// </summary>
    public static readonly int AUTO_DETECT_MERGES_AND_THREADS = -1;
    /// <summary>
    /// Used for testing.
    /// </summary>
    /// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
    public static readonly string DEFAULT_CPU_CORE_COUNT_PROPERTY = "lucene.cms.override_core_count";
    /// <summary>
    /// List of currently active <see cref="MergeThread"/>s.
    /// </summary>
    internal readonly IList<MergeThread> mergeThreads = new List<MergeThread>();
    // Max number of merge threads allowed to be running at
    // once.  When there are more merges then this, we
    // forcefully pause the larger ones, letting the smaller
    // ones run, up until maxMergeCount merges at which point
    // we forcefully pause incoming threads (that presumably
    // are the ones causing so much merging).
    private int maxThreadCount = AUTO_DETECT_MERGES_AND_THREADS;
    // Max number of merges we accept before forcefully
    // throttling the incoming threads
    private int maxMergeCount = AUTO_DETECT_MERGES_AND_THREADS;
    /// <summary>
    /// How many <see cref="MergeThread"/>s have kicked off (this is use to name them).
    /// </summary>
    protected int mergeThreadCounter;
    /// <summary>
    /// Floor for IO write rate limit (we will never go any lower than this)
    /// </summary>
    private static readonly double MIN_MERGE_MB_PER_SEC = 5.0;
    /// <summary>
    /// Ceiling for IO write rate limit (we will never go any higher than this)
    /// </summary>
    private static readonly double MAX_MERGE_MB_PER_SEC = 10240.0;
    /// <summary>
    /// Initial value for IO write rate limit when doAutoIOThrottle is true
    /// </summary>
    private static readonly double START_MB_PER_SEC = 20.0;
    /// <summary>
    /// Merges below this size are not counted in the maxThreadCount, i.e. they can freely run in their
    /// own thread (up until maxMergeCount).
    /// </summary>
    private static readonly double MIN_BIG_MERGE_MB = 50.0;
    /// <summary>
    /// Current IO writes throttle rate
    /// </summary>
    protected double targetMBPerSec = START_MB_PER_SEC;
    /// <summary>
    /// true if we should rate-limit writes for each merge
    /// </summary>
    private bool doAutoIOThrottle = false;
    private double forceMergeMBPerSec = double.PositiveInfinity;
    /// <summary>
    /// The executor provided for intra-merge parallelization
    /// </summary>
    internal CachedExecutor intraMergeExecutor;
    /// <summary>
    /// Sole constructor, with all settings set to default values.
    /// </summary>
    public ConcurrentMergeScheduler()
    {
    }

    /// <summary>
    /// Expert: directly set the maximum number of merge threads and simultaneous merges allowed.
    /// </summary>
    /// <param name="maxMergeCount">the max # simultaneous merges that are allowed. If a merge is necessary
    ///     yet we already have this many threads running, the incoming thread (that is calling
    ///     add/updateDocument) will block until a merge thread has completed. Note that we will only
    ///     run the smallest <c>maxThreadCount</c> merges at a time.</param>
    /// <param name="maxThreadCount">the max # simultaneous merge threads that should be running at once. This
    ///     must be &lt;= <c>maxMergeCount</c></param>
    public virtual void SetMaxMergesAndThreads(int maxMergeCount, int maxThreadCount)
    {
        lock (this)
        {
            if (maxMergeCount == AUTO_DETECT_MERGES_AND_THREADS && maxThreadCount == AUTO_DETECT_MERGES_AND_THREADS)
            {
                // OK
                this.maxMergeCount = AUTO_DETECT_MERGES_AND_THREADS;
                this.maxThreadCount = AUTO_DETECT_MERGES_AND_THREADS;
            }
            else if (maxMergeCount == AUTO_DETECT_MERGES_AND_THREADS)
            {
                throw new ArgumentException("both maxMergeCount and maxThreadCount must be AUTO_DETECT_MERGES_AND_THREADS");
            }
            else if (maxThreadCount == AUTO_DETECT_MERGES_AND_THREADS)
            {
                throw new ArgumentException("both maxMergeCount and maxThreadCount must be AUTO_DETECT_MERGES_AND_THREADS");
            }
            else
            {
                if (maxThreadCount < 1)
                {
                    throw new ArgumentException("maxThreadCount should be at least 1");
                }

                if (maxMergeCount < 1)
                {
                    throw new ArgumentException("maxMergeCount should be at least 1");
                }

                if (maxThreadCount > maxMergeCount)
                {
                    throw new ArgumentException("maxThreadCount should be <= maxMergeCount (= " + maxMergeCount + ")");
                }

                this.maxThreadCount = maxThreadCount;
                this.maxMergeCount = maxMergeCount;
            }
        }
    }

    /// <summary>
    /// Sets max merges and threads to proper defaults for rotational or non-rotational storage.
    /// </summary>
    /// <param name = "spins">true to set defaults best for traditional rotational storage (spinning disks),
    ///     else false (e.g. for solid-state disks)</param>
    public virtual void SetDefaultMaxMergesAndThreads(bool spins)
    {
        lock (this)
        {
            if (spins)
            {
                maxThreadCount = 1;
                maxMergeCount = 6;
            }
            else
            {
                int coreCount = Runtime.GetRuntime().AvailableProcessors();
                // Let tests override this to help reproducing a failure on a machine that has a different
                // core count than the one where the test originally failed:
                try
                {
                    string value = JavaSystem.GetProperty(DEFAULT_CPU_CORE_COUNT_PROPERTY);
                    if (value != null)
                    {
                        coreCount = int.Parse(value, CultureInfo.InvariantCulture);
                    }
                }
                catch (Exception)
                {
                }

                maxThreadCount = Math.Max(1, coreCount / 2);
                maxMergeCount = maxThreadCount + 5;
            }
        }
    }

    /// <summary>
    /// Set the per-merge IO throttle rate for forced merges (default: <c>double.PositiveInfinity</c>).
    /// </summary>
    public virtual void SetForceMergeMBPerSec(double v)
    {
        lock (this)
        {
            forceMergeMBPerSec = v;
            UpdateMergeThreads();
        }
    }

    /// <summary>
    /// Get the per-merge IO throttle rate for forced merges.
    /// </summary>
    public virtual double GetForceMergeMBPerSec()
    {
        lock (this)
        {
            return forceMergeMBPerSec;
        }
    }

    /// <summary>
    /// Turn on dynamic IO throttling, to adaptively rate limit writes bytes/sec to the minimal rate
    /// necessary so merges do not fall behind. By default this is disabled and writes are not
    /// rate-limited.
    /// </summary>
    public virtual void EnableAutoIOThrottle()
    {
        lock (this)
        {
            doAutoIOThrottle = true;
            targetMBPerSec = START_MB_PER_SEC;
            UpdateMergeThreads();
        }
    }

    /// <summary>
    /// Turn off auto IO throttling.
    /// </summary>
    /// <seealso cref="EnableAutoIOThrottle"/>
    public virtual void DisableAutoIOThrottle()
    {
        lock (this)
        {
            doAutoIOThrottle = false;
            UpdateMergeThreads();
        }
    }

    /// <summary>
    /// Returns true if auto IO throttling is currently enabled.
    /// </summary>
    public virtual bool GetAutoIOThrottle()
    {
        lock (this)
        {
            return doAutoIOThrottle;
        }
    }

    /// <summary>
    /// Returns the currently set per-merge IO writes rate limit, if <see cref="EnableAutoIOThrottle"/> was
    /// called, else <c>double.PositiveInfinity</c>.
    /// </summary>
    public virtual double GetIORateLimitMBPerSec()
    {
        lock (this)
        {
            if (doAutoIOThrottle)
            {
                return targetMBPerSec;
            }
            else
            {
                return double.PositiveInfinity;
            }
        }
    }

    /// <summary>
    /// Returns <c>maxThreadCount</c>.
    /// </summary>
    /// <seealso cref="SetMaxMergesAndThreads(int, int)"/>
    public virtual int GetMaxThreadCount()
    {
        lock (this)
        {
            return maxThreadCount;
        }
    }

    /// <summary>
    /// See <see cref="SetMaxMergesAndThreads"/>.
    /// </summary>
    public virtual int GetMaxMergeCount()
    {
        lock (this)
        {
            return maxMergeCount;
        }
    }

    /// <summary>
    /// Removes the calling thread from the active merge threads.
    /// </summary>
    internal virtual void RemoveMergeThread()
    {
        lock (this)
        {
            ThreadWrapper currentThread = ThreadWrapper.Create(Thread.CurrentThread);
            // Paranoia: don't trust Thread.equals:
            for (int i = 0; i < mergeThreads.Count; i++)
            {
                if (mergeThreads[i] == currentThread)
                {
                    mergeThreads.RemoveAt(i);
                    return;
                }
            }

            if (Asserts.Enabled && !false)
                throw new InvalidOperationException("merge thread " + currentThread + " was not found");
        }
    }

    public override Executor GetIntraMergeExecutor(MergePolicy.OneMerge merge)
    {
        if (Asserts.Enabled && !(intraMergeExecutor != null))
            throw new InvalidOperationException("scaledExecutor is not initialized");
        // don't do multithreaded merges for small merges
        if (merge.estimatedMergeBytes < MIN_BIG_MERGE_MB * 1024 * 1024)
        {
            return base.GetIntraMergeExecutor(merge);
        }

        return intraMergeExecutor;
    }

    public override Directory WrapForMerge(MergePolicy.OneMerge merge, Directory @in)
    {
        ThreadWrapper mergeThread = ThreadWrapper.Create(Thread.CurrentThread);
        if (!typeof(MergeThread).IsInstance(mergeThread))
        {
            throw new InvalidOperationException("wrapForMerge should be called from MergeThread. Current thread: " + mergeThread);
        }

        // Return a wrapped Directory which has rate-limited output.
        // Note: the rate limiter is only per thread. So, if there are multiple merge threads running
        // and throttling is required, each thread will be throttled independently.
        // The implication of this, is that the total IO rate could be higher than the target rate.
        RateLimiter rateLimiter = ((MergeThread)mergeThread).rateLimiter;
        return new AnonymousFilterDirectory(@in, rateLimiter);
    }

    private sealed class AnonymousFilterDirectory : FilterDirectory
    {
        public override IndexOutput CreateOutput(string name, IOContext context)
        {
            EnsureOpen();
            // This Directory is only supposed to be used during merging,
            // so all writes should have MERGE context, else there is a bug
            // somewhere that is failing to pass down the right IOContext:
            if (Asserts.Enabled && !(context.DoContext() == UsageContext.MERGE))
                throw new InvalidOperationException("got context=" + context.DoContext());
            return new RateLimitedIndexOutput(rateLimiter, @in.CreateOutput(name, context));
        }

        private new readonly Directory @in;
        private readonly // Return a wrapped Directory which has rate-limited output.
        // Note: the rate limiter is only per thread. So, if there are multiple merge threads running
        // and throttling is required, each thread will be throttled independently.
        // The implication of this, is that the total IO rate could be higher than the target rate.
        RateLimiter rateLimiter;
        public AnonymousFilterDirectory(Directory @in, // Return a wrapped Directory which has rate-limited output.
        // Note: the rate limiter is only per thread. So, if there are multiple merge threads running
        // and throttling is required, each thread will be throttled independently.
        // The implication of this, is that the total IO rate could be higher than the target rate.
        RateLimiter rateLimiter) : base(@in)
        {
            this.@in = @in;
            this.rateLimiter = rateLimiter;
        }
    }

    /// <summary>
    /// Called whenever the running merges have changed, to set merge IO limits. This method sorts the
    /// merge threads by their merge size in descending order and then pauses/unpauses threads from
    /// first to last -- that way, smaller merges are guaranteed to run before larger ones.
    /// </summary>
    protected virtual void UpdateMergeThreads()
    {
        lock (this)
        {
            // Only look at threads that are alive & not in the
            // process of stopping (ie have an active merge):
            IList<MergeThread> activeMerges = new List<MergeThread>();
            int threadIdx = 0;
            while (threadIdx < mergeThreads.Count)
            {
                MergeThread mergeThread = mergeThreads[threadIdx];
                if (!mergeThread.IsAlive())
                {
                    // Prune any dead threads
                    mergeThreads.RemoveAt(threadIdx);
                    continue;
                }

                activeMerges.Add(mergeThread);
                threadIdx++;
            }

            // Sort the merge threads, largest first:
            CollectionUtil.TimSort(activeMerges);
            int activeMergeCount = activeMerges.Count;
            int bigMergeCount = 0;
            for (threadIdx = activeMergeCount - 1; threadIdx >= 0; threadIdx--)
            {
                MergeThread mergeThread = activeMerges[threadIdx];
                if (mergeThread.merge.estimatedMergeBytes > MIN_BIG_MERGE_MB * 1024 * 1024)
                {
                    bigMergeCount = 1 + threadIdx;
                    break;
                }
            }

            long now = JavaSystem.NanoTime();
            StringBuilder message;
            if (Verbose())
            {
                message = new StringBuilder();
                message.Append(String.Format(Locale.ROOT, "updateMergeThreads ioThrottle={0} targetMBPerSec={1:F1} MB/sec", doAutoIOThrottle, targetMBPerSec));
            }
            else
            {
                message = null;
            }

            for (threadIdx = 0; threadIdx < activeMergeCount; threadIdx++)
            {
                MergeThread mergeThread = activeMerges[threadIdx];
                MergePolicy.OneMerge merge = mergeThread.merge;
                // pause the thread if maxThreadCount is smaller than the number of merge threads.
                bool doPause = threadIdx < bigMergeCount - maxThreadCount;
                double newMBPerSec;
                if (doPause)
                {
                    newMBPerSec = 0.0;
                }
                else if (merge.maxNumSegments != -1)
                {
                    newMBPerSec = forceMergeMBPerSec;
                }
                else if (doAutoIOThrottle == false)
                {
                    newMBPerSec = double.PositiveInfinity;
                }
                else if (merge.estimatedMergeBytes < MIN_BIG_MERGE_MB * 1024 * 1024)
                {
                    // Don't rate limit small merges:
                    newMBPerSec = double.PositiveInfinity;
                }
                else
                {
                    newMBPerSec = targetMBPerSec;
                }

                MergeRateLimiter rateLimiter = mergeThread.rateLimiter;
                double curMBPerSec = rateLimiter.GetMBPerSec();
                if (Verbose())
                {
                    long mergeStartNS = Interlocked.Read(ref merge.mergeStartNS);
                    if (mergeStartNS == -1)
                    {
                        // IndexWriter didn't start the merge yet:
                        mergeStartNS = now;
                    }

                    message.Append('\n');
                    message.Append(String.Format(Locale.ROOT, "merge thread {0} estSize={1:f1} MB (written={2:f1} MB) runTime={3:f1}s (stopped={4:f1}s, paused={5:f1}s) rate={6}\n", mergeThread.GetName(), BytesToMB(merge.estimatedMergeBytes), BytesToMB(rateLimiter.GetTotalBytesWritten()), NsToSec(now - mergeStartNS), NsToSec(rateLimiter.GetTotalStoppedNS()), NsToSec(rateLimiter.GetTotalPausedNS()), RateToString(rateLimiter.GetMBPerSec())));
                    if (newMBPerSec != curMBPerSec)
                    {
                        if (newMBPerSec == 0.0)
                        {
                            message.Append("  now stop");
                        }
                        else if (curMBPerSec == 0.0)
                        {
                            if (newMBPerSec == double.PositiveInfinity)
                            {
                                message.Append("  now resume");
                            }
                            else
                            {
                                message.Append(String.Format(Locale.ROOT, "  now resume to {0:F1} MB/sec", newMBPerSec));
                            }
                        }
                        else
                        {
                            message.Append(String.Format(Locale.ROOT, "  now change from {0:F1} MB/sec to {1:F1} MB/sec", curMBPerSec, newMBPerSec));
                        }
                    }
                    else if (curMBPerSec == 0.0)
                    {
                        message.Append("  leave stopped");
                    }
                    else
                    {
                        message.Append(String.Format(Locale.ROOT, "  leave running at {0:F1} MB/sec", curMBPerSec));
                    }
                }

                rateLimiter.SetMBPerSec(newMBPerSec);
            }

            if (Verbose())
            {
                Message(message.ToString());
            }
        }
    }

    private void InitDynamicDefaults(Directory directory)
    {
        lock (this)
        {
            if (maxThreadCount == AUTO_DETECT_MERGES_AND_THREADS)
            {
                SetDefaultMaxMergesAndThreads(false);
                if (Verbose())
                {
                    Message("initDynamicDefaults maxThreadCount=" + maxThreadCount + " maxMergeCount=" + maxMergeCount);
                }
            }
        }
    }

    private static string RateToString(double mbPerSec)
    {
        if (mbPerSec == 0.0)
        {
            return "stopped";
        }
        else if (mbPerSec == double.PositiveInfinity)
        {
            return "unlimited";
        }
        else
        {
            return String.Format(Locale.ROOT, "{0:F1} MB/sec", mbPerSec);
        }
    }

    public override void Dispose()
    {
        base.Dispose();
        try
        {
            Sync();
        }
        finally
        {
            if (intraMergeExecutor != null)
            {
                intraMergeExecutor.Shutdown();
            }
        }
    }

    /// <summary>
    /// Wait for any running merge threads to finish. This call is not interruptible as used by <see cref="Dispose()"/>.
    /// </summary>
    public virtual void Sync()
    {
        bool interrupted = false;
        try
        {
            while (true)
            {
                MergeThread toSync = null;
                lock (this)
                {
                    foreach (MergeThread t in mergeThreads)
                    {
                        // In case a merge thread is calling us, don't try to sync on
                        // itself, since that will never finish!
                        if (t.IsAlive() && t != Thread.CurrentThread)
                        {
                            toSync = t;
                            break;
                        }
                    }
                }

                if (toSync != null)
                {
                    try
                    {
                        toSync.Join();
                    }
                    catch (System.Threading.ThreadInterruptedException)
                    {
                        // ignore this Exception, we will retry until all threads are dead
                        interrupted = true;
                    }
                }
                else
                {
                    break;
                }
            }
        }
        finally
        {
            // finally, restore interrupt status:
            if (interrupted)
                Thread.CurrentThread.Interrupt();
        }
    }

    /// <summary>
    /// Returns the number of merge threads that are alive, ignoring the calling thread if it is a
    /// merge thread. Note that this number is ≤ <c>MergeThreads</c> size.
    /// </summary>
    /// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
    public virtual int MergeThreadCount()
    {
        lock (this)
        {
            ThreadWrapper currentThread = ThreadWrapper.Create(Thread.CurrentThread);
            int count = 0;
            foreach (MergeThread mergeThread in mergeThreads)
            {
                if (currentThread != mergeThread && mergeThread.IsAlive() && mergeThread.merge.IsAborted() == false)
                {
                    count++;
                }
            }

            return count;
        }
    }

    internal override void Initialize(InfoStream infoStream, Directory directory)
    {
        base.Initialize(infoStream, directory);
        InitDynamicDefaults(directory);
        if (intraMergeExecutor == null)
        {
            intraMergeExecutor = new CachedExecutor(this);
        }
    }

    public override void Merge(IMergeSource mergeSource, MergeTrigger trigger)
    {
        lock (this)
        {
            if (trigger == MergeTrigger.CLOSING)
            {
                // Disable throttling on close:
                targetMBPerSec = MAX_MERGE_MB_PER_SEC;
                UpdateMergeThreads();
            }

            if (Verbose())
            {
                Message("now merge");
                Message("  index(source): " + mergeSource.ToString());
            }

            // Iterate, pulling from the IndexWriter's queue of
            // pending merges, until it's empty:
            while (true)
            {
                if (MaybeStall(mergeSource) == false)
                {
                    break;
                }

                MergePolicy.OneMerge merge = mergeSource.GetNextMerge();
                if (merge == null)
                {
                    if (Verbose())
                    {
                        Message("  no more merges pending; now return");
                    }

                    return;
                }

                try
                {
                    // OK to spawn a new merge thread to handle this
                    // merge:
                    MergeThread newMergeThread = GetMergeThread(mergeSource, merge);
                    mergeThreads.Add(newMergeThread);
                    UpdateIOThrottle(newMergeThread.merge, newMergeThread.rateLimiter);
                    if (Verbose())
                    {
                        Message("    launch new thread [" + newMergeThread.GetName() + "]");
                    }

                    newMergeThread.Start();
                    UpdateMergeThreads();
                }
                catch (Exception)
                {
                    mergeSource.OnMergeFinished(merge);
                    throw;
                }
            }
        }
    }

    /// <summary>
    /// <para>
    /// This is invoked by <see cref="Merge"/> to possibly stall the incoming thread when there are too many
    /// merges running or pending. The default behavior is to force this thread, which is producing too
    /// many segments for merging to keep up, to wait until merges catch up. Applications that can take
    /// other less drastic measures, such as limiting how many threads are allowed to index, can do
    /// nothing here and throttle elsewhere.
    /// </para>
    /// <para>
    /// If this method wants to stall but the calling thread is a merge thread, it should return
    /// false to tell caller not to kick off any new merges.
    /// </para>
    /// </summary>
    protected virtual bool MaybeStall(IMergeSource mergeSource)
    {
        lock (this)
        {
            long startStallTime = 0;
            while (mergeSource.HasPendingMerges() && MergeThreadCount() >= maxMergeCount)
            {
                if (mergeThreads.Any(v => v == Thread.CurrentThread))
                {
                    // Never stall a merge thread since this blocks the thread from
                    // finishing and calling updateMergeThreads, and blocking it
                    // accomplishes nothing anyway (it's not really a segment producer):
                    return false;
                }

                if (startStallTime == 0)
                {
                    startStallTime = JavaSystem.CurrentTimeMillis();
                    if (Verbose())
                    {
                        Message("    too many merges; stalling...");
                    }
                }

                DoStall();
            }

            if (Verbose() && startStallTime != 0)
            {
                Message("  stalled for " + (JavaSystem.CurrentTimeMillis() - startStallTime) + " ms");
            }

            return true;
        }
    }

    /// <summary>
    /// Called from <see cref="MaybeStall"/> to pause the calling thread for a bit.
    /// </summary>
    protected virtual void DoStall()
    {
        lock (this)
        {
            try
            {
                // Defensively wait for only .25 seconds in case we are missing a .notify/All somewhere:
                this.Wait(250);
            }
            catch (System.Threading.ThreadInterruptedException ie)
            {
                throw new Util.ThreadInterruptedException(ie);
            }
        }
    }

    /// <summary>
    /// Does the actual merge, by calling <c>lucene.index.MergeScheduler.MergeSource.Merge</c>
    /// </summary>
    [MethodImpl(MethodImplOptions.NoInlining | MethodImplOptions.NoOptimization)]
    protected virtual void DoMerge(IMergeSource mergeSource, MergePolicy.OneMerge merge)
    {
        mergeSource.Merge(merge);
    }

    /// <summary>
    /// Create and return a new MergeThread
    /// </summary>
    protected virtual MergeThread GetMergeThread(IMergeSource mergeSource, MergePolicy.OneMerge merge)
    {
        lock (this)
        {
            MergeThread thread = new MergeThread(this, mergeSource, merge);
            thread.SetDaemon(true);
            thread.SetName("Lucene Merge Thread #" + mergeThreadCounter++);
            return thread;
        }
    }

    /// <summary>
    /// Called when a merge thread finishes.
    /// </summary>
    /// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
    protected virtual void RunOnMergeFinished(IMergeSource mergeSource, MergePolicy.OneMerge merge, MergeRateLimiter rateLimiter)
    {
        lock (this)
        {
            // the merge call as well as the merge thread handling in the finally
            // block must be sync'd on CMS otherwise stalling decisions might cause
            // us to miss pending merges
            if (Asserts.Enabled && !mergeThreads.Contains(ThreadWrapper.Create(Thread.CurrentThread)))
                throw new InvalidOperationException("caller is not a merge thread");
            // Let CMS run new merges if necessary:
            try
            {
                Merge(mergeSource, MergeTrigger.MERGE_FINISHED);
            }
            catch (ObjectDisposedException)
            {
            }
            catch (IOException ioe)
            {
                throw new IOException(nameof(IOException), ioe);
            }
            finally
            {
                RemoveMergeThread();
                UpdateMergeThreads();
                // In case we had stalled indexing, we can now wake up
                // and possibly un-stall:
                this.NotifyAll();
            }
        }
    }

    /// <summary>
    /// Runs a merge thread to execute a single merge, then exits.
    /// </summary>
    protected internal class MergeThread : ThreadWrapper, IComparable<MergeThread>
    {
        internal readonly IMergeSource mergeSource;
        internal readonly MergePolicy.OneMerge merge;
        internal readonly MergeRateLimiter rateLimiter;
        /// <summary>
        /// Sole constructor.
        /// </summary>
        public MergeThread(ConcurrentMergeScheduler pclass, IMergeSource mergeSource, MergePolicy.OneMerge merge)
        {
            this.pclass = pclass;
            this.mergeSource = mergeSource;
            this.merge = merge;
            this.rateLimiter = new MergeRateLimiter(merge.GetMergeProgress());
        }

        public virtual int CompareTo(MergeThread other)
        {
            // Larger merges sort first:
            return other.merge.estimatedMergeBytes.CompareTo(merge.estimatedMergeBytes);
        }

        public override void Run()
        {
            try
            {
                if (this.pclass.Verbose())
                {
                    this.pclass.Message(String.Format(Locale.ROOT, "merge thread {0} start", this.GetName()));
                }

                this.pclass.DoMerge(mergeSource, merge);
                if (this.pclass.Verbose())
                {
                    this.pclass.Message(String.Format(Locale.ROOT, "merge thread {0} merge segment [{1}] done estSize={2:f1} MB (written={3:f1} MB) runTime={4:f1}s (stopped={5:f1}s, paused={6:f1}s) rate={7}", this.GetName(), GetSegmentName(merge), BytesToMB(merge.estimatedMergeBytes), BytesToMB(rateLimiter.GetTotalBytesWritten()), NsToSec(JavaSystem.NanoTime() - merge.mergeStartNS), NsToSec(rateLimiter.GetTotalStoppedNS()), NsToSec(rateLimiter.GetTotalPausedNS()), RateToString(rateLimiter.GetMBPerSec())));
                }

                this.pclass.RunOnMergeFinished(mergeSource, merge, rateLimiter);
                if (this.pclass.Verbose())
                {
                    this.pclass.Message(String.Format(Locale.ROOT, "merge thread {0} end", this.GetName()));
                }
            }
            catch (Exception exc)
            {
                if (exc is MergePolicy.MergeAbortedException)
                {
                }
                else if (this.pclass.suppressExceptions == false)
                {
                    this.pclass.// suppressExceptions is normally only set during
                    // testing.
                    HandleMergeException(exc);
                }
            }
        }

        private readonly ConcurrentMergeScheduler pclass;
    }

    /// <summary>
    /// Called when an exception is hit in a background merge thread
    /// </summary>
    protected virtual void HandleMergeException(Exception exc)
    {
        throw new MergePolicy.MergeException(exc);
    }

    private bool suppressExceptions;
    /// <summary>
    /// Used for testing
    /// </summary>
    internal virtual void SetSuppressExceptions()
    {
        if (Verbose())
        {
            Message("will suppress merge exceptions");
        }

        suppressExceptions = true;
    }

    /// <summary>
    /// Used for testing
    /// </summary>
    internal virtual void ClearSuppressExceptions()
    {
        if (Verbose())
        {
            Message("will not suppress merge exceptions");
        }

        suppressExceptions = false;
    }

    public override string ToString()
    {
        return GetType().GetSimpleName() + ": " + "maxThreadCount=" + maxThreadCount + ", " + "maxMergeCount=" + maxMergeCount + ", " + "ioThrottle=" + JavaText.Format(doAutoIOThrottle);
    }

    private bool IsBacklog(long now, MergePolicy.OneMerge merge)
    {
        double mergeMB = BytesToMB(merge.estimatedMergeBytes);
        foreach (MergeThread mergeThread in mergeThreads)
        {
            long mergeStartNS = Interlocked.Read(ref mergeThread.merge.mergeStartNS);
            if (mergeThread.IsAlive() && mergeThread.merge != merge && mergeStartNS != -1 && mergeThread.merge.estimatedMergeBytes >= MIN_BIG_MERGE_MB * 1024 * 1024 && NsToSec(now - mergeStartNS) > 3.0)
            {
                double otherMergeMB = BytesToMB(mergeThread.merge.estimatedMergeBytes);
                double ratio = otherMergeMB / mergeMB;
                if (ratio > 0.3 && ratio < 3.0)
                {
                    return true;
                }
            }
        }

        return false;
    }

    /// <summary>
    /// Tunes IO throttle when a new merge starts.
    /// </summary>
    private void UpdateIOThrottle(MergePolicy.OneMerge newMerge, MergeRateLimiter rateLimiter)
    {
        lock (this)
        {
            if (doAutoIOThrottle == false)
            {
                return;
            }

            double mergeMB = BytesToMB(newMerge.estimatedMergeBytes);
            if (mergeMB < MIN_BIG_MERGE_MB)
            {
                // Only watch non-trivial merges for throttling; this is safe because the MP must eventually
                // have to do larger merges:
                return;
            }

            long now = JavaSystem.NanoTime();
            // Simplistic closed-loop feedback control: if we find any other similarly
            // sized merges running, then we are falling behind, so we bump up the
            // IO throttle, else we lower it:
            bool newBacklog = IsBacklog(now, newMerge);
            bool curBacklog = false;
            if (newBacklog == false)
            {
                if (mergeThreads.Count > maxThreadCount)
                {
                    // If there are already more than the maximum merge threads allowed, count that as backlog:
                    curBacklog = true;
                }
                else
                {
                    // Now see if any still-running merges are backlog'd:
                    foreach (MergeThread mergeThread in mergeThreads)
                    {
                        if (IsBacklog(now, mergeThread.merge))
                        {
                            curBacklog = true;
                            break;
                        }
                    }
                }
            }

            double curMBPerSec = targetMBPerSec;
            if (newBacklog)
            {
                // This new merge adds to the backlog: increase IO throttle by 20%
                targetMBPerSec *= 1.20;
                if (targetMBPerSec > MAX_MERGE_MB_PER_SEC)
                {
                    targetMBPerSec = MAX_MERGE_MB_PER_SEC;
                }

                if (Verbose())
                {
                    if (curMBPerSec == targetMBPerSec)
                    {
                        Message(String.Format(Locale.ROOT, "io throttle: new merge backlog; leave IO rate at ceiling {0:F1} MB/sec", targetMBPerSec));
                    }
                    else
                    {
                        Message(String.Format(Locale.ROOT, "io throttle: new merge backlog; increase IO rate to {0:F1} MB/sec", targetMBPerSec));
                    }
                }
            }
            else if (curBacklog)
            {
                // We still have an existing backlog; leave the rate as is:
                if (Verbose())
                {
                    Message(String.Format(Locale.ROOT, "io throttle: current merge backlog; leave IO rate at {0:F1} MB/sec", targetMBPerSec));
                }
            }
            else
            {
                // We are not falling behind: decrease IO throttle by 10%
                targetMBPerSec /= 1.10;
                if (targetMBPerSec < MIN_MERGE_MB_PER_SEC)
                {
                    targetMBPerSec = MIN_MERGE_MB_PER_SEC;
                }

                if (Verbose())
                {
                    if (curMBPerSec == targetMBPerSec)
                    {
                        Message(String.Format(Locale.ROOT, "io throttle: no merge backlog; leave IO rate at floor {0:F1} MB/sec", targetMBPerSec));
                    }
                    else
                    {
                        Message(String.Format(Locale.ROOT, "io throttle: no merge backlog; decrease IO rate to {0:F1} MB/sec", targetMBPerSec));
                    }
                }
            }

            double rate;
            if (newMerge.maxNumSegments != -1)
            {
                rate = forceMergeMBPerSec;
            }
            else
            {
                rate = targetMBPerSec;
            }

            rateLimiter.SetMBPerSec(rate);
            TargetMBPerSecChanged();
        }
    }

    /// <summary>
    /// Subclass can override to tweak targetMBPerSec.
    /// </summary>
    protected virtual void TargetMBPerSecChanged()
    {
    }

    private static double NsToSec(long ns)
    {
        return ns / (double)TimeUnit.SECONDS.ToNanos(1);
    }

    private static double BytesToMB(long bytes)
    {
        return bytes / 1024.0 / 1024.0;
    }

    private static string GetSegmentName(MergePolicy.OneMerge merge)
    {
        return merge.info != null ? merge.info.info.name : "_na_";
    }

    /// <summary>
    /// Sole constructor, with all settings set to default values.
    /// </summary>
    static ConcurrentMergeScheduler()
    {
        TestSecrets.SetConcurrentMergeSchedulerAccess(v => v.SetSuppressExceptions());
    }

    /// <summary>
    /// This executor provides intra-merge threads for parallel execution of merge tasks. It provides a
    /// limited number of threads to execute merge tasks. In particular, if the number of
    /// `mergeThreads` is equal to `maxThreadCount`, then the executor will execute the merge task in
    /// the calling thread.
    /// </summary>
    internal class CachedExecutor : Executor
    {
        private readonly AtomicInt32 activeCount = new AtomicInt32(0);
        private readonly ThreadPoolExecutor executor;
        public CachedExecutor(ConcurrentMergeScheduler pclass)
        {
            this.pclass = pclass;
            this.executor = new ThreadPoolExecutor(0, 1024, 1L, TimeUnit.MINUTES, new SynchronousQueue(), new NamedThreadFactory("CachedExecutor"));
        }

        internal void Shutdown()
        {
            executor.Shutdown();
        }

        public override void Execute(Runnable command)
        {
            bool isThreadAvailable;
            // we need to check if a thread is available before submitting the task to the executor
            // synchronize on CMS to get an accurate count of current threads
            lock (this.pclass)
            {
                int max = this.pclass.maxThreadCount - this.pclass.mergeThreads.Count - 1;
                int value = activeCount.Get();
                if (value < max)
                {
                    activeCount.IncrementAndGet();
                    if (Asserts.Enabled && !(activeCount.Get() > 0))
                        throw new InvalidOperationException("active count must be greater than 0 after increment");
                    isThreadAvailable = true;
                }
                else
                {
                    isThreadAvailable = false;
                }
            }

            if (isThreadAvailable)
            {
                executor.Execute(() =>
                {
                    try
                    {
                        command();
                    }
                    catch (Exception exc)
                    {
                        if (this.pclass.suppressExceptions == false)
                        {
                            // suppressExceptions is normally only set during
                            // testing.
                            this.pclass.HandleMergeException(exc);
                        }
                    }
                    finally
                    {
                        activeCount.DecrementAndGet();
                        if (Asserts.Enabled && !(activeCount.Get() >= 0))
                            throw new InvalidOperationException("unexpected negative active count");
                    }
                });
            }
            else
            {
                command();
            }
        }

        private readonly ConcurrentMergeScheduler pclass;
    }
}
