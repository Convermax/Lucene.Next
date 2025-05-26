using Org.Apache.Lucene.Tests.Util;
using Org.Apache.Lucene.Util;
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

namespace Org.Apache.Lucene.Index;
public class TestLockableConcurrentApproximatePriorityQueue : LuceneTestCase
{
    private class WeightedLock : Org.Apache.Lucene.Store.Lock
    {
        private readonly Org.Apache.Lucene.Store.Lock @lock = new ReentrantLock();
        internal long weight;
        public virtual void Lock()
        {
            @lock.Lock();
        }

        public virtual void LockInterruptibly()
        {
            throw new NotSupportedException();
        }

        public virtual bool TryLock()
        {
            return @lock.TryLock();
        }

        public virtual bool TryLock(long time, TimeUnit unit)
        {
            throw new NotSupportedException();
        }

        public virtual void Unlock()
        {
            @lock.Unlock();
        }

        public virtual Condition NewCondition()
        {
            throw new NotSupportedException();
        }

        public override void Dispose()
        {
            throw new NotImplementedException();
        }

        public override void EnsureValid()
        {
            throw new NotImplementedException();
        }
    }

    public virtual void TestNeverReturnNullOnNonEmptyQueue()
    {
        int iters = AtLeast(10);
        for (int iter = 0; iter < iters; ++iter)
        {
            int concurrency = TestUtil.NextInt(Random(), 1, 16);
            LockableConcurrentApproximatePriorityQueue<WeightedLock> queue = new LockableConcurrentApproximatePriorityQueue(concurrency);
            int numThreads = TestUtil.NextInt(Random(), 2, 16);
            ThreadWrapper[] threads = new ThreadWrapper[numThreads];
            CountDownLatch startingGun = new CountDownLatch(1);
            for (int t = 0; t < threads.Length; ++t)
            {
                threads[t] = new ThreadWrapper((() =>
                {
                    try
                    {
                        startingGun.Await();
                    }
                    catch (InterruptedException e)
                    {
                        throw new ThreadInterruptedException(e);
                    }

                    WeightedLock @lock = new WeightedLock();
                    @lock.Lock();
                    // Simulate a DWPT whose RAM usage increases
                    @lock.weight++;
                    queue.AddAndUnlock(@lock, @lock.weight);
                    for (int i = 0; i < 10000; ++i)
                    {
                        @lock = queue.LockAndPoll();
                        AssertNotNull(@lock);
                        queue.AddAndUnlock(@lock, @lock.GetHashCode());
                    }
                }));
            }

            foreach (ThreadWrapper thread in threads)
            {
                thread.Start();
            }

            startingGun.CountDown();
            foreach (ThreadWrapper thread in threads)
            {
                thread.Join();
            }
        }
    }
}