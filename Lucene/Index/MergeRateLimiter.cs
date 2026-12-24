using Lucene.Store;
using static Lucene.Index.MergePolicy.OneMergeProgress;

namespace Lucene.Index;

/// <summary>
/// This is the <see cref="RateLimiter"/> that <see cref="IndexWriter"/> assigns to each running merge, to give
/// <see cref="MergeScheduler"/>s ionice like control.
/// </summary>
/// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
public class MergeRateLimiter : RateLimiter
{
    private static readonly int MIN_PAUSE_CHECK_MSEC = 25;
    private static readonly long MIN_PAUSE_NS = TimeUnit.MILLISECONDS.ToNanos(2);
    private static readonly long MAX_PAUSE_NS = TimeUnit.MILLISECONDS.ToNanos(250);
    private /*volatile*/ double mbPerSec;
    private /*volatile*/ long minPauseCheckBytes;
    private AtomicInt64 lastNS = new AtomicInt64(0);
    private AtomicInt64 totalBytesWritten = new AtomicInt64();
    private readonly MergePolicy.OneMergeProgress mergeProgress;
    /// <summary>
    /// Sole constructor.
    /// </summary>
    public MergeRateLimiter(MergePolicy.OneMergeProgress mergeProgress)
    {
        // Initially no IO limit; use setter here so minPauseCheckBytes is set:
        this.mergeProgress = mergeProgress;
        SetMBPerSec(double.PositiveInfinity);
    }

    public override void SetMBPerSec(double mbPerSec)
    {
        // Synchronized to make updates to mbPerSec and minPauseCheckBytes atomic.
        lock (this)
        {
            // 0.0 is allowed: it means the merge is paused
            if (mbPerSec < 0.0)
            {
                throw new ArgumentException("mbPerSec must be positive; got: " + mbPerSec);
            }

            Volatile.Write(ref this.mbPerSec, mbPerSec);
            // NOTE: double.PositiveInfinity casts to long.MaxValue
            Volatile.Write(ref this.minPauseCheckBytes, Math.Min(1024 * 1024, (long)((MIN_PAUSE_CHECK_MSEC / 1000.0) * mbPerSec * 1024 * 1024)));
            if (Asserts.Enabled && !(Volatile.Read(ref minPauseCheckBytes) >= 0))
                throw new InvalidOperationException("minPauseCheckBytes>=0");
        }

        mergeProgress.Wakeup();
    }

    public override double GetMBPerSec()
    {
        return Volatile.Read(ref mbPerSec);
    }

    /// <summary>
    /// Returns total bytes written by this merge.
    /// </summary>
    public virtual long GetTotalBytesWritten()
    {
        return totalBytesWritten.Get();
    }

    public override long Pause(long bytes)
    {
        totalBytesWritten.AddAndGet(bytes);
        // While loop because we may wake up and check again when our rate limit
        // is changed while we were pausing:
        long paused = 0;
        long delta;
        while ((delta = MaybePause(bytes)) >= 0)
        {
            // Keep waiting.
            paused += delta;
        }

        return paused;
    }

    /// <summary>
    /// Total NS merge was stopped.
    /// </summary>
    public virtual long GetTotalStoppedNS()
    {
        return mergeProgress.GetPauseTimes()[PauseReason.STOPPED];
    }

    /// <summary>
    /// Total NS merge was paused to rate limit IO.
    /// </summary>
    public virtual long GetTotalPausedNS()
    {
        return mergeProgress.GetPauseTimes()[PauseReason.PAUSED];
    }

    /// <summary>
    /// Returns the number of nanoseconds spent in a paused state or <c>-1</c> if no pause was
    /// applied. If the thread needs pausing, this method delegates to the linked <see cref="Lucene.Index.MergePolicy.OneMergeProgress"/>.
    /// </summary>
    private long MaybePause(long bytes)
    {
        // Now is a good time to abort the merge:
        if (mergeProgress.IsAborted())
        {
            throw new MergePolicy.MergeAbortedException("Merge aborted.");
        }

        // read from volatile rate once.
        double rate = Volatile.Read(ref mbPerSec);
        double secondsToPause = (bytes / 1024.0 / 1024.0) / rate;
        AtomicInt64 curPauseNSSetter = new AtomicInt64();
        // While we use updateAndGet to avoid a race condition between multiple threads, this doesn't
        // mean
        // that multiple threads will end up getting paused at the same time.
        // We only pause the calling thread. This means if the upstream caller (e.g.
        // ConcurrentMergeScheduler)
        // is using multiple intra-threads, they will all be paused independently.
        lastNS.UpdateAndGet((last) =>
        {
            long curNS = JavaSystem.NanoTime();
            // Time we should sleep until; this is purely instantaneous
            // rate (just adds seconds onto the last time we had paused to);
            // maybe we should also offer decayed recent history one?
            long targetNS = last + (long)(1000000000 * secondsToPause);
            long curPauseNS = targetNS - curNS;
            // We don't bother with thread pausing if the pause is smaller than 2 msec.
            if (curPauseNS <= MIN_PAUSE_NS)
            {
                // Set to curNS, not targetNS, to enforce the instant rate, not
                // the "averaged over all history" rate:
                curPauseNSSetter.Set(0);
                return curNS;
            }

            curPauseNSSetter.Set(curPauseNS);
            return last;
        });
        if (curPauseNSSetter.Get() == 0)
        {
            return -1;
        }

        long curPauseNS = curPauseNSSetter.Get();
        // Defensive: don't sleep for too long; the loop above will call us again if
        // we should keep sleeping and the rate may be adjusted in between.
        if (curPauseNS > MAX_PAUSE_NS)
        {
            curPauseNS = MAX_PAUSE_NS;
        }

        long start = JavaSystem.NanoTime();
        try
        {
            mergeProgress.PauseNanos(curPauseNS, rate == 0.0 ? PauseReason.STOPPED : PauseReason.PAUSED, () => rate == Volatile.Read(ref mbPerSec));
        }
        catch (System.Threading.ThreadInterruptedException ie)
        {
            throw new Util.ThreadInterruptedException(ie);
        }

        return JavaSystem.NanoTime() - start;
    }

    public override long GetMinPauseCheckBytes()
    {
        return Volatile.Read(ref minPauseCheckBytes);
    }
}
