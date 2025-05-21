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
public class TestConcurrentApproximatePriorityQueue : LuceneTestCase
{
    public virtual void TestPollFromSameThread()
    {
        ConcurrentApproximatePriorityQueue<int> pq = new ConcurrentApproximatePriorityQueue(TestUtil.NextInt(Random(), ConcurrentApproximatePriorityQueue.MIN_CONCURRENCY, ConcurrentApproximatePriorityQueue.MAX_CONCURRENCY));
        pq.Add(3, 3);
        pq.Add(10, 10);
        pq.Add(7, 7);
        AssertEquals(Integer.ValueOf(10), pq.Poll(((x) => true)));
        AssertEquals(Integer.ValueOf(7), pq.Poll(((x) => true)));
        AssertEquals(Integer.ValueOf(3), pq.Poll(((x) => true)));
        AssertNull(pq.Poll(((x) => true)));
    }

    public virtual void TestPollFromDifferentThread()
    {
        ConcurrentApproximatePriorityQueue<int> pq = new ConcurrentApproximatePriorityQueue(TestUtil.NextInt(Random(), ConcurrentApproximatePriorityQueue.MIN_CONCURRENCY, ConcurrentApproximatePriorityQueue.MAX_CONCURRENCY));
        pq.Add(3, 3);
        pq.Add(10, 10);
        pq.Add(7, 7);
        ThreadWrapper t = new AnonymousThreadWrapper(pq);
        t.Start();
        t.Join();
    }

    private sealed class AnonymousThreadWrapper : ThreadWrapper
    {
        public void Run()
        {
            AssertEquals(Integer.ValueOf(10), pq.Poll(((x) => true)));
            AssertEquals(Integer.ValueOf(7), pq.Poll(((x) => true)));
            AssertEquals(Integer.ValueOf(3), pq.Poll(((x) => true)));
            AssertNull(pq.Poll(((x) => true)));
        }

        private readonly ConcurrentApproximatePriorityQueue<int> pq;
        public AnonymousThreadWrapper(ConcurrentApproximatePriorityQueue<int> pq)
        {
            this.pq = pq;
        }
    }

    public virtual void TestCurrentLockIsBusy()
    {
        // This test needs a concurrency of 2 or more.
        ConcurrentApproximatePriorityQueue<int> pq = new ConcurrentApproximatePriorityQueue(TestUtil.NextInt(Random(), 2, ConcurrentApproximatePriorityQueue.MAX_CONCURRENCY));
        pq.Add(3, 3);
        CountDownLatch takeLock = new CountDownLatch(1);
        CountDownLatch releaseLock = new CountDownLatch(1);
        ThreadWrapper t = new AnonymousThreadWrapper1(pq, takeLock, releaseLock);
        t.Start();
        takeLock.Await();
        // The lock is taken so this needs to go to a different queue
        pq.Add(1, 1);
        AssertEquals(Integer.ValueOf(1), pq.Poll(((x) => true)));
        releaseLock.CountDown();
        AssertEquals(Integer.ValueOf(3), pq.Poll(((x) => true)));
        AssertNull(pq.Poll(((x) => true)));
    }

    private sealed class AnonymousThreadWrapper1 : ThreadWrapper
    {
        public void Run()
        {
            int queueIndex = -1;
            for (int i = 0; i < pq.queues.length; ++i)
            {
                if (pq.queues[i].IsEmpty() == false)
                {
                    queueIndex = i;
                    break;
                }
            }

            AssertTrue(pq.locks[queueIndex].TryLock());
            takeLock.CountDown();
            try
            {
                releaseLock.Await();
            }
            catch (InterruptedException e)
            {
                throw new ThreadInterruptedException(e);
            }

            pq.locks[queueIndex].Unlock();
        }

        private readonly // This test needs a concurrency of 2 or more.
        ConcurrentApproximatePriorityQueue<int> pq;
        private readonly CountDownLatch takeLock;
        private readonly CountDownLatch releaseLock;
        public AnonymousThreadWrapper1(// This test needs a concurrency of 2 or more.
        ConcurrentApproximatePriorityQueue<int> pq, CountDownLatch takeLock, CountDownLatch releaseLock)
        {
            this.pq = pq;
            this.takeLock = takeLock;
            this.releaseLock = releaseLock;
        }
    }
}