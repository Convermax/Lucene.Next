using Lucene.Tests.Util;
using Lucene.Util;
using J2N;
using J2N.IO;
using J2N.Collections;
using J2N.Numerics;
using J2N.Text;
using J2N.Threading.Atomic;
using J2N.Threading;
using System;
using System.Collections.Generic;
using System.Numerics;
using System.Net;
using System.Collections.ObjectModel;
using System.Collections.Concurrent;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Diagnostics;
using Xunit;
using Xunit.Abstractions;

namespace Lucene.Index;
public class TestDocumentsWriterStallControl : LuceneTestCase
{
    public virtual void TestSimpleStall()
    {
        DocumentsWriterStallControl ctrl = new DocumentsWriterStallControl();
        ctrl.UpdateStalled(false);
        ThreadWrapper[] waitThreads = WaitThreads(AtLeast(1), ctrl);
        Start(waitThreads);
        AssertFalse(ctrl.HasBlocked());
        AssertFalse(ctrl.AnyStalledThreads());
        Join(waitThreads);
        // now stall threads and wake them up again
        ctrl.UpdateStalled(true);
        waitThreads = WaitThreads(AtLeast(1), ctrl);
        Start(waitThreads);
        //AwaitState(ThreadState.TIMED_WAITING, waitThreads);
        AwaitState(System.Threading.ThreadState.WaitSleepJoin, waitThreads);
        AssertTrue(ctrl.HasBlocked());
        AssertTrue(ctrl.AnyStalledThreads());
        ctrl.UpdateStalled(false);
        AssertFalse(ctrl.AnyStalledThreads());
        Join(waitThreads);
    }

    [SuppressForbidden(reason: "Thread sleep")]
    public virtual void TestRandom()
    {
        DocumentsWriterStallControl ctrl = new DocumentsWriterStallControl();
        ctrl.UpdateStalled(false);
        ThreadWrapper[] stallThreads = new ThreadWrapper[AtLeast(3)];
        for (int i = 0; i < stallThreads.Length; i++)
        {
            int stallProbability = 1 + Random().NextInt(10);
            stallThreads[i] = new AnonymousThreadWrapper(ctrl, stallProbability);
        }

        Start(stallThreads);
        /*
         * use a 100 maximum iterations check to make sure we not hang forever. join will fail in
         * that case
         */
        int iterations = 0;
        while (++iterations < 100 && !Terminated(stallThreads))
        {
            ctrl.UpdateStalled(false);
            if (Random().NextBoolean())
            {
                Thread.Yield();
            }
            else
            {
                Thread.Sleep(1);
            }
        }

        Join(stallThreads);
    }

    private sealed class AnonymousThreadWrapper : ThreadWrapper
    {
        public override void Run()
        {
            int iters = AtLeast(100);
            for (int j = 0; j < iters; j++)
            {
                ctrl.UpdateStalled(Random().NextInt(stallProbability) == 0);
                if (Random().NextInt(5) == 0)
                {
                    // thread 0 only updates
                    ctrl.WaitIfStalled();
                }
            }
        }

        private readonly DocumentsWriterStallControl ctrl;
        private readonly int stallProbability;
        public AnonymousThreadWrapper(DocumentsWriterStallControl ctrl, int stallProbability)
        {
            this.ctrl = ctrl;
            this.stallProbability = stallProbability;
        }
    }

    public virtual void TestAcquireReleaseRace()
    {
        DocumentsWriterStallControl ctrl = new DocumentsWriterStallControl();
        ctrl.UpdateStalled(false);
        AtomicBoolean stop = new AtomicBoolean(false);
        AtomicBoolean checkPoint = new AtomicBoolean(true);
        int numStallers = AtLeast(1);
        int numReleasers = AtLeast(1);
        int numWaiters = AtLeast(1);
        Synchronizer sync = new Synchronizer(numStallers + numReleasers, numStallers + numReleasers + numWaiters);
        ThreadWrapper[] threads = new ThreadWrapper[numReleasers + numStallers + numWaiters];
        IList<Exception> exceptions = Collections.SynchronizedList(new List<Exception>());
        for (int i = 0; i < numReleasers; i++)
        {
            threads[i] = new Updater(stop, checkPoint, ctrl, sync, true, exceptions);
        }

        for (int i = numReleasers; i < numReleasers + numStallers; i++)
        {
            threads[i] = new Updater(stop, checkPoint, ctrl, sync, false, exceptions);
        }

        for (int i = numReleasers + numStallers; i < numReleasers + numStallers + numWaiters; i++)
        {
            threads[i] = new Waiter(stop, checkPoint, ctrl, sync, exceptions);
        }

        Start(threads);
        int iters = TEST_NIGHTLY ? AtLeast(10000) : AtLeast(1000);
        float checkPointProbability = TEST_NIGHTLY ? 0.5F : 0.1F;
        for (int i = 0; i < iters; i++)
        {
            if (checkPoint.Get())
            {
                AssertTrue("timed out waiting for update threads - deadlock?", sync.updateJoin.Await(10, TimeUnit.SECONDS));
                if (!exceptions.IsEmpty())
                {
                    foreach (Exception throwable in exceptions)
                    {
                        throwable.PrintStackTrace();
                    }

                    Fail("got exceptions in threads");
                }

                if (ctrl.HasBlocked() && ctrl.IsHealthy())
                {
                    AssertState(numReleasers, numStallers, numWaiters, threads, ctrl);
                }

                checkPoint.Set(false);
                sync.waiter.CountDown();
                sync.leftCheckpoint.Await();
            }

            AssertFalse(checkPoint.Get());
            AssertEquals(0, sync.waiter.GetCount());
            if (checkPointProbability >= Random().NextFloat())
            {
                sync.Reset(numStallers + numReleasers, numStallers + numReleasers + numWaiters);
                checkPoint.Set(true);
            }
        }

        if (!checkPoint.Get())
        {
            sync.Reset(numStallers + numReleasers, numStallers + numReleasers + numWaiters);
            checkPoint.Set(true);
        }

        AssertTrue(sync.updateJoin.Await(10, TimeUnit.SECONDS));
        AssertState(numReleasers, numStallers, numWaiters, threads, ctrl);
        checkPoint.Set(false);
        stop.Set(true);
        sync.waiter.CountDown();
        sync.leftCheckpoint.Await();
        for (int i = 0; i < threads.Length; i++)
        {
            ctrl.UpdateStalled(false);
            threads[i].Join(2000);
            if (threads[i].IsAlive() && threads[i] is Waiter)
            {
                if (threads[i].GetState() == System.Threading.ThreadState.WaitSleepJoin)// ThreadState.WAITING)
                {
                    Fail("waiter is not released - anyThreadsStalled: " + ctrl.AnyStalledThreads());
                }
            }
        }
    }

    [SuppressForbidden(reason: "Thread sleep")]
    private void AssertState(int numReleasers, int numStallers, int numWaiters, ThreadWrapper[] threads, DocumentsWriterStallControl ctrl)
    {
        int millisToSleep = 100;
        while (ctrl.HasBlocked() && ctrl.IsHealthy())
        {
            for (int n = numReleasers + numStallers; n < numReleasers + numStallers + numWaiters; n++)
            {
                if (ctrl.IsThreadQueued(threads[n]))
                {
                    if (millisToSleep < 60000)
                    {
                        Thread.Sleep(millisToSleep);
                        millisToSleep *= 2;
                        break;
                    }
                    else
                    {
                        Fail("control claims no stalled threads but waiter seems to be blocked ");
                    }
                }
            }
        }
    }

    public class Waiter : ThreadWrapper
    {
        private Synchronizer sync;
        private DocumentsWriterStallControl ctrl;
        private AtomicBoolean checkPoint;
        private AtomicBoolean stop;
        private IList<Exception> exceptions;
        public Waiter(AtomicBoolean stop, AtomicBoolean checkPoint, DocumentsWriterStallControl ctrl, Synchronizer sync, IList<Exception> exceptions) : base("waiter")
        {
            this.stop = stop;
            this.checkPoint = checkPoint;
            this.ctrl = ctrl;
            this.sync = sync;
            this.exceptions = exceptions;
        }

        public override void Run()
        {
            try
            {
                while (!stop.Get())
                {
                    ctrl.WaitIfStalled();
                    if (checkPoint.Get())
                    {
                        try
                        {
                            AssertTrue(sync.Await());
                        }
                        catch (System.Threading.ThreadInterruptedException e)
                        {
                            DummySystem.@out.Println("[Waiter] got interrupted - wait count: " + sync.waiter.GetCount());
                            throw new Util.ThreadInterruptedException(e);
                        }
                    }
                }
            }
            catch (Exception e)
            {
                e.PrintStackTrace();
                exceptions.Add(e);
            }
        }
    }

    public class Updater : ThreadWrapper
    {
        private Synchronizer sync;
        private DocumentsWriterStallControl ctrl;
        private AtomicBoolean checkPoint;
        private AtomicBoolean stop;
        private bool release;
        private IList<Exception> exceptions;
        public Updater(AtomicBoolean stop, AtomicBoolean checkPoint, DocumentsWriterStallControl ctrl, Synchronizer sync, bool release, IList<Exception> exceptions) : base("updater")
        {
            this.stop = stop;
            this.checkPoint = checkPoint;
            this.ctrl = ctrl;
            this.sync = sync;
            this.release = release;
            this.exceptions = exceptions;
        }

        public override void Run()
        {
            try
            {
                while (!stop.Get())
                {
                    int internalIters = release && Random().NextBoolean() ? AtLeast(5) : 1;
                    for (int i = 0; i < internalIters; i++)
                    {
                        ctrl.UpdateStalled(Random().NextBoolean());
                    }

                    if (checkPoint.Get())
                    {
                        sync.updateJoin.CountDown();
                        try
                        {
                            AssertTrue(sync.Await());
                        }
                        catch (System.Threading.ThreadInterruptedException e)
                        {
                            DummySystem.@out.Println("[Updater] got interrupted - wait count: " + sync.waiter.GetCount());
                            throw new Util.ThreadInterruptedException(e);
                        }

                        sync.leftCheckpoint.CountDown();
                    }

                    if (Random().NextBoolean())
                    {
                        Thread.Yield();
                    }
                }
            }
            catch (Exception e)
            {
                e.PrintStackTrace();
                exceptions.Add(e);
            }

            sync.updateJoin.CountDown();
        }
    }

    public static bool Terminated(ThreadWrapper[] threads)
    {
        foreach (ThreadWrapper thread in threads)
        {
            //if (ThreadState.TERMINATED != thread.GetState())
            if (System.Threading.ThreadState.Stopped != thread.GetState())
                return false;
        }

        return true;
    }

    [SuppressForbidden(reason: "Thread sleep")]
    public static void Start(ThreadWrapper[] tostart)
    {
        foreach (ThreadWrapper thread in tostart)
        {
            thread.Start();
        }

        // let them start
        Thread.Sleep(1);
    }

    public static void Join(ThreadWrapper[] toJoin)
    {
        foreach (ThreadWrapper thread in toJoin)
        {
            thread.Join();
        }
    }

    public static ThreadWrapper[] WaitThreads(int num, DocumentsWriterStallControl ctrl)
    {
        ThreadWrapper[] array = new ThreadWrapper[num];
        for (int i = 0; i < array.Length; i++)
        {
            array[i] = new AnonymousThreadWrapper1(ctrl);
        }

        return array;
    }

    private sealed class AnonymousThreadWrapper1 : ThreadWrapper
    {
        public override void Run()
        {
            ctrl.WaitIfStalled();
        }

        private readonly DocumentsWriterStallControl ctrl;
        public AnonymousThreadWrapper1(DocumentsWriterStallControl ctrl)
        {
            this.ctrl = ctrl;
        }
    }

    /// <summary>
    /// Waits for all incoming threads to be in wait() methods.
    /// </summary>
    [SuppressForbidden(reason: "Thread sleep")]
    public static void AwaitState(System.Threading.ThreadState state, params ThreadWrapper[] threads)
    {
        while (true)
        {
            bool done = true;
            foreach (ThreadWrapper thread in threads)
            {
                if (thread.GetState() != state)
                {
                    done = false;
                    break;
                }
            }

            if (done)
            {
                return;
            }

            if (Random().NextBoolean())
            {
                Thread.Yield();
            }
            else
            {
                Thread.Sleep(1);
            }
        }
    }

    public sealed class Synchronizer
    {
        internal volatile CountDownLatch waiter;
        internal volatile CountDownLatch updateJoin;
        internal volatile CountDownLatch leftCheckpoint;
        public Synchronizer(int numUpdater, int numThreads)
        {
            Reset(numUpdater, numThreads);
        }

        public void Reset(int numUpdaters, int numThreads)
        {
            this.waiter = new CountDownLatch(1);
            this.updateJoin = new CountDownLatch(numUpdaters);
            this.leftCheckpoint = new CountDownLatch(numUpdaters);
        }

        public bool Await()
        {
            return waiter.Await(10, TimeUnit.SECONDS);
        }
    }
}