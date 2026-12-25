using System.Globalization;
using Lucene.Support;
using Semaphore = Lucene.Support.Semaphore;

namespace SupportCheck;

internal static class Group6Threads
{
    public static void Run(CheckOut @out)
    {
        CheckCompletableFuture(@out);
        CheckExecutorsFutures(@out);
        CheckSyncPrimitives(@out);
        CheckThreadsAndAtomics(@out);
    }

    private static string CauseTag(Exception t)
    {
        Exception? c = t.InnerException;
        return CheckOut.TagException(t) + ":" + (c is null ? "none" : CheckOut.TagException(c));
    }

    private static void CheckCompletableFuture(CheckOut @out)
    {
        @out.Section("CompletableFutureSection");

        var cf = new CompletableFuture<int>();
        @out.Line("cf.initDone", cf.IsDone());
        @out.Line("cf.initEx", cf.IsCompletedExceptionally());
        @out.Line("cf.getNowInit", cf.GetNow<int>(99)!.Value);
        @out.Line("cf.complete1", cf.Complete(7));
        @out.Line("cf.complete2", cf.Complete(8));
        @out.Line("cf.done", cf.IsDone());
        @out.Line("cf.get", @out.CatchVal(() => cf.Get(), v => v.ToString(CultureInfo.InvariantCulture)));
        @out.Line("cf.getTimeoutNeg", @out.CatchVal(() => cf.Get(-1, TimeUnit.MILLISECONDS), v => v.ToString(CultureInfo.InvariantCulture)));
        @out.Line("cf.getNowDone", cf.GetNow<int>(99)!.Value);
        @out.Line("cf.cancelAfterDone", cf.Cancel(false));

        var cfPending = new CompletableFuture<int>();
        @out.Line("cf.getTimeout", @out.Catch(() => cfPending.Get(0L, TimeUnit.MILLISECONDS)));
        @out.Line("cf.getTimeoutNullUnit", @out.Catch(() => cf.Get(1L, null!)));
        @out.Line("cf.getTimeoutIntNullUnit", @out.Catch(() => cf.Get(1, null!)));

        var cfFail = new CompletableFuture<int>();
        @out.Line("cf.compEx1", cfFail.CompleteExceptionally(new ArgumentException("bad")));
        @out.Line("cf.compEx2", cfFail.CompleteExceptionally(new InvalidOperationException("ignored")));
        @out.Line("cf.failDone", cfFail.IsDone());
        @out.Line("cf.failEx", cfFail.IsCompletedExceptionally());
        string failGet;
        try { cfFail.Get(); failGet = "OK"; } catch (Exception t) { failGet = CauseTag(t); }
        @out.Line("cf.failGet", failGet);
        string failGetNow;
        try { cfFail.GetNow<int>(99); failGetNow = "OK"; } catch (Exception t) { failGetNow = CauseTag(t); }
        @out.Line("cf.failGetNow", failGetNow);

        var cfCanc = new CompletableFuture<int>();
        @out.Line("cf.cancel1", cfCanc.Cancel(false));
        @out.Line("cf.cancel2", cfCanc.Cancel(false));
        @out.Line("cf.cancDone", cfCanc.IsDone());
        @out.Line("cf.cancEx", cfCanc.IsCompletedExceptionally());
        @out.Line("cf.cancGet", @out.Catch(() => cfCanc.Get()));
        @out.Line("cf.cancGetNow", @out.Catch(() => cfCanc.GetNow<int>(99)));

        @out.Line("cf.allOfEmpty", CompletableFuture<int>.AllOf<int>().IsDone());
        var a1 = new CompletableFuture<int>();
        var a2 = new CompletableFuture<int>();
        CompletableFuture<JavaVoid> all = CompletableFuture<int>.AllOf(a1, a2);
        @out.Line("cf.allOfWait1", all.IsDone());
        a1.Complete(1);
        @out.Line("cf.allOfWait2", all.IsDone());
        a2.Complete(2);
        @out.Line("cf.allOfDone", @out.Catch(() => all.Get()));
        string allFail;
        try { CompletableFuture<int>.AllOf(a1, cfFail).Get(); allFail = "OK"; } catch (Exception t) { allFail = CauseTag(t); }
        @out.Line("cf.allOfFail", allFail);
        string allCanc;
        try { CompletableFuture<int>.AllOf(a1, cfCanc).Get(); allCanc = "OK"; } catch (Exception t) { allCanc = CauseTag(t); }
        @out.Line("cf.allOfCanc", allCanc);
        @out.Line("cf.allOfNullArr", @out.Catch(() => CompletableFuture<int>.AllOf<int>(null!)));
        @out.Line("cf.allOfNullElem", @out.Catch(() => CompletableFuture<int>.AllOf(a1, null!)));

        ExecutorService inline = ForkJoinPool.CommonPool();
        CompletableFuture<int> saOk = CompletableFuture<int>.SupplyAsync(() => 42, inline);
        @out.Line("cf.supplyOk", @out.CatchVal(() => saOk.Get(), v => v.ToString(CultureInfo.InvariantCulture)));
        CompletableFuture<int> saFail = CompletableFuture<int>.SupplyAsync<int>(() => throw new ArgumentException("boom"), inline);
        string saFailTag;
        try { saFail.Get(); saFailTag = "OK"; } catch (Exception t) { saFailTag = CauseTag(t); }
        @out.Line("cf.supplyFail", saFailTag);
        @out.Line("cf.supplyNullFn", @out.Catch(() => CompletableFuture<int>.SupplyAsync<int>(null!, inline)));
        @out.Line("cf.supplyNullEx", @out.Catch(() => CompletableFuture<int>.SupplyAsync(() => 1, null!)));

        CompletableFuture<JavaVoid> doneNull = CompletableFuture<JavaVoid>.CompletedFuture(null!);
        @out.Line("cf.completedNull", doneNull.IsDone().ToString().ToLowerInvariant() + ":" + @out.CatchVal(() => doneNull.Get(), v => v is null ? "null" : v.ToString()!));
        @out.Count(23);

        @out.EndSection("CompletableFutureSection");
    }

    private static void CheckExecutorsFutures(CheckOut @out)
    {
        @out.Section("ExecutorsFutures");

        int ftRuns = 0;
        var ft = new FutureTask<string>(() => { ftRuns++; return "val"; });
        @out.Line("ft.initDone", ft.IsDone());
        @out.Line("ft.timeout", @out.Catch(() => ft.Get(0, TimeUnit.MILLISECONDS)));
        ft.Run();
        ft.Run();
        @out.Line("ft.runOnce", ftRuns + ":" + @out.CatchVal(() => ft.Get(), s => s));
        @out.Line("ft.nullUnit", @out.Catch(() => ft.Get(1, null!)));

        var ftVal = new FutureTask<int>(() => { }, 42);
        ftVal.Run();
        @out.Line("ft.runnableVal", @out.CatchVal(() => ftVal.Get(), v => v.ToString(CultureInfo.InvariantCulture)));

        var ftErr = new FutureTask<string>(() => throw new ArgumentException("e"));
        ftErr.Run();
        string ftErrTag;
        try { ftErr.Get(); ftErrTag = "OK"; } catch (Exception t) { ftErrTag = CauseTag(t); }
        @out.Line("ft.err", ftErrTag);

        var ftCanc = new FutureTask<string>(() => "no");
        @out.Line("ft.canc1", ftCanc.Cancel(false));
        @out.Line("ft.canc2", ftCanc.Cancel(false));
        @out.Line("ft.cancGet", @out.Catch(() => ftCanc.Get()));
        @out.Line("ft.nullCall", @out.Catch(() => new FutureTask<string>(null!)));
        @out.Line("ft.nullRun", @out.Catch(() => new FutureTask<int>(null!, 1)));

        var tf = new ThreadFactory();
        @out.Line("tpe.badZero", @out.Catch(() => Executors.NewFixedThreadPool(0, tf)));
        @out.Line("tpe.badNeg", @out.Catch(() => Executors.NewFixedThreadPool(-1, tf)));
        @out.Line("tpe.badCoreMax", @out.Catch(() => new ThreadPoolExecutor(3, 2, 0L, TimeUnit.MILLISECONDS, new LinkedBlockingQueue<Runnable>(), tf)));
        @out.Line("tpe.badKeep", @out.Catch(() => new ThreadPoolExecutor(1, 2, -1L, TimeUnit.MILLISECONDS, new LinkedBlockingQueue<Runnable>(), tf)));
        @out.Line("tpe.nullUnit", @out.Catch(() => new ThreadPoolExecutor(1, 2, 0L, null!, new LinkedBlockingQueue<Runnable>(), tf)));
        @out.Line("tpe.nullQueue", @out.Catch(() => new ThreadPoolExecutor(1, 2, 0L, TimeUnit.MILLISECONDS, null!, tf)));
        @out.Line("tpe.nullSyncQ", @out.Catch(() => new ThreadPoolExecutor(0, 2, 1L, TimeUnit.SECONDS, (SynchronousQueue)null!, tf)));
        @out.Line("tpe.nullFactory", @out.Catch(() => new ThreadPoolExecutor(1, 2, 0L, TimeUnit.MILLISECONDS, new LinkedBlockingQueue<Runnable>(), null!)));

        ExecutorService @fixed = Executors.NewFixedThreadPool(2, tf)!;
        try
        {
            var both = new CountDownLatch(2);
            IFuture<bool> p1 = @fixed.Submit(() => { both.CountDown(); return both.Await(5, TimeUnit.SECONDS); });
            IFuture<bool> p2 = @fixed.Submit(() => { both.CountDown(); return both.Await(5, TimeUnit.SECONDS); });
            @out.Line("fixed.parallel", p1.Get() && p2.Get());
            IFuture<int> ok = @fixed.Submit(() => 123);
            @out.Line("fixed.submitVal", ok.Get());
            IFuture<JavaVoid> voidF = @fixed.Submit(() => { });
            voidF.Get();
            @out.Line("fixed.submitAct", true);
            IFuture<int> errF = @fixed.Submit<int>(() => throw new ArgumentException("x"));
            string errFTag;
            try { errF.Get(); errFTag = "OK"; } catch (Exception t) { errFTag = CauseTag(t); }
            @out.Line("fixed.submitErr", errFTag);
            @out.Line("fixed.nullExec", @out.Catch(() => @fixed.Execute(null!)));
            @out.Line("fixed.nullSub", @out.Catch(() => @fixed.Submit((Action)null!)));
            @fixed.Shutdown();
            @out.Line("fixed.afterShut", @out.Catch(() => @fixed.Submit(() => 1)));
            @out.Line("fixed.await", @fixed.AwaitTermination(5, TimeUnit.SECONDS));
        }
        catch (Exception t)
        {
            @out.Line("fixed.unexpected", CheckOut.TagException(t));
        }

        ExecutorService cached = Executors.NewCachedThreadPool(tf);
        try
        {
            var both = new CountDownLatch(2);
            IFuture<bool> c1 = cached.Submit(() => { both.CountDown(); return both.Await(5, TimeUnit.SECONDS); });
            IFuture<bool> c2 = cached.Submit(() => { both.CountDown(); return both.Await(5, TimeUnit.SECONDS); });
            @out.Line("cached.parallel", c1.Get() && c2.Get());
            cached.Shutdown();
            @out.Line("cached.await", cached.AwaitTermination(5, TimeUnit.SECONDS));
        }
        catch (Exception t)
        {
            @out.Line("cached.unexpected", CheckOut.TagException(t));
        }

        ExecutorService single = Executors.NewFixedThreadPool(1, tf)!;
        try
        {
            var started = new CountDownLatch(1);
            var gate = new CountDownLatch(1);
            single.Execute(() =>
            {
                started.CountDown();
                try { gate.Await(5, TimeUnit.SECONDS); } catch (ThreadInterruptedException) { }
            });
            started.Await(5, TimeUnit.SECONDS);
            single.Execute(() => { });
            single.Execute(() => { });
            IList<Runnable> drained = single.ShutdownNow();
            @out.Line("shutNow.drained", drained.Count);
            @out.Line("shutNow.await", single.AwaitTermination(5, TimeUnit.SECONDS));
        }
        catch (Exception t)
        {
            @out.Line("shutNow.unexpected", CheckOut.TagException(t));
        }

        ExecutorService busy = Executors.NewFixedThreadPool(1, tf)!;
        try
        {
            var started = new CountDownLatch(1);
            var release = new CountDownLatch(1);
            busy.Execute(() =>
            {
                started.CountDown();
                try { release.Await(5, TimeUnit.SECONDS); } catch (ThreadInterruptedException) { }
            });
            started.Await(5, TimeUnit.SECONDS);
            busy.Shutdown();
            @out.Line("busy.await0", busy.AwaitTermination(0, TimeUnit.MILLISECONDS));
            release.CountDown();
            @out.Line("busy.awaitDone", busy.AwaitTermination(5, TimeUnit.SECONDS));
        }
        catch (Exception t)
        {
            @out.Line("busy.unexpected", CheckOut.TagException(t));
        }

        @out.Line("sched.badCore", @out.Catch(() => new ScheduledThreadPoolExecutor(-1, tf)));
        @out.Line("sched.nullFactory", @out.Catch(() => new ScheduledThreadPoolExecutor(1, null!)));
        var sched = new ScheduledThreadPoolExecutor(1, tf);
        try
        {
            @out.Line("sched.badDelay", @out.Catch(() => sched.ScheduleWithFixedDelay(() => { }, 0, 0, TimeUnit.MILLISECONDS)));
            @out.Line("sched.nullCmd", @out.Catch(() => sched.ScheduleWithFixedDelay(null!, 0, 10, TimeUnit.MILLISECONDS)));
            @out.Line("sched.nullUnit", @out.Catch(() => sched.ScheduleWithFixedDelay(() => { }, 0, 10, null!)));
            var ticks = new CountDownLatch(2);
            sched.ScheduleWithFixedDelay(() => ticks.CountDown(), 0, 5, TimeUnit.MILLISECONDS);
            @out.Line("sched.ran2", ticks.Await(5, TimeUnit.SECONDS));
        }
        catch (Exception t)
        {
            @out.Line("sched.unexpected", CheckOut.TagException(t));
        }
        finally
        {
            sched.Shutdown();
        }
        @out.Line("sched.afterShut", @out.Catch(() => sched.ScheduleWithFixedDelay(() => { }, 0, 10, TimeUnit.MILLISECONDS)));
        @out.Count(18);

        @out.EndSection("ExecutorsFutures");
    }

    private static void CheckSyncPrimitives(CheckOut @out)
    {
        @out.Section("SyncPrimitives");

        @out.Line("latch.neg", @out.Catch(() => new CountDownLatch(-1)));
        var l0 = new CountDownLatch(0);
        @out.Line("latch.zero", l0.GetCount() + ":" + @out.CatchVal(() => l0.Await(0, TimeUnit.MILLISECONDS), b => b ? "true" : "false"));
        var l1 = new CountDownLatch(1);
        @out.Line("latch.await0", @out.CatchVal(() => l1.Await(0, TimeUnit.MILLISECONDS), b => b ? "true" : "false"));
        @out.Line("latch.awaitNeg", @out.CatchVal(() => l1.Await(-5, TimeUnit.MILLISECONDS), b => b ? "true" : "false"));
        @out.Line("latch.nullUnit", @out.Catch(() => l1.Await(1, null!)));
        l1.CountDown();
        l1.CountDown();
        @out.Line("latch.floor0", l1.GetCount());
        var lw = new CountDownLatch(1);
        var lwt = new Thread(() => lw.CountDown());
        lwt.Start();
        @out.Line("latch.wake", @out.CatchVal(() => lw.Await(5000, TimeUnit.MILLISECONDS), b => b ? "true" : "false"));
        lwt.Join();

        var sPos = new Semaphore(2);
        @out.Line("sem.pos", sPos.AvailablePermits() + ":" + sPos.TryAcquire().ToString().ToLowerInvariant() + ":" + sPos.AvailablePermits());
        @out.Line("sem.try0", @out.CatchVal(() => sPos.TryAcquire(0, TimeUnit.MILLISECONDS), b => b ? "true" : "false"));
        @out.Line("sem.tryNeg", @out.CatchVal(() => sPos.TryAcquire(-5, TimeUnit.MILLISECONDS), b => b ? "true" : "false"));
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
        @out.Line("sem.maxTimeout", @out.CatchVal(() => sBig.TryAcquire(long.MaxValue, TimeUnit.SECONDS), b => b ? "true" : "false"));
        sRel.Join();
        @out.Line("sem.drainPos", sBig.DrainPermits() + ":" + sBig.AvailablePermits());
        var sNeg = new Semaphore(-2);
        @out.Line("sem.drainNeg", sNeg.AvailablePermits() + ":" + sNeg.DrainPermits() + ":" + sNeg.AvailablePermits());

        var rw = new ReentrantReadWriteLock();
        ReentrantReadWriteLock.ReadLock rl = rw.GetReadLock();
        ReentrantReadWriteLock.WriteLock wl = rw.GetWriteLock();
        @out.Line("rw.unlockReadUnheld", @out.Catch(() => rl.Unlock()));
        @out.Line("rw.unlockWriteUnheld", @out.Catch(() => wl.Unlock()));

        rl.Lock();
        rl.Lock();
        @out.Line("rw.readReent", rl.IsHeldByCurrentThread());
        rl.Unlock();
        rl.Unlock();

        wl.Lock();
        wl.Lock();
        rl.Lock();
        wl.Unlock();
        @out.Line("rw.downgradeMid", $"{wl.IsHeldByCurrentThread()}:{rl.IsHeldByCurrentThread()}".ToLowerInvariant());
        wl.Unlock();
        @out.Line("rw.downgradeAfterW", $"{wl.IsHeldByCurrentThread()}:{rl.IsHeldByCurrentThread()}".ToLowerInvariant());
        rl.Unlock();
        @out.Line("rw.downgradeDone", $"{wl.IsHeldByCurrentThread()}:{rl.IsHeldByCurrentThread()}".ToLowerInvariant());

        var twoReaders = new CountDownLatch(2);
        bool[] readersOk = [false, false];
        var r1 = new Thread(() =>
        {
            rl.Lock();
            try
            {
                twoReaders.CountDown();
                readersOk[0] = twoReaders.Await(5, TimeUnit.SECONDS);
            }
            finally { rl.Unlock(); }
        });
        var r2 = new Thread(() =>
        {
            rl.Lock();
            try
            {
                twoReaders.CountDown();
                readersOk[1] = twoReaders.Await(5, TimeUnit.SECONDS);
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
        waiting.Await(5, TimeUnit.SECONDS);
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
        @out.Line("th.name", named.GetName());
        named.SetName("renamed");
        named.SetDaemon(true);
        @out.Line("th.renamed", named.GetName() + ":true");
        var defName = new ThreadWrapper(() => { });
        @out.Line("th.defNameNonEmpty", !string.IsNullOrEmpty(defName.GetName()));
        @out.Line("th.joinNeg", @out.Catch(() => named.Join(-1)));
        @out.Line("th.sleepNeg", @out.Catch(() => named.Sleep(-1)));
        @out.Line("th.sleepOk", @out.Catch(() => named.Sleep(1)));

        var ran = new AtomicBoolean(false);
        var worker = new ThreadWrapper(() => ran.Set(true));
        worker.Start();
        worker.Join();
        @out.Line("th.startJoin", ran.Get().ToString().ToLowerInvariant() + ":" + worker.IsAlive().ToString().ToLowerInvariant());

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
        @out.Line("adder", $"{adder.Sum()}:{adder.IntValue()}:{adder}");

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
        var cfDone = new CompletableFuture<int>(7);
        @out.Line("cf.doneStr", cfDone.ToString()[(cfDone.ToString().IndexOf('['))..]);
        var cfInc = new CompletableFuture<int>();
        @out.Line("cf.incStr", cfInc.ToString()[(cfInc.ToString().IndexOf('['))..]);
        @out.Count(19);

        @out.EndSection("ThreadsAndAtomics");
    }
}
