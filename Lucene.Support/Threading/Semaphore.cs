namespace Lucene.Support;

/// <summary>
/// java.util.concurrent.Semaphore: a permit count without an upper bound, several permits taken or
/// returned at once.
/// </summary>
public sealed class Semaphore
{
    private readonly object monitor = new object();
    private int permits;

    public Semaphore(int permits)
    {
        this.permits = permits;
    }

    public int AvailablePermits
    {
        get
        {
            lock (monitor)
            {
                return permits;
            }
        }
    }

    public bool TryAcquire()
    {
        lock (monitor)
        {
            if (permits < 1)
            {
                return false;
            }

            permits--;
            return true;
        }
    }

    public bool TryAcquire(long timeout, TimeUnit unit)
    {
        ArgumentNullException.ThrowIfNull(unit);
        long timeoutNanos = unit.ToNanos(timeout);
        long start = System.Diagnostics.Stopwatch.GetTimestamp();
        lock (monitor)
        {
            while (permits < 1)
            {
                long left = timeoutNanos - System.Diagnostics.Stopwatch.GetElapsedTime(start).Ticks * 100;
                if (left <= 0)
                {
                    return false;
                }

                int waitMs = (int)Math.Min((left - 1) / 1_000_000 + 1, int.MaxValue);
                Monitor.Wait(monitor, waitMs);
            }

            permits--;
            return true;
        }
    }

    public void Acquire(int count = 1)
    {
        if (count < 0)
            throw new ArgumentException($"permits < 0: {count}", nameof(count));
        lock (monitor)
        {
            while (permits < count)
            {
                Monitor.Wait(monitor);
            }

            permits -= count;
        }
    }

    public void Release(int count = 1)
    {
        if (count < 0)
            throw new ArgumentException($"permits < 0: {count}", nameof(count));
        lock (monitor)
        {
            permits = checked(permits + count);
            Monitor.PulseAll(monitor);
        }
    }

    public int DrainPermits()
    {
        lock (monitor)
        {
            int drained = permits;
            permits = 0;
            return drained;
        }
    }

    public override string ToString()
    {
        return $"{GetType().FullName}[Permits = {AvailablePermits}]";
    }
}
