using J2N.Threading.Atomic;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace J2N;

public static class ThreadingUtils
{
    public static object NORM_PRIORITY { get { throw new NotImplementedException(); } }

    public static void Lock(this Lock @lock)
    {
        @lock.Enter();
    }
    public static void LockInterruptibly(this Lock @lock)
    {
        @lock.Enter();
    }
    public static bool IsWriteLockHeldByCurrentThread(this ReaderWriterLockSlim @lock)
    {
        //TODO: find a way to check
        return @lock.IsWriteLockHeld;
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
    public static bool TryAcquire(this Semaphore sem)
    {
        return sem.WaitOne(0);
    }
    public static bool TryAcquire(this Semaphore sem, long sleep, TimeUnit timeout)
    {
        throw new NotImplementedException();
    }
    public static void Acquire(this Semaphore sem, int val)
    {
        throw new NotImplementedException();
    }
    
    public static int AvailablePermits(this Semaphore sem)
    {
        throw new NotImplementedException();
    }
    public static void DrainPermits(this Semaphore sem)
    {
        throw new NotImplementedException();
    }
    public static void Acquire(this BlockingCollection<int> sem, int val)
    {
        foreach (var item in Enumerable.Range(0, val))
        {
            sem.Take();
        }
    }
    public static bool TryAcquire(this BlockingCollection<int> sem)
    {
        return sem.TryTake(out var item);
    }
    public static void Release(this BlockingCollection<int> sem, int val)
    {
        foreach (var item in Enumerable.Range(0, val))
        {
            sem.Add(0);
        }
    }
    public static void Release(this BlockingCollection<int> sem)
    {
        sem.Add(0);
    }
    public static void Acquire(this Semaphore sem)
    {
        sem.WaitOne();
    }


    public static void OnSpinWait()
    {
        Thread.SpinWait(1);
    }

    public static bool Interrupted()
    {
        return ThreadWrapper.Create(Thread.CurrentThread).IsInterrupted;
    }

    public static bool HoldsLock(object writer, bool workaroundExpected = true)
    {
        //Monitor.IsEntered
        return workaroundExpected;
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
    public static T GetAndUpdate<T>(this AtomicReference<T> r, Func<T, T> update)
        where T : class
    {
        while (true)
        {
            var previous = r.Value;
            if (r.CompareAndSet(previous, update(previous)))
                return previous;
        }
    }
}
