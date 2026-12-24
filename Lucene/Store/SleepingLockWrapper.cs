using Lucene.Util;

namespace Lucene.Store;

/// <summary>
/// <para>
/// Directory that wraps another, and that sleeps and retries if obtaining the lock fails.
/// </para>
/// <para>
/// This is not a good idea.
/// </para>
/// </summary>
public sealed class SleepingLockWrapper : FilterDirectory
{
    /// <summary>
    /// Pass this lockWaitTimeout to try forever to obtain the lock.
    /// </summary>
    public static readonly long LOCK_OBTAIN_WAIT_FOREVER = -1;
    /// <summary>
    /// How long <see cref="ObtainLock"/> waits, in milliseconds, in between attempts to acquire the lock.
    /// </summary>
    public static readonly long DEFAULT_POLL_INTERVAL = 1000;
    private readonly long lockWaitTimeout;
    private readonly long pollInterval;
    /// <summary>
    /// Create a new SleepingLockFactory
    /// </summary>
    /// <param name="delegate">underlying directory to wrap</param>
    /// <param name="lockWaitTimeout">length of time to wait in milliseconds or <see cref="LOCK_OBTAIN_WAIT_FOREVER"/> to retry forever.</param>
    public SleepingLockWrapper(Directory @delegate, long lockWaitTimeout) : this(@delegate, lockWaitTimeout, DEFAULT_POLL_INTERVAL)
    {
    }

    /// <summary>
    /// Create a new SleepingLockFactory
    /// </summary>
    /// <param name="delegate">underlying directory to wrap</param>
    /// <param name="lockWaitTimeout">length of time to wait in milliseconds or <see cref="LOCK_OBTAIN_WAIT_FOREVER"/> to retry forever.</param>
    /// <param name="pollInterval">poll once per this interval in milliseconds until <c>lockWaitTimeout</c>
    ///     is exceeded.</param>
    public SleepingLockWrapper(Directory @delegate, long lockWaitTimeout, long pollInterval) : base(@delegate)
    {
        this.lockWaitTimeout = lockWaitTimeout;
        this.pollInterval = pollInterval;
        if (lockWaitTimeout < 0 && lockWaitTimeout != LOCK_OBTAIN_WAIT_FOREVER)
        {
            throw new ArgumentException("lockWaitTimeout should be LOCK_OBTAIN_WAIT_FOREVER or a non-negative number (got " + lockWaitTimeout + ")");
        }

        if (pollInterval < 0)
        {
            throw new ArgumentException("pollInterval must be a non-negative number (got " + pollInterval + ")");
        }
    }

    [SuppressForbidden(reason: "Thread sleep")]
    public override Lock ObtainLock(string lockName)
    {
        LockObtainFailedException failureReason = null;
        long maxSleepCount = lockWaitTimeout / pollInterval;
        long sleepCount = 0;
        do
        {
            try
            {
                return @in.ObtainLock(lockName);
            }
            catch (LockObtainFailedException failed)
            {
                if (failureReason == null)
                {
                    failureReason = failed;
                }
            }

            try
            {
                Thread.Sleep(TimeSpan.FromMilliseconds(pollInterval));
            }
            catch (System.Threading.ThreadInterruptedException ie)
            {
                throw new Util.ThreadInterruptedException(ie);
            }
        }
        while (sleepCount++ < maxSleepCount || lockWaitTimeout == LOCK_OBTAIN_WAIT_FOREVER);
        // we failed to obtain the lock in the required time
        string reason = "Lock obtain timed out: " + this.ToString() + ": " + failureReason;
        throw new LockObtainFailedException(reason, failureReason);
    }

    public override string ToString()
    {
        return "SleepingLockWrapper(" + @in + ")";
    }
}
