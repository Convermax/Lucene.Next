import java.util.List;
import java.util.concurrent.CompletableFuture;
import java.util.concurrent.CountDownLatch;
import java.util.concurrent.ExecutionException;
import java.util.concurrent.ExecutorService;
import java.util.concurrent.Executors;
import java.util.concurrent.Future;
import java.util.concurrent.FutureTask;
import java.util.concurrent.LinkedBlockingQueue;
import java.util.concurrent.ScheduledThreadPoolExecutor;
import java.util.concurrent.Semaphore;
import java.util.concurrent.SynchronousQueue;
import java.util.concurrent.ThreadFactory;
import java.util.concurrent.ThreadPoolExecutor;
import java.util.concurrent.TimeUnit;
import java.util.concurrent.atomic.AtomicBoolean;
import java.util.concurrent.atomic.AtomicInteger;
import java.util.concurrent.atomic.AtomicLong;
import java.util.concurrent.atomic.AtomicReference;
import java.util.concurrent.atomic.LongAccumulator;
import java.util.concurrent.atomic.LongAdder;
import java.util.concurrent.locks.Condition;
import java.util.concurrent.locks.ReentrantLock;
import java.util.concurrent.locks.ReentrantReadWriteLock;

final class Group6Threads {
    static void run(CheckOut out) {
        checkCompletableFuture(out);
        checkExecutorsFutures(out);
        checkSyncPrimitives(out);
        checkThreadsAndAtomics(out);
    }

    private static String causeTag(Throwable t) {
        Throwable c = t.getCause();
        return CheckOut.tagException(t) + ":" + (c == null ? "none" : CheckOut.tagException(c));
    }

    private static void checkCompletableFuture(CheckOut out) {
        out.section("CompletableFutureSection");

        CompletableFuture<Integer> cf = new CompletableFuture<>();
        out.line("cf.initDone", cf.isDone());
        out.line("cf.initEx", cf.isCompletedExceptionally());
        out.line("cf.getNowInit", cf.getNow(99));
        out.line("cf.complete1", cf.complete(7));
        out.line("cf.complete2", cf.complete(8));
        out.line("cf.done", cf.isDone());
        out.line("cf.get", out.catchVal(cf::get, v -> Integer.toString(v)));
        out.line("cf.getTimeoutNeg", out.catchVal(() -> cf.get(-1, TimeUnit.MILLISECONDS), v -> Integer.toString(v)));
        out.line("cf.getNowDone", cf.getNow(99));
        out.line("cf.cancelAfterDone", cf.cancel(false));

        CompletableFuture<Integer> cfPending = new CompletableFuture<>();
        out.line("cf.getTimeout", out.catchEx(() -> cfPending.get(0L, TimeUnit.MILLISECONDS)));
        out.line("cf.getTimeoutNullUnit", out.catchEx(() -> cf.get(1L, null)));
        out.line("cf.getTimeoutIntNullUnit", out.catchEx(() -> cf.get(1, null)));

        CompletableFuture<Integer> cfFail = new CompletableFuture<>();
        out.line("cf.compEx1", cfFail.completeExceptionally(new IllegalArgumentException("bad")));
        out.line("cf.compEx2", cfFail.completeExceptionally(new IllegalStateException("ignored")));
        out.line("cf.failDone", cfFail.isDone());
        out.line("cf.failEx", cfFail.isCompletedExceptionally());
        String failGet;
        try { cfFail.get(); failGet = "OK"; } catch (Throwable t) { failGet = causeTag(t); }
        out.line("cf.failGet", failGet);
        String failGetNow;
        try { cfFail.getNow(99); failGetNow = "OK"; } catch (Throwable t) { failGetNow = causeTag(t); }
        out.line("cf.failGetNow", failGetNow);

        CompletableFuture<Integer> cfCanc = new CompletableFuture<>();
        out.line("cf.cancel1", cfCanc.cancel(false));
        out.line("cf.cancel2", cfCanc.cancel(false));
        out.line("cf.cancDone", cfCanc.isDone());
        out.line("cf.cancEx", cfCanc.isCompletedExceptionally());
        out.line("cf.cancGet", out.catchEx(cfCanc::get));
        out.line("cf.cancGetNow", out.catchEx(() -> cfCanc.getNow(99)));

        out.line("cf.allOfEmpty", CompletableFuture.allOf().isDone());
        CompletableFuture<Integer> a1 = new CompletableFuture<>();
        CompletableFuture<Integer> a2 = new CompletableFuture<>();
        CompletableFuture<Void> all = CompletableFuture.allOf(a1, a2);
        out.line("cf.allOfWait1", all.isDone());
        a1.complete(1);
        out.line("cf.allOfWait2", all.isDone());
        a2.complete(2);
        out.line("cf.allOfDone", out.catchEx(all::get));
        String allFail;
        try { CompletableFuture.allOf(a1, cfFail).get(); allFail = "OK"; } catch (Throwable t) { allFail = causeTag(t); }
        out.line("cf.allOfFail", allFail);
        String allCanc;
        try { CompletableFuture.allOf(a1, cfCanc).get(); allCanc = "OK"; } catch (Throwable t) { allCanc = causeTag(t); }
        out.line("cf.allOfCanc", allCanc);
        out.line("cf.allOfNullArr", out.catchEx(() -> CompletableFuture.allOf((CompletableFuture<?>[])null)));
        out.line("cf.allOfNullElem", out.catchEx(() -> CompletableFuture.allOf(a1, null)));

        java.util.concurrent.Executor inline = Runnable::run;
        CompletableFuture<Integer> saOk = CompletableFuture.supplyAsync(() -> 42, inline);
        out.line("cf.supplyOk", out.catchVal(saOk::get, v -> Integer.toString(v)));
        CompletableFuture<Integer> saFail = CompletableFuture.supplyAsync(() -> { throw new IllegalArgumentException("boom"); }, inline);
        String saFailTag;
        try { saFail.get(); saFailTag = "OK"; } catch (Throwable t) { saFailTag = causeTag(t); }
        out.line("cf.supplyFail", saFailTag);
        out.line("cf.supplyNullFn", out.catchEx(() -> CompletableFuture.supplyAsync(null, inline)));
        out.line("cf.supplyNullEx", out.catchEx(() -> CompletableFuture.supplyAsync(() -> 1, null)));

        CompletableFuture<Void> doneNull = CompletableFuture.completedFuture(null);
        out.line("cf.completedNull", doneNull.isDone() + ":" + out.catchVal(doneNull::get, v -> v == null ? "null" : v.toString()));
        out.count(23);

        out.endSection("CompletableFutureSection");
    }

    private static void checkExecutorsFutures(CheckOut out) {
        out.section("ExecutorsFutures");

        int[] ftRuns = { 0 };
        FutureTask<String> ft = new FutureTask<>(() -> { ftRuns[0]++; return "val"; });
        out.line("ft.initDone", ft.isDone());
        out.line("ft.timeout", out.catchEx(() -> ft.get(0, TimeUnit.MILLISECONDS)));
        ft.run();
        ft.run();
        out.line("ft.runOnce", ftRuns[0] + ":" + out.catchVal(ft::get, s -> s));
        out.line("ft.nullUnit", out.catchEx(() -> ft.get(1, null)));

        FutureTask<Integer> ftVal = new FutureTask<>(() -> {}, 42);
        ftVal.run();
        out.line("ft.runnableVal", out.catchVal(ftVal::get, v -> Integer.toString(v)));

        FutureTask<String> ftErr = new FutureTask<>(() -> { throw new IllegalArgumentException("e"); });
        ftErr.run();
        String ftErrTag;
        try { ftErr.get(); ftErrTag = "OK"; } catch (Throwable t) { ftErrTag = causeTag(t); }
        out.line("ft.err", ftErrTag);

        FutureTask<String> ftCanc = new FutureTask<>(() -> "no");
        out.line("ft.canc1", ftCanc.cancel(false));
        out.line("ft.canc2", ftCanc.cancel(false));
        out.line("ft.cancGet", out.catchEx(ftCanc::get));
        out.line("ft.nullCall", out.catchEx(() -> new FutureTask<String>(null)));
        out.line("ft.nullRun", out.catchEx(() -> new FutureTask<Integer>(null, 1)));

        ThreadFactory tf = Executors.defaultThreadFactory();
        out.line("tpe.badZero", out.catchEx(() -> Executors.newFixedThreadPool(0, tf)));
        out.line("tpe.badNeg", out.catchEx(() -> Executors.newFixedThreadPool(-1, tf)));
        out.line("tpe.badCoreMax", out.catchEx(() -> new ThreadPoolExecutor(3, 2, 0L, TimeUnit.MILLISECONDS, new LinkedBlockingQueue<>(), tf)));
        out.line("tpe.badKeep", out.catchEx(() -> new ThreadPoolExecutor(1, 2, -1L, TimeUnit.MILLISECONDS, new LinkedBlockingQueue<>(), tf)));
        out.line("tpe.nullUnit", out.catchEx(() -> new ThreadPoolExecutor(1, 2, 0L, null, new LinkedBlockingQueue<>(), tf)));
        out.line("tpe.nullQueue", out.catchEx(() -> new ThreadPoolExecutor(1, 2, 0L, TimeUnit.MILLISECONDS, (LinkedBlockingQueue<Runnable>)null, tf)));
        out.line("tpe.nullSyncQ", out.catchEx(() -> new ThreadPoolExecutor(0, 2, 1L, TimeUnit.SECONDS, (SynchronousQueue<Runnable>)null, tf)));
        out.line("tpe.nullFactory", out.catchEx(() -> new ThreadPoolExecutor(1, 2, 0L, TimeUnit.MILLISECONDS, new LinkedBlockingQueue<>(), (ThreadFactory)null)));

        // Fixed pool parallel execution
        ExecutorService fixed = Executors.newFixedThreadPool(2, tf);
        try {
            CountDownLatch both = new CountDownLatch(2);
            Future<Boolean> p1 = fixed.submit(() -> { both.countDown(); return both.await(5, TimeUnit.SECONDS); });
            Future<Boolean> p2 = fixed.submit(() -> { both.countDown(); return both.await(5, TimeUnit.SECONDS); });
            out.line("fixed.parallel", p1.get() && p2.get());
            Future<Integer> ok = fixed.submit(() -> 123);
            out.line("fixed.submitVal", ok.get());
            Future<?> voidF = fixed.submit(() -> {});
            voidF.get();
            out.line("fixed.submitAct", true);
            Future<Integer> errF = fixed.submit(() -> { throw new IllegalArgumentException("x"); });
            String errFTag;
            try { errF.get(); errFTag = "OK"; } catch (Throwable t) { errFTag = causeTag(t); }
            out.line("fixed.submitErr", errFTag);
            out.line("fixed.nullExec", out.catchEx(() -> fixed.execute(null)));
            out.line("fixed.nullSub", out.catchEx(() -> fixed.submit((Runnable)null)));
            fixed.shutdown();
            out.line("fixed.afterShut", out.catchEx(() -> fixed.submit(() -> 1)));
            out.line("fixed.await", fixed.awaitTermination(5, TimeUnit.SECONDS));
        } catch (Throwable t) {
            out.line("fixed.unexpected", CheckOut.tagException(t));
        }

        // Cached pool parallel execution
        ExecutorService cached = Executors.newCachedThreadPool(tf);
        try {
            CountDownLatch both = new CountDownLatch(2);
            Future<Boolean> c1 = cached.submit(() -> { both.countDown(); return both.await(5, TimeUnit.SECONDS); });
            Future<Boolean> c2 = cached.submit(() -> { both.countDown(); return both.await(5, TimeUnit.SECONDS); });
            out.line("cached.parallel", c1.get() && c2.get());
            cached.shutdown();
            out.line("cached.await", cached.awaitTermination(5, TimeUnit.SECONDS));
        } catch (Throwable t) {
            out.line("cached.unexpected", CheckOut.tagException(t));
        }

        // ShutdownNow drains queued tasks and awaitTermination(0) returns false while blocked
        ExecutorService single = Executors.newFixedThreadPool(1, tf);
        try {
            CountDownLatch started = new CountDownLatch(1);
            CountDownLatch gate = new CountDownLatch(1);
            single.execute(() -> {
                started.countDown();
                try { gate.await(5, TimeUnit.SECONDS); } catch (InterruptedException ignored) {}
            });
            started.await(5, TimeUnit.SECONDS);
            single.execute(() -> {});
            single.execute(() -> {});
            List<Runnable> drained = single.shutdownNow();
            out.line("shutNow.drained", drained.size());
            out.line("shutNow.await", single.awaitTermination(5, TimeUnit.SECONDS));
        } catch (Throwable t) {
            out.line("shutNow.unexpected", CheckOut.tagException(t));
        }

        // AwaitTermination(0) false while busy
        ExecutorService busy = Executors.newFixedThreadPool(1, tf);
        try {
            CountDownLatch started = new CountDownLatch(1);
            CountDownLatch release = new CountDownLatch(1);
            busy.execute(() -> {
                started.countDown();
                try { release.await(5, TimeUnit.SECONDS); } catch (InterruptedException ignored) {}
            });
            started.await(5, TimeUnit.SECONDS);
            busy.shutdown();
            out.line("busy.await0", busy.awaitTermination(0, TimeUnit.MILLISECONDS));
            release.countDown();
            out.line("busy.awaitDone", busy.awaitTermination(5, TimeUnit.SECONDS));
        } catch (Throwable t) {
            out.line("busy.unexpected", CheckOut.tagException(t));
        }

        // ScheduledThreadPoolExecutor
        out.line("sched.badCore", out.catchEx(() -> new ScheduledThreadPoolExecutor(-1, tf)));
        out.line("sched.nullFactory", out.catchEx(() -> new ScheduledThreadPoolExecutor(1, (ThreadFactory)null)));
        ScheduledThreadPoolExecutor sched = new ScheduledThreadPoolExecutor(1, tf);
        try {
            out.line("sched.badDelay", out.catchEx(() -> sched.scheduleWithFixedDelay(() -> {}, 0, 0, TimeUnit.MILLISECONDS)));
            out.line("sched.nullCmd", out.catchEx(() -> sched.scheduleWithFixedDelay(null, 0, 10, TimeUnit.MILLISECONDS)));
            out.line("sched.nullUnit", out.catchEx(() -> sched.scheduleWithFixedDelay(() -> {}, 0, 10, null)));
            CountDownLatch ticks = new CountDownLatch(2);
            sched.scheduleWithFixedDelay(ticks::countDown, 0, 5, TimeUnit.MILLISECONDS);
            out.line("sched.ran2", ticks.await(5, TimeUnit.SECONDS));
        } catch (Throwable t) {
            out.line("sched.unexpected", CheckOut.tagException(t));
        } finally {
            sched.shutdown();
        }
        out.line("sched.afterShut", out.catchEx(() -> sched.scheduleWithFixedDelay(() -> {}, 0, 10, TimeUnit.MILLISECONDS)));
        out.count(18);

        out.endSection("ExecutorsFutures");
    }

    private static void checkSyncPrimitives(CheckOut out) {
        out.section("SyncPrimitives");

        // CountDownLatch
        out.line("latch.neg", out.catchEx(() -> new CountDownLatch(-1)));
        CountDownLatch l0 = new CountDownLatch(0);
        out.line("latch.zero", l0.getCount() + ":" + out.catchVal(() -> l0.await(0, TimeUnit.MILLISECONDS), b -> Boolean.toString(b)));
        CountDownLatch l1 = new CountDownLatch(1);
        out.line("latch.await0", out.catchVal(() -> l1.await(0, TimeUnit.MILLISECONDS), b -> Boolean.toString(b)));
        out.line("latch.awaitNeg", out.catchVal(() -> l1.await(-5, TimeUnit.MILLISECONDS), b -> Boolean.toString(b)));
        out.line("latch.nullUnit", out.catchEx(() -> l1.await(1, null)));
        l1.countDown();
        l1.countDown();
        out.line("latch.floor0", l1.getCount());
        CountDownLatch lw = new CountDownLatch(1);
        Thread lwt = new Thread(lw::countDown);
        lwt.start();
        out.line("latch.wake", out.catchVal(() -> lw.await(5000, TimeUnit.MILLISECONDS), b -> Boolean.toString(b)));
        try { lwt.join(); } catch (InterruptedException ignored) {}

        // Semaphore
        Semaphore sPos = new Semaphore(2);
        out.line("sem.pos", sPos.availablePermits() + ":" + sPos.tryAcquire() + ":" + sPos.availablePermits());
        out.line("sem.try0", out.catchVal(() -> sPos.tryAcquire(0, TimeUnit.MILLISECONDS), b -> Boolean.toString(b)));
        out.line("sem.tryNeg", out.catchVal(() -> sPos.tryAcquire(-5, TimeUnit.MILLISECONDS), b -> Boolean.toString(b)));
        out.line("sem.tryEmpty", sPos.tryAcquire());
        out.line("sem.nullUnit", out.catchEx(() -> sPos.tryAcquire(1, null)));
        out.line("sem.negAcq", out.catchEx(() -> sPos.acquire(-1)));
        out.line("sem.negRel", out.catchEx(() -> sPos.release(-1)));
        Semaphore sBig = new Semaphore(0);
        Thread sRel = new Thread(() -> {
            try { Thread.sleep(20); } catch (InterruptedException ignored) {}
            sBig.release(2);
        });
        sRel.start();
        out.line("sem.maxTimeout", out.catchVal(() -> sBig.tryAcquire(Long.MAX_VALUE, TimeUnit.SECONDS), b -> Boolean.toString(b)));
        try { sRel.join(); } catch (InterruptedException ignored) {}
        out.line("sem.drainPos", sBig.drainPermits() + ":" + sBig.availablePermits());
        Semaphore sNeg = new Semaphore(-2);
        out.line("sem.drainNeg", sNeg.availablePermits() + ":" + sNeg.drainPermits() + ":" + sNeg.availablePermits());

        // ReentrantReadWriteLock
        ReentrantReadWriteLock rw = new ReentrantReadWriteLock();
        ReentrantReadWriteLock.ReadLock rl = rw.readLock();
        ReentrantReadWriteLock.WriteLock wl = rw.writeLock();
        out.line("rw.unlockReadUnheld", out.catchEx(rl::unlock));
        out.line("rw.unlockWriteUnheld", out.catchEx(wl::unlock));

        rl.lock();
        rl.lock();
        out.line("rw.readReent", rw.getReadHoldCount() > 0);
        rl.unlock();
        rl.unlock();

        wl.lock();
        wl.lock();
        rl.lock();
        wl.unlock();
        out.line("rw.downgradeMid", wl.isHeldByCurrentThread() + ":" + (rw.getReadHoldCount() > 0));
        wl.unlock();
        out.line("rw.downgradeAfterW", wl.isHeldByCurrentThread() + ":" + (rw.getReadHoldCount() > 0));
        rl.unlock();
        out.line("rw.downgradeDone", wl.isHeldByCurrentThread() + ":" + (rw.getReadHoldCount() > 0));

        CountDownLatch twoReaders = new CountDownLatch(2);
        boolean[] readersOk = { false, false };
        Thread r1 = new Thread(() -> {
            rl.lock();
            try {
                twoReaders.countDown();
                readersOk[0] = twoReaders.await(5, TimeUnit.SECONDS);
            } catch (InterruptedException ignored) {} finally { rl.unlock(); }
        });
        Thread r2 = new Thread(() -> {
            rl.lock();
            try {
                twoReaders.countDown();
                readersOk[1] = twoReaders.await(5, TimeUnit.SECONDS);
            } catch (InterruptedException ignored) {} finally { rl.unlock(); }
        });
        r1.start();
        r2.start();
        try { r1.join(); r2.join(); } catch (InterruptedException ignored) {}
        out.line("rw.concurrentReaders", readersOk[0] && readersOk[1]);

        // Lock + Condition
        ReentrantLock lk = new ReentrantLock();
        Condition cond = lk.newCondition();
        out.line("cond.awaitUnheld", out.catchEx(() -> cond.awaitNanos(10)));
        out.line("cond.signalUnheld", out.catchEx(cond::signalAll));
        lk.lock();
        try {
            long r0 = cond.awaitNanos(0);
            long rn = cond.awaitNanos(-100);
            long rto = cond.awaitNanos(50_000_000L);
            out.line("cond.zeroNegTo", (r0 <= 0) + ":" + (rn <= 0) + ":" + (rto <= 0) + ":" + lk.isHeldByCurrentThread());
        } catch (InterruptedException e) {
            out.line("cond.zeroNegTo", "IE");
        } finally {
            lk.unlock();
        }

        boolean[] flag = { false };
        CountDownLatch waiting = new CountDownLatch(1);
        Thread waiter = new Thread(() -> {
            lk.lock();
            try {
                waiting.countDown();
                long rem = cond.awaitNanos(2_000_000_000L);
                out.line("cond.signaled", flag[0] + ":" + (rem > 0) + ":" + lk.isHeldByCurrentThread());
            } catch (InterruptedException e) {
                out.line("cond.signaled", "IE");
            } finally {
                lk.unlock();
            }
        });
        waiter.start();
        try {
            waiting.await(5, TimeUnit.SECONDS);
            lk.lock();
            try {
                flag[0] = true;
                cond.signalAll();
            } finally {
                lk.unlock();
            }
            waiter.join();
        } catch (InterruptedException e) {
            out.line("cond.signaler", "IE");
        }
        out.count(13);

        out.endSection("SyncPrimitives");
    }

    private static void checkThreadsAndAtomics(CheckOut out) {
        out.section("ThreadsAndAtomics");

        Thread named = new Thread(() -> {}, "custom");
        out.line("th.name", named.getName());
        named.setName("renamed");
        named.setDaemon(true);
        out.line("th.renamed", named.getName() + ":" + named.isDaemon());
        Thread defName = new Thread(() -> {});
        out.line("th.defNameNonEmpty", defName.getName() != null && !defName.getName().isEmpty());
        out.line("th.joinNeg", out.catchEx(() -> named.join(-1)));
        out.line("th.sleepNeg", out.catchEx(() -> Thread.sleep(-1)));
        out.line("th.sleepOk", out.catchEx(() -> Thread.sleep(1)));

        AtomicBoolean ran = new AtomicBoolean(false);
        Thread worker = new Thread(() -> ran.set(true));
        worker.start();
        try { worker.join(); } catch (InterruptedException ignored) {}
        out.line("th.startJoin", ran.get() + ":" + worker.isAlive());

        AtomicReference<String> uncaught = new AtomicReference<>();
        Thread throwing = new Thread(() -> { throw new IllegalStateException("uex"); });
        throwing.setUncaughtExceptionHandler((t, ex) -> uncaught.set(CheckOut.tagException(ex)));
        throwing.start();
        out.line("th.joinUncaught", out.catchEx(throwing::join) + ":" + uncaught.get());

        AtomicBoolean intrRes = new AtomicBoolean();
        AtomicBoolean intrClear = new AtomicBoolean();
        Thread intrTh = new Thread(() -> {
            Thread.currentThread().interrupt();
            intrRes.set(Thread.interrupted());
            intrClear.set(Thread.interrupted());
        });
        intrTh.start();
        try { intrTh.join(); } catch (InterruptedException ignored) {}
        out.line("th.interrupted", intrRes.get() + ":" + intrClear.get());

        out.line("th.eqNull", (null == null) + ":" + (null == named) + ":" + (named == null));

        // Atomics
        AtomicInteger ai = new AtomicInteger(10);
        out.line("ai", ai.get() + ":" + ai.incrementAndGet() + ":" + ai.decrementAndGet() + ":"
                + ai.addAndGet(5) + ":" + ai.getAndIncrement() + ":" + ai.getAndDecrement() + ":"
                + ai.getAndAdd(-5) + ":" + ai.compareAndSet(10, 20) + ":" + ai.compareAndSet(10, 30) + ":"
                + ai.accumulateAndGet(3, Integer::sum) + ":" + ai);

        AtomicLong al = new AtomicLong(100L);
        out.line("al", al.get() + ":" + al.incrementAndGet() + ":" + al.decrementAndGet() + ":"
                + al.addAndGet(10L) + ":" + al.getAndIncrement() + ":" + al.getAndAdd(-10L) + ":"
                + al.compareAndSet(101L, 50L) + ":" + al.accumulateAndGet(5L, Long::sum) + ":"
                + al.updateAndGet(x -> x * 2) + ":" + al);

        AtomicBoolean ab = new AtomicBoolean(false);
        out.line("ab", ab.get() + ":" + ab.getAndSet(true) + ":" + ab.compareAndSet(true, false) + ":" + ab);

        AtomicReference<String> ar = new AtomicReference<>(null);
        out.line("ar", ar.toString() + ":" + ar.getAndSet("a") + ":" + ar.compareAndSet("a", "b") + ":"
                + ar.getAndUpdate(s -> s + "!") + ":" + ar);

        LongAdder adder = new LongAdder();
        adder.increment();
        adder.add(41L);
        out.line("adder", adder.sum() + ":" + adder.intValue() + ":" + adder);

        out.line("lacc.nullCtor", out.catchEx(() -> new LongAccumulator(null, 0)));
        LongAccumulator acc = new LongAccumulator(Math::max, 5L);
        acc.accumulate(3L);
        acc.accumulate(9L);
        out.line("lacc", acc.get() + ":" + acc);
        Thread tw = new Thread(() -> {}, "fmt-worker");
        String twStr = tw.toString();
        out.line("tw.strFmt", twStr.startsWith("Thread[#") && twStr.contains(",fmt-worker,5,"));
        out.line("thr.strFmt", twStr.startsWith("Thread[#") && twStr.contains(",fmt-worker,5,"));
        CountDownLatch cdl = new CountDownLatch(3);
        String cdlStr = cdl.toString();
        out.line("cdl.str", cdlStr.substring(cdlStr.indexOf('[')));
        Semaphore sem = new Semaphore(2);
        String semStr = sem.toString();
        out.line("sem.str", semStr.substring(semStr.indexOf('[')));
        CompletableFuture<Integer> cfDone = CompletableFuture.completedFuture(7);
        String cfDoneStr = cfDone.toString();
        out.line("cf.doneStr", cfDoneStr.substring(cfDoneStr.indexOf('[')));
        CompletableFuture<Integer> cfInc = new CompletableFuture<>();
        String cfIncStr = cfInc.toString();
        out.line("cf.incStr", cfIncStr.substring(cfIncStr.indexOf('[')));
        out.count(19);

        out.endSection("ThreadsAndAtomics");
    }
}
