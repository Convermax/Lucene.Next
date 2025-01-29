using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace System;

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
        return false;
    }
    public static string GetName(this Thread th)
    {
        return th.Name;
    }
    public static ThreadGroup GetThreadGroup(this Thread th)
    {
        throw new NotImplementedException();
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
        return @lock.TryEnter();
    }
    public static bool IsHeldByCurrentThread(this Lock @lock)
    {
        return @lock.IsHeldByCurrentThread;
    }
    public static void Unlock(this Lock @lock)
    {
        @lock.Exit();
    }
    public static bool IsLocked(this Lock @lock)
    {
        throw new NotImplementedException();
    }
    public static bool TryAcquire(this Semaphore sem)
    {
        return sem.WaitOne(0);
    }
    public static void Acquire(this Semaphore sem, int val)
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
        throw new NotImplementedException();
    }


    public static void OnSpinWait()
    {
        throw new NotImplementedException();
    }

    public static bool Interrupted()
    {
        throw new NotImplementedException();
    }

    public static bool HoldsLock(object writer, bool workaroundExpected = true)
    {
        //Monitor.IsEntered
        return workaroundExpected;
    }
    public static void SetLength(this StringBuilder writer, int length)
    {
        throw new NotImplementedException();
    }
    public static void Set<T>(this ThreadLocal<T> th, T val)
    {
        throw new NotImplementedException();
    }
}
