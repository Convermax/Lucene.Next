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
using static System.RandomizedTest;

namespace Lucene.Util.Hnsw;
public class TestBlockingFloatHeap : LuceneTestCase
{
    public virtual void TestBasicOperations()
    {
        BlockingFloatHeap heap = new BlockingFloatHeap(3);
        heap.Offer(2);
        heap.Offer(4);
        heap.Offer(1);
        heap.Offer(3);
        AssertEquals(3, heap.Size());
        AssertEquals(2, heap.Peek(), 0);
        AssertEquals(2, heap.Poll(), 0);
        AssertEquals(3, heap.Poll(), 0);
        AssertEquals(4, heap.Poll(), 0);
        AssertEquals(0, heap.Size(), 0);
    }

    public virtual void TestBasicOperations2()
    {
        int size = AtLeast(10);
        BlockingFloatHeap heap = new BlockingFloatHeap(size);
        double sum = 0, sum2 = 0;
        for (int i = 0; i < size; i++)
        {
            float next = Random().NextFloat(100F);
            sum += next;
            heap.Offer(next);
        }

        float last = float.NegativeInfinity;
        for (long i = 0; i < size; i++)
        {
            float next = heap.Poll();
            AssertTrue(next >= last);
            last = next;
            sum2 += last;
        }

        AssertEquals(sum, sum2, 0.01);
    }

    [SuppressForbidden(reason: "Thread sleep")]
    public virtual void TestMultipleThreads()
    {
        ThreadWrapper[] threads = new ThreadWrapper[RandomIntBetween(3, 20)];
        CountDownLatch latch = new CountDownLatch(1);
        BlockingFloatHeap globalHeap = new BlockingFloatHeap(1);
        for (int i = 0; i < threads.Length; i++)
        {
            threads[i] = new ThreadWrapper((() =>
            {
                try
                {
                    latch.Await();
                    int numIterations = RandomIntBetween(10, 100);
                    float bottomValue = 0;
                    while (numIterations-- > 0)
                    {
                        bottomValue += RandomIntBetween(0, 5);
                        globalHeap.Offer(bottomValue);
                        Thread.Sleep(RandomIntBetween(0, 50));
                        float globalBottomValue = globalHeap.Peek();
                        AssertTrue(globalBottomValue >= bottomValue);
                        bottomValue = globalBottomValue;
                    }
                }
                catch (Exception e)
                {
                    throw new Exception(nameof(Exception), e);
                }
            }));
            threads[i].Start();
        }

        latch.CountDown();
        foreach (ThreadWrapper t in threads)
        {
            t.Join();
        }
    }
}