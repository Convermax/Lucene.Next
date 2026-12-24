using Lucene.Util;

namespace Lucene.Store;

/// <summary>
/// Abstract base class to rate limit IO. Typically implementations are shared across multiple
/// IndexInputs or IndexOutputs (for example those involved all merging). Those IndexInputs and
/// IndexOutputs would call <c>Pause</c> whenever the have read or written more than <c>GetMinPauseCheckBytes</c> bytes.
/// </summary>
public abstract class RateLimiter
{
    /// <summary>
    /// Sets an updated MB per second rate limit. A subclass is allowed to perform dynamic updates of
    /// the rate limit during use.
    /// </summary>
    public abstract void SetMBPerSec(double mbPerSec);
    /// <summary>
    /// The current MB per second rate limit.
    /// </summary>
    public abstract double GetMBPerSec();
    /// <summary>
    /// <para>
    /// Pauses, if necessary, to keep the instantaneous IO rate at or below the target.
    /// </para>
    /// <para>
    /// Note: the implementation is thread-safe
    /// </para>
    /// </summary>
    /// <returns>the pause time in nano seconds</returns>
    public abstract long Pause(long bytes);
    /// <summary>
    /// How many bytes caller should add up itself before invoking <see cref="Pause"/>. NOTE: The value
    /// returned by this method may change over time and is not guaranteed to be constant throughout
    /// the lifetime of the RateLimiter. Users are advised to refresh their local values with calls to
    /// this method to ensure consistency.
    /// </summary>
    public abstract long GetMinPauseCheckBytes();
    /// <summary>
    /// Simple class to rate limit IO.
    /// </summary>
    public class SimpleRateLimiter : RateLimiter
    {
        private static readonly int MIN_PAUSE_CHECK_MSEC = 5;
        private /*volatile*/ double mbPerSec;
        private /*volatile*/ long minPauseCheckBytes;
        private long lastNS;
        /// <summary>
        /// mbPerSec is the MB/sec max IO rate
        /// </summary>
        public SimpleRateLimiter(double mbPerSec)
        {
            SetMBPerSec(mbPerSec);
            lastNS = JavaSystem.NanoTime();
        }

        /// <summary>
        /// Sets an updated mb per second rate limit.
        /// </summary>
        public override void SetMBPerSec(double mbPerSec)
        {
            Volatile.Write(ref this.mbPerSec, mbPerSec);
            Volatile.Write(ref minPauseCheckBytes, (long)((MIN_PAUSE_CHECK_MSEC / 1000.0) * mbPerSec * 1024 * 1024));
        }

        public override long GetMinPauseCheckBytes()
        {
            return Volatile.Read(ref minPauseCheckBytes);
        }

        /// <summary>
        /// The current mb per second rate limit.
        /// </summary>
        public override double GetMBPerSec()
        {
            return Volatile.Read(ref this.mbPerSec);
        }

        /// <summary>
        /// Pauses, if necessary, to keep the instantaneous IO rate at or below the target. Be sure to
        /// only call this method when bytes &gt; <see cref="GetMinPauseCheckBytes"/>, otherwise it will pause
        /// way too long!
        /// </summary>
        /// <returns>the pause time in nano seconds</returns>
        [SuppressForbidden(reason: "Thread sleep")]
        public override long Pause(long bytes)
        {
            long startNS = JavaSystem.NanoTime();
            double secondsToPause = (bytes / 1024.0 / 1024.0) / Volatile.Read(ref this.mbPerSec);
            long targetNS;
            // Sync'd to read + write lastNS:
            lock (this)
            {
                // Time we should sleep until; this is purely instantaneous
                // rate (just adds seconds onto the last time we had paused to);
                // maybe we should also offer decayed recent history one?
                targetNS = lastNS + (long)(1000000000 * secondsToPause);
                if (startNS >= targetNS)
                {
                    // OK, current time is already beyond the target sleep time,
                    // no pausing to do.
                    // Set to startNS, not targetNS, to enforce the instant rate, not
                    // the "averaaged over all history" rate:
                    lastNS = startNS;
                    return 0;
                }

                lastNS = targetNS;
            }

            long curNS = startNS;
            // While loop because Thread.sleep doesn't always sleep
            // enough:
            while (true)
            {
                long pauseNS = targetNS - curNS;
                if (pauseNS > 0)
                {
                    try
                    {
                        // NOTE: except maybe on real-time JVMs, minimum realistic sleep time
                        // is 1 msec; if you pass just 1 nsec the default impl rounds
                        // this up to 1 msec:
                        int sleepNS;
                        int sleepMS;
                        if (pauseNS > 100000L * int.MaxValue)
                        {
                            // Not really practical (sleeping for 25 days) but we shouldn't overflow int:
                            sleepMS = int.MaxValue;
                            sleepNS = 0;
                        }
                        else
                        {
                            sleepMS = (int)(pauseNS / 1000000);
                            sleepNS = (int)(pauseNS % 1000000);
                        }

                        Thread.Sleep(TimeSpan.FromMilliseconds(sleepMS).Add(TimeSpan.FromTicks(sleepNS / 100)));
                    }
                    catch (System.Threading.ThreadInterruptedException ie)
                    {
                        throw new Util.ThreadInterruptedException(ie);
                    }

                    curNS = JavaSystem.NanoTime();
                    continue;
                }

                break;
            }

            return curNS - startNS;
        }
    }
}
