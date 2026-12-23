using Lucene.Tests.Util;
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

namespace Lucene.Util;
public class TestStripedFrequencyTracker : LuceneTestCase
{
    private static readonly int SENTINEL = int.MinValue;

    public virtual void TestInvalidHistorySize()
    {
        foreach (int historySize in new int[] { 1, 0, -1, int.MinValue })
        {
            ArgumentException e = ExpectThrows<ArgumentException>(typeof(ArgumentException), () => new StripedFrequencyTracker(historySize, SENTINEL));
            AssertEquals("historySize must be at least 2, got: " + historySize, e.GetMessage());
        }
    }

    public virtual void TestStripeLayout()
    {
        foreach (int historySize in new int[] { 2, 31, 32, 63, 64, 100, 127, 128, 256, 1000, 1024, 65535, 65536, 100000, TestUtil.NextInt(Random(), 2, 200_000) })
        {
            StripedFrequencyTracker tracker = new StripedFrequencyTracker(historySize, SENTINEL);
            int numStripes = tracker.NumStripes();
            string msg = "historySize=" + historySize + ", numStripes=" + numStripes;
            AssertTrue(msg, numStripes >= 1 && numStripes <= 1024);
            AssertEquals(msg, 0, numStripes & (numStripes - 1)); // power of two
            if (historySize < 64)
            {
                AssertEquals(msg, 1, numStripes);
            }

            long total = 0;
            for (int i = 0; i < numStripes; ++i)
            {
                int size = tracker.StripeSize(i);
                total += size;
                if (numStripes > 1)
                {
                    AssertTrue(msg + ", stripeSize=" + size, size >= 32);
                    AssertTrue(msg + ", stripeSize=" + size, size >= historySize / numStripes);
                    // floor(historySize / numStripes) is at most 63, plus one when spreading the remainder;
                    // only the 1024 stripe cap lets stripes grow larger
                    int maxSize = Math.Max(64, (historySize + 1023) / 1024);
                    AssertTrue(msg + ", stripeSize=" + size, size <= maxSize);
                }
            }

            AssertEquals(msg, historySize, total);
        }
        // the default history of the query caching policy
        AssertEquals(8, new StripedFrequencyTracker(256, SENTINEL).NumStripes());
    }

    public virtual void TestInitialFrequency()
    {
        int historySize = TestUtil.NextInt(Random(), 2, 5000);
        int sentinel = Random().NextInt();
        StripedFrequencyTracker tracker = new StripedFrequencyTracker(historySize, sentinel);
        int sentinelFrequency = tracker.Frequency(sentinel);
        AssertTrue(sentinelFrequency >= 1 && sentinelFrequency <= historySize);
        int key = sentinel + 1;
        AssertEquals(0, tracker.Frequency(key));
        tracker.Add(key);
        AssertEquals(1, tracker.Frequency(key));
    }

    public virtual void TestEviction()
    {
        foreach (int historySize in new int[] { 2, 31, 256, TestUtil.NextInt(Random(), 2, 5000) })
        {
            StripedFrequencyTracker tracker = new StripedFrequencyTracker(historySize, SENTINEL);
            int key = 42;
            int uses = Math.Min(10, historySize);
            for (int i = 0; i < uses; ++i)
            {
                tracker.Add(key);
            }

            AssertEquals("historySize=" + historySize, uses, tracker.Frequency(key));
            // flooding with other keys eventually pushes the key out of its stripe
            for (int i = 0; i < 100_000; ++i)
            {
                tracker.Add(1000 + i);
            }

            AssertEquals("historySize=" + historySize, 0, tracker.Frequency(key));
        }
    }

    public virtual void TestFrequencyNeverExceedsAdds()
    {
        StripedFrequencyTracker tracker = new StripedFrequencyTracker(TestUtil.NextInt(Random(), 2, 2000), SENTINEL);
        int numKeys = TestUtil.NextInt(Random(), 1, 100);
        int[] adds = new int[numKeys];
        for (int i = 0; i < 10_000; ++i)
        {
            int key = Random().NextInt(numKeys);
            tracker.Add(key);
            adds[key]++;
            AssertTrue(tracker.Frequency(key) <= adds[key]);
        }
    }

    public virtual void TestFrequencyMatchesModel()
    {
        for (int iter = 0; iter < 20; ++iter)
        {
            int historySize = Random().NextBoolean() ? TestUtil.NextInt(Random(), 2, 63) : TestUtil.NextInt(Random(), 64, 5000);
            int sentinel = Random().NextInt();
            StripedFrequencyTracker tracker = new StripedFrequencyTracker(historySize, sentinel);

            // reference model: one FIFO per stripe, initially full of sentinels
            int numStripes = tracker.NumStripes();
            ArrayDeque<int>[] model = new ArrayDeque<int>[numStripes];
            for (int i = 0; i < numStripes; ++i)
            {
                model[i] = new ArrayDeque<int>();
                for (int j = 0; j < tracker.StripeSize(i); ++j)
                {
                    model[i].AddLast(sentinel);
                }
            }

            // a small pool of keys so that keys repeat and stripes fill up and evict
            int[] keys = new int[TestUtil.NextInt(Random(), 1, 3 * historySize)];
            for (int i = 0; i < keys.Length; ++i)
            {
                keys[i] = Random().NextInt();
            }

            int numOps = TestUtil.NextInt(Random(), historySize, 10 * historySize);
            for (int op = 0; op < numOps; ++op)
            {
                int key = keys[Random().NextInt(keys.Length)];
                tracker.Add(key);
                ArrayDeque<int> stripe = model[tracker.StripeIndex(key)];
                stripe.PollFirst();
                stripe.AddLast(key);

                int probe = Random().NextBoolean() ? key : keys[Random().NextInt(keys.Length)];
                AssertEquals("historySize=" + historySize + ", op=" + op, Count(model[tracker.StripeIndex(probe)], probe), tracker.Frequency(probe));
            }

            foreach (int key in keys)
            {
                AssertEquals(Count(model[tracker.StripeIndex(key)], key), tracker.Frequency(key));
            }

            AssertEquals(Count(model[tracker.StripeIndex(sentinel)], sentinel), tracker.Frequency(sentinel));
        }
    }

    public virtual void TestSingleStripeMatchesGlobalHistory()
    {
        // below 64 entries there is a single stripe, so the tracker must behave exactly like a single
        // ring buffer over the whole history (the previous FrequencyTrackingRingBuffer)
        for (int iter = 0; iter < 20; ++iter)
        {
            int historySize = TestUtil.NextInt(Random(), 2, 63);
            int sentinel = Random().NextInt();
            StripedFrequencyTracker tracker = new StripedFrequencyTracker(historySize, sentinel);
            AssertEquals(1, tracker.NumStripes());

            ArrayDeque<int> history = new ArrayDeque<int>();
            for (int i = 0; i < historySize; ++i)
            {
                history.AddLast(sentinel);
            }

            int numKeys = TestUtil.NextInt(Random(), 1, 2 * historySize);
            int numOps = TestUtil.NextInt(Random(), historySize, 10 * historySize);
            for (int op = 0; op < numOps; ++op)
            {
                int key = Random().NextInt(numKeys);
                tracker.Add(key);
                history.PollFirst();
                history.AddLast(key);
                for (int k = 0; k < numKeys; ++k)
                {
                    AssertEquals("historySize=" + historySize + ", op=" + op + ", key=" + k, Count(history, k), tracker.Frequency(k));
                }
            }
        }
    }

    private static int Count(ArrayDeque<int> history, int key)
    {
        int count = 0;
        foreach (int value in history)
        {
            if (value == key)
            {
                ++count;
            }
        }

        return count;
    }

    public virtual void TestRamBytesUsed()
    {
        foreach (int historySize in new int[] { 2, 31, 64, 256, 100000, TestUtil.NextInt(Random(), 2, 10000) })
        {
            StripedFrequencyTracker tracker = new StripedFrequencyTracker(historySize, SENTINEL);
            for (int i = 0; i < 1000; ++i)
            {
                tracker.Add(Random().NextInt());
            }
            // the estimate accounts for every object that RamUsageTester finds by walking the object
            // graph (the tracker, the stripes array, each stripe and its buffer), so they match exactly
            AssertEquals("historySize=" + historySize, RamUsageTester.RamUsed(tracker), tracker.RamBytesUsed());
        }
    }

    public virtual void TestConcurrentUse()
    {
        int historySize = TestUtil.NextInt(Random(), 2, 1000);
        StripedFrequencyTracker tracker = new StripedFrequencyTracker(historySize, SENTINEL);
        int numThreads = TestUtil.NextInt(Random(), 2, 8);
        ThreadWrapper[] threads = new ThreadWrapper[numThreads];
        CountDownLatch start = new CountDownLatch(1);
        for (int t = 0; t < numThreads; ++t)
        {
            long seed = Random().NextLong();
            threads[t] = new ThreadWrapper(() =>
            {
                Random r = new Random(unchecked((int)seed));
                try
                {
                    start.Await();
                }
                catch (System.Threading.ThreadInterruptedException e)
                {
                    throw new Exception(e.Message, e);
                }

                for (int i = 0; i < 10_000; ++i)
                {
                    int key = r.NextInt(64);
                    tracker.Add(key);
                    int freq = tracker.Frequency(key);
                    AssertTrue(freq >= 0 && freq <= historySize);
                }
            });
            threads[t].Start();
        }

        start.CountDown();
        foreach (ThreadWrapper thread in threads)
        {
            thread.Join();
        }
        // once all threads are done, each key occurs at most as many times as its stripe has entries
        // and the sum over all keys cannot exceed the total history size
        long total = 0;
        for (int key = 0; key < 64; ++key)
        {
            total += tracker.Frequency(key);
        }

        AssertTrue(total > 0 && total <= historySize);
    }
}
