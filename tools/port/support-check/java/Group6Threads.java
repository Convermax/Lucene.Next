import java.util.concurrent.CountDownLatch;
import java.util.concurrent.Executors;
import java.util.concurrent.ScheduledThreadPoolExecutor;
import java.util.concurrent.Semaphore;
import java.util.concurrent.ThreadFactory;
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
        checkScheduledExecutor(out);
        checkSyncPrimitives(out);
        checkThreadsAndAtomics(out);
    }

    private static void checkScheduledExecutor(CheckOut out) {
        out.section("ScheduledExecutor");
        ThreadFactory tf = Executors.defaultThreadFactory();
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
        out.count(6);

        out.endSection("ScheduledExecutor");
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
        out.count(19);

        out.endSection("ThreadsAndAtomics");
    }
}
