using J2N;

namespace Special;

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

    public int AvailablePermits()
    {
        lock (monitor)
        {
            return permits;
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
        long deadline = Environment.TickCount64 + (unit.ToNanos(timeout) + 999_999) / 1_000_000;
        lock (monitor)
        {
            while (permits < 1)
            {
                long left = deadline - Environment.TickCount64;
                if (left <= 0)
                {
                    return false;
                }

                Monitor.Wait(monitor, (int)Math.Min(left, int.MaxValue));
            }

            permits--;
            return true;
        }
    }

    public void Acquire(int count = 1)
    {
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
}
