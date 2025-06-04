using static Lucene.Store.RateLimiter;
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

namespace Lucene.Store;
public sealed class TestRateLimiter : LuceneTestCase
{
    // LUCENE-6075
    [SuppressForbidden(reason: "Thread sleep")]
    public void TestOverflowInt()
    {
        ThreadWrapper t = new AnonymousThreadWrapper();
        t.Start();
        Thread.Sleep(10);
        t.Interrupt();
    }

    private sealed class AnonymousThreadWrapper : ThreadWrapper
    {
        public override void Run()
        {
            ExpectThrows<Util.ThreadInterruptedException>(typeof(Util.ThreadInterruptedException), (() =>
            {
                new SimpleRateLimiter(1).Pause((long)((1.5 * int.MaxValue * 1024 * 1024 / 1000)));
            }));
        }
    }

    public void TestThreads()
    {
        double targetMBPerSec = 10.0 + 20 * Random().NextDouble();
        SimpleRateLimiter limiter = new SimpleRateLimiter(targetMBPerSec);
        CountDownLatch startingGun = new CountDownLatch(1);
        ThreadWrapper[] threads = new ThreadWrapper[TestUtil.NextInt(Random(), 3, 6)];
        AtomicInt64 totBytes = new AtomicInt64();
        for (int i = 0; i < threads.Length; i++)
        {
            threads[i] = new AnonymousThreadWrapper1(startingGun, totBytes, limiter);
            threads[i].Start();
        }

        long startNS = DummySystem.NanoTime();
        startingGun.CountDown();
        foreach (ThreadWrapper thread in threads)
        {
            thread.Join();
        }

        long endNS = DummySystem.NanoTime();
        double actualMBPerSec = (totBytes.Get() / 1024.0 / 1024.0) / ((endNS - startNS) / (double)(TimeUnit.SECONDS.ToNanos(1)));
        // TODO: this may false trip .... could be we can only assert that it never exceeds the max, so
        // slow jenkins doesn't trip:
        double ratio = actualMBPerSec / targetMBPerSec;
        // Only enforce that it wasn't too fast; if machine is bogged down (can't schedule threads /
        // sleep properly) then it may falsely be too slow:
        AssumeTrue("actualMBPerSec=" + actualMBPerSec + " targetMBPerSec=" + targetMBPerSec, 0.9 <= ratio);
        AssertTrue("targetMBPerSec=" + targetMBPerSec + " actualMBPerSec=" + actualMBPerSec, ratio <= 1.1);
    }

    private sealed class AnonymousThreadWrapper1 : ThreadWrapper
    {
        public override void Run()
        {
            try
            {
                startingGun.Await();
            }
            catch (System.Threading.ThreadInterruptedException ie)
            {
                throw new Util.ThreadInterruptedException(ie);
            }

            long bytesSinceLastPause = 0;
            for (int i = 0; i < 500; i++)
            {
                long numBytes = TestUtil.NextInt(Random(), 1000, 10000);
                totBytes.AddAndGet(numBytes);
                bytesSinceLastPause += numBytes;
                if (bytesSinceLastPause > limiter.GetMinPauseCheckBytes())
                {
                    limiter.Pause(bytesSinceLastPause);
                    bytesSinceLastPause = 0;
                }
            }
        }

        private readonly CountDownLatch startingGun;
        private readonly AtomicInt64 totBytes;
        private readonly SimpleRateLimiter limiter;
        public AnonymousThreadWrapper1(CountDownLatch startingGun, AtomicInt64 totBytes, SimpleRateLimiter limiter)
        {
            this.startingGun = startingGun;
            this.totBytes = totBytes;
            this.limiter = limiter;
        }
    }
}