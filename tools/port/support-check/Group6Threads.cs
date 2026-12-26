using System.Globalization;
using Lucene.Support;
using Semaphore = Lucene.Support.Semaphore;

namespace SupportCheck;

internal static class Group6Threads
{
    public static void Run(CheckOut @out)
    {
        CheckScheduledExecutor(@out);
        CheckSyncPrimitives(@out);
        CheckThreadsAndAtomics(@out);
    }

    private static void CheckScheduledExecutor(CheckOut @out)
    {
        @out.Section("ScheduledExecutor");
        var tf = new ThreadFactory();
        @out.Line("sched.badCore", @out.Catch(() => new ScheduledThreadPoolExecutor(-1, tf)));
        @out.Line("sched.nullFactory", @out.Catch(() => new ScheduledThreadPoolExecutor(1, null!)));
        var sched = new ScheduledThreadPoolExecutor(1, tf);
        try
        {
            @out.Line("sched.badDelay", @out.Catch(() => sched.ScheduleWithFixedDelay(() => { }, 0, 0, TimeUnit.Milliseconds)));
            @out.Line("sched.nullCmd", @out.Catch(() => sched.ScheduleWithFixedDelay(null!, 0, 10, TimeUnit.Milliseconds)));
            @out.Line("sched.nullUnit", @out.Catch(() => sched.ScheduleWithFixedDelay(() => { }, 0, 10, null!)));
            var ticks = new CountDownLatch(2);
            sched.ScheduleWithFixedDelay(() => ticks.CountDown(), 0, 5, TimeUnit.Milliseconds);
            @out.Line("sched.ran2", ticks.Await(5, TimeUnit.Seconds));
        }
        catch (Exception t)
        {
            @out.Line("sched.unexpected", CheckOut.TagException(t));
        }
        finally
        {
            sched.Shutdown();
        }
        @out.Line("sched.afterShut", @out.Catch(() => sched.ScheduleWithFixedDelay(() => { }, 0, 10, TimeUnit.Milliseconds)));
        @out.Count(6);

        @out.EndSection("ScheduledExecutor");
    }

    private static void CheckSyncPrimitives(CheckOut @out)
    {
        @out.Section("SyncPrimitives");

        @out.Line("latch.neg", @out.Catch(() => new CountDownLatch(-1)));
        var l0 = new CountDownLatch(0);
        @out.Line("latch.zero", l0.Count + ":" + @out.CatchVal(() => l0.Await(0, TimeUnit.Milliseconds), b => b ? "true" : "false"));
        var l1 = new CountDownLatch(1);
        @out.Line("latch.await0", @out.CatchVal(() => l1.Await(0, TimeUnit.Milliseconds), b => b ? "true" : "false"));
        @out.Line("latch.awaitNeg", @out.CatchVal(() => l1.Await(-5, TimeUnit.Milliseconds), b => b ? "true" : "false"));
        @out.Line("latch.nullUnit", @out.Catch(() => l1.Await(1, null!)));
        l1.CountDown();
        l1.CountDown();
        @out.Line("latch.floor0", l1.Count);
        var lw = new CountDownLatch(1);
        var lwt = new Thread(() => lw.CountDown());
        lwt.Start();
        @out.Line("latch.wake", @out.CatchVal(() => lw.Await(5000, TimeUnit.Milliseconds), b => b ? "true" : "false"));
        lwt.Join();

        var sPos = new Semaphore(2);
        @out.Line("sem.pos", sPos.AvailablePermits + ":" + sPos.TryAcquire().ToString().ToLowerInvariant() + ":" + sPos.AvailablePermits);
        @out.Line("sem.try0", @out.CatchVal(() => sPos.TryAcquire(0, TimeUnit.Milliseconds), b => b ? "true" : "false"));
        @out.Line("sem.tryNeg", @out.CatchVal(() => sPos.TryAcquire(-5, TimeUnit.Milliseconds), b => b ? "true" : "false"));
        @out.Line("sem.tryEmpty", sPos.TryAcquire());
        @out.Line("sem.nullUnit", @out.Catch(() => sPos.TryAcquire(1, null!)));
        @out.Line("sem.negAcq", @out.Catch(() => sPos.Acquire(-1)));
        @out.Line("sem.negRel", @out.Catch(() => sPos.Release(-1)));
        var sBig = new Semaphore(0);
        var sRel = new Thread(() =>
        {
            Thread.Sleep(20);
            sBig.Release(2);
        });
        sRel.Start();
        @out.Line("sem.maxTimeout", @out.CatchVal(() => sBig.TryAcquire(long.MaxValue, TimeUnit.Seconds), b => b ? "true" : "false"));
        sRel.Join();
        @out.Line("sem.drainPos", sBig.DrainPermits() + ":" + sBig.AvailablePermits);
        var sNeg = new Semaphore(-2);
        @out.Line("sem.drainNeg", sNeg.AvailablePermits + ":" + sNeg.DrainPermits() + ":" + sNeg.AvailablePermits);

        var rw = new ReentrantReadWriteLock();
        ReentrantReadWriteLock.ReadLock rl = rw.GetReadLock();
        ReentrantReadWriteLock.WriteLock wl = rw.GetWriteLock();
        @out.Line("rw.unlockReadUnheld", @out.Catch(() => rl.Unlock()));
        @out.Line("rw.unlockWriteUnheld", @out.Catch(() => wl.Unlock()));

        rl.Lock();
        rl.Lock();
        @out.Line("rw.readReent", rl.IsHeldByCurrentThread);
        rl.Unlock();
        rl.Unlock();

        wl.Lock();
        wl.Lock();
        rl.Lock();
        wl.Unlock();
        @out.Line("rw.downgradeMid", $"{wl.IsHeldByCurrentThread}:{rl.IsHeldByCurrentThread}".ToLowerInvariant());
        wl.Unlock();
        @out.Line("rw.downgradeAfterW", $"{wl.IsHeldByCurrentThread}:{rl.IsHeldByCurrentThread}".ToLowerInvariant());
        rl.Unlock();
        @out.Line("rw.downgradeDone", $"{wl.IsHeldByCurrentThread}:{rl.IsHeldByCurrentThread}".ToLowerInvariant());

        var twoReaders = new CountDownLatch(2);
        bool[] readersOk = [false, false];
        var r1 = new Thread(() =>
        {
            rl.Lock();
            try
            {
                twoReaders.CountDown();
                readersOk[0] = twoReaders.Await(5, TimeUnit.Seconds);
            }
            finally { rl.Unlock(); }
        });
        var r2 = new Thread(() =>
        {
            rl.Lock();
            try
            {
                twoReaders.CountDown();
                readersOk[1] = twoReaders.Await(5, TimeUnit.Seconds);
            }
            finally { rl.Unlock(); }
        });
        r1.Start();
        r2.Start();
        r1.Join();
        r2.Join();
        @out.Line("rw.concurrentReaders", readersOk[0] && readersOk[1]);

        var lk = new Lock();
        Condition cond = lk.NewCondition();
        @out.Line("cond.awaitUnheld", @out.Catch(() => cond.AwaitNanos(10)));
        @out.Line("cond.signalUnheld", @out.Catch(() => cond.SignalAll()));
        lk.Lock();
        try
        {
            long r0 = cond.AwaitNanos(0);
            long rn = cond.AwaitNanos(-100);
            long rto = cond.AwaitNanos(50_000_000L);
            @out.Line("cond.zeroNegTo", $"{r0 <= 0}:{rn <= 0}:{rto <= 0}:{lk.IsHeldByCurrentThread()}".ToLowerInvariant());
        }
        finally
        {
            lk.Unlock();
        }

        bool flag = false;
        var waiting = new CountDownLatch(1);
        var waiter = new Thread(() =>
        {
            lk.Lock();
            try
            {
                waiting.CountDown();
                long rem = cond.AwaitNanos(2_000_000_000L);
                @out.Line("cond.signaled", $"{flag}:{rem > 0}:{lk.IsHeldByCurrentThread()}".ToLowerInvariant());
            }
            finally
            {
                lk.Unlock();
            }
        });
        waiter.Start();
        waiting.Await(5, TimeUnit.Seconds);
        lk.Lock();
        try
        {
            flag = true;
            cond.SignalAll();
        }
        finally
        {
            lk.Unlock();
        }
        waiter.Join();
        @out.Count(13);

        @out.EndSection("SyncPrimitives");
    }

    private static void CheckThreadsAndAtomics(CheckOut @out)
    {
        @out.Section("ThreadsAndAtomics");

        var named = new ThreadWrapper(() => { }, "custom");
        @out.Line("th.name", named.Name);
        named.Name = "renamed";
        named.SetDaemon(true);
        @out.Line("th.renamed", named.Name + ":true");
        var defName = new ThreadWrapper(() => { });
        @out.Line("th.defNameNonEmpty", !string.IsNullOrEmpty(defName.Name));
        @out.Line("th.joinNeg", @out.Catch(() => named.Join(-1)));
        @out.Line("th.sleepNeg", @out.Catch(() => named.Sleep(-1)));
        @out.Line("th.sleepOk", @out.Catch(() => named.Sleep(1)));

        var ran = new AtomicBoolean(false);
        var worker = new ThreadWrapper(() => ran.Set(true));
        worker.Start();
        worker.Join();
        @out.Line("th.startJoin", ran.Get().ToString().ToLowerInvariant() + ":" + worker.IsAlive.ToString().ToLowerInvariant());

        var uncaught = new AtomicReference<string>();
        var throwing = new ThreadWrapper(() => throw new InvalidOperationException("uex"));
        throwing.SetUncaughtExceptionHandler((_, ex) => uncaught.Set(CheckOut.TagException(ex)));
        throwing.Start();
        @out.Line("th.joinUncaught", @out.Catch(() => throwing.Join()) + ":" + uncaught.Get());

        var intrRes = new AtomicBoolean();
        var intrClear = new AtomicBoolean();
        var intrTh = new ThreadWrapper(() =>
        {
            ThreadWrapper.Create(Thread.CurrentThread).Interrupt();
            intrRes.Set(ThreadingUtils.Interrupted());
            intrClear.Set(ThreadingUtils.Interrupted());
        });
        intrTh.Start();
        intrTh.Join();
        @out.Line("th.interrupted", intrRes.Get().ToString().ToLowerInvariant() + ":" + intrClear.Get().ToString().ToLowerInvariant());

        Thread? nullTh = null;
        ThreadWrapper? nullTw = null;
        @out.Line("th.eqNull", $"{nullTh == nullTw!}:{nullTh! == named}:{named == nullTh!}".ToLowerInvariant());

        var ai = new AtomicInt32(10);
        @out.Line("ai", $"{ai.Get()}:{ai.IncrementAndGet()}:{ai.DecrementAndGet()}:{ai.AddAndGet(5)}:{ai.GetAndIncrement()}:{ai.GetAndDecrement()}:{ai.GetAndAdd(-5)}:{ai.CompareAndSet(10, 20)}:{ai.CompareAndSet(10, 30)}:{ai.AccumulateAndGet(3, (a, b) => a + b)}:{ai}".Replace("True", "true").Replace("False", "false"));

        var al = new AtomicInt64(100L);
        @out.Line("al", $"{al.Get()}:{al.IncrementAndGet()}:{al.DecrementAndGet()}:{al.AddAndGet(10L)}:{al.GetAndIncrement()}:{al.GetAndAdd(-10L)}:{al.CompareAndSet(101L, 50L)}:{al.AccumulateAndGet(5L, (a, b) => a + b)}:{al.UpdateAndGet(x => x * 2)}:{al}".Replace("True", "true").Replace("False", "false"));

        var ab = new AtomicBoolean(false);
        @out.Line("ab", $"{ab.Get()}:{ab.GetAndSet(true)}:{ab.CompareAndSet(true, false)}:{ab}".Replace("True", "true").Replace("False", "false"));

        var ar = new AtomicReference<string>(null);
        @out.Line("ar", $"{ar}:{ar.GetAndSet("a") ?? "null"}:{ar.CompareAndSet("a", "b")}:{ar.GetAndUpdate(s => s + "!")}:{ar}".Replace("True", "true").Replace("False", "false"));

        var adder = new LongAdder();
        adder.Increment();
        adder.Add(41L);
        @out.Line("adder", $"{adder.Sum}:{adder.IntValue}:{adder}");

        @out.Line("lacc.nullCtor", @out.Catch(() => new LongAccumulator(null!, 0)));
        var acc = new LongAccumulator(Math.Max, 5L);
        acc.Accumulate(3L);
        acc.Accumulate(9L);
        @out.Line("lacc", $"{acc.Get()}:{acc}");
        var tw = new ThreadWrapper(() => { }, "fmt-worker");
        string twStr = tw.ToString();
        string rawStr = JavaText.Format(new Thread(() => { }) { Name = "fmt-worker" });
        @out.Line("tw.strFmt", twStr.StartsWith("Thread[#", StringComparison.Ordinal) && twStr.EndsWith(",fmt-worker,5,]", StringComparison.Ordinal));
        @out.Line("thr.strFmt", rawStr.StartsWith("Thread[#", StringComparison.Ordinal) && rawStr.EndsWith(",fmt-worker,5,]", StringComparison.Ordinal));
        var cdl = new CountDownLatch(3);
        @out.Line("cdl.str", cdl.ToString()[(cdl.ToString().IndexOf('['))..]);
        var sem = new Lucene.Support.Semaphore(2);
        @out.Line("sem.str", sem.ToString()[(sem.ToString().IndexOf('['))..]);
        @out.Count(19);

        @out.EndSection("ThreadsAndAtomics");
    }
}
