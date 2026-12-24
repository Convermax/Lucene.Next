using System.Diagnostics;

namespace Lucene.Support;

public class Condition : IDisposable
{
    private readonly Lock @lock;
    private readonly object waitSync = new object();
    private long generation;

    public Condition(Lock @lock)
    {
        this.@lock = @lock;
    }

    public long AwaitNanos(long pauseNanos)
    {
        if (!@lock.IsHeldByCurrentThread)
            throw new SynchronizationLockException("Current thread does not hold the lock");
        if (pauseNanos <= 0)
            return pauseNanos;
        long gen = Volatile.Read(ref generation);
        long start = Stopwatch.GetTimestamp();
        @lock.Exit();
        try
        {
            lock (waitSync)
            {
                while (Volatile.Read(ref generation) == gen)
                {
                    long remaining = pauseNanos - Stopwatch.GetElapsedTime(start).Ticks * 100;
                    if (remaining <= 0)
                        return remaining;
                    int waitMs = (int)Math.Min((remaining - 1) / 1_000_000 + 1, int.MaxValue);
                    Monitor.Wait(waitSync, waitMs);
                }
            }
            return pauseNanos - Stopwatch.GetElapsedTime(start).Ticks * 100;
        }
        finally
        {
            @lock.Enter();
        }
    }

    public void Dispose()
    {
    }

    public void SignalAll()
    {
        if (!@lock.IsHeldByCurrentThread)
            throw new SynchronizationLockException("Current thread does not hold the lock");
        lock (waitSync)
        {
            generation++;
            Monitor.PulseAll(waitSync);
        }
    }
}
