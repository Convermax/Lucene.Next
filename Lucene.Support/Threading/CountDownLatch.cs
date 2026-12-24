using System.Diagnostics;

namespace Lucene.Support;

public class CountDownLatch
{
    private int count;
    private readonly ManualResetEvent released;

    public CountDownLatch(int count)
    {
        if (count < 0)
            throw new ArgumentException($"count < 0: {count}", nameof(count));
        this.count = count;
        released = new ManualResetEvent(count == 0);
    }

    public bool Await()
    {
        return released.WaitOne();
    }

    public bool Await(int v, TimeUnit unit)
    {
        ArgumentNullException.ThrowIfNull(unit);
        if (v <= 0)
            return released.WaitOne(0);
        long timeoutNanos = unit.ToNanos(v);
        if (timeoutNanos <= 0)
            return released.WaitOne(0);
        long start = Stopwatch.GetTimestamp();
        while (true)
        {
            long remaining = timeoutNanos - Stopwatch.GetElapsedTime(start).Ticks * 100;
            if (remaining <= 0)
                return released.WaitOne(0);
            int waitMs = (int)Math.Min((remaining - 1) / 1_000_000 + 1, int.MaxValue);
            if (released.WaitOne(waitMs))
                return true;
        }
    }

    public void CountDown()
    {
        while (true)
        {
            int current = Volatile.Read(ref count);
            if (current <= 0)
                return;
            if (Interlocked.CompareExchange(ref count, current - 1, current) == current)
            {
                if (current == 1)
                    released.Set();
                return;
            }
        }
    }

    public int GetCount()
    {
        return Volatile.Read(ref count);
    }

    public override string ToString()
    {
        return $"{GetType().FullName}[Count = {GetCount()}]";
    }
}
