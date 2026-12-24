using System.Text;

namespace Lucene.Support;

public static class ThreadingUtils
{
    public static void Lock(this Lock @lock)
    {
        @lock.Enter();
    }

    public static void LockInterruptibly(this Lock @lock)
    {
        @lock.Enter();
    }
    // A thread of Java always has a name.
    public static string GetName(this Thread th)
    {
        return th.Name ?? "Thread-" + th.ManagedThreadId;
    }
    // .NET has no thread groups; ThreadWrapper ignores the one it is given.
    public static ThreadGroup? GetThreadGroup(this Thread th)
    {
        return null;
    }

    public static bool TryLock(this Lock @lock)
    {
        return @lock.TryEnter();
    }

    public static Condition NewCondition(this Lock @lock)
    {
        return new Condition(@lock);
    }

    public static bool TryLock(this Lock @lock, long time, TimeUnit unit)
    {
        ArgumentNullException.ThrowIfNull(unit);
        if (time <= 0)
            return @lock.TryEnter();
        long timeoutNanos = unit.ToNanos(time);
        if (timeoutNanos <= 0)
            return @lock.TryEnter();
        long start = System.Diagnostics.Stopwatch.GetTimestamp();
        while (true)
        {
            long remainingNanos = timeoutNanos - System.Diagnostics.Stopwatch.GetElapsedTime(start).Ticks * 100;
            if (remainingNanos <= 0)
                return false;
            int waitMs = (int)Math.Min((remainingNanos - 1) / 1_000_000 + 1, int.MaxValue);
            if (@lock.TryEnter(waitMs))
                return true;
        }
    }

    public static bool IsHeldByCurrentThread(this Lock @lock)
    {
        return @lock.IsHeldByCurrentThread;
    }

    public static void Unlock(this Lock @lock)
    {
        @lock.Exit();
    }

    public static void OnSpinWait()
    {
        Thread.SpinWait(1);
    }

    public static bool Interrupted()
    {
        var tw = ThreadWrapper.Create(Thread.CurrentThread);
        bool was = tw.IsInterrupted;
        tw.IsInterrupted = false;
        return was;
    }

    public static bool HoldsLock(object value)
    {
        return Monitor.IsEntered(value);
    }

    public static void SetLength(this StringBuilder writer, int length)
    {
        writer.Length = length;
    }

    public static void TrimToSize(this StringBuilder writer)
    {
        writer.Capacity = writer.Length;
    }

    public static void Set<T>(this ThreadLocal<T> th, T val)
    {
        th.Value = val;
    }
}
