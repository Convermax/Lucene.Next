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
public class TestTernaryLongHeap : LuceneTestCase
{
    private static void CheckValidity(TernaryLongHeap heap)
    {
        long[] heapArray = heap.GetHeapArray();
        int d = 3;
        int size = heap.Size();
        for (int parent = 1; parent <= size; parent++)
        {
            int firstChild = d * (parent - 1) + 2;
            int lastChild = Math.Min(firstChild + d - 1, size);
            for (int c = firstChild; c <= lastChild; c++)
            {
                if (Asserts.Enabled && !(heapArray[parent] <= heapArray[c]))
                    throw new InvalidOperationException("heapArray[parent]<=heapArray[c]");
            }
        }
    }

    public virtual void TestPQ()
    {
        TestPQ(AtLeast(10000), Random());
    }

    public static void TestPQ(int count, Random gen)
    {
        TernaryLongHeap pq = new TernaryLongHeap(count);
        long sum = 0, sum2 = 0;
        for (int i = 0; i < count; i++)
        {
            long next = gen.NextLong();
            sum += next;
            pq.Push(next);
        }

        long last = long.MinValue;
        for (long i = 0; i < count; i++)
        {
            long next = pq.Pop();
            AssertTrue(next >= last);
            last = next;
            sum2 += last;
        }

        AssertEquals(sum, sum2);
    }

    public virtual void TestClear()
    {
        TernaryLongHeap pq = new TernaryLongHeap(3);
        pq.Push(2);
        pq.Push(3);
        pq.Push(1);
        AssertEquals(3, pq.Size());
        pq.Clear();
        AssertEquals(0, pq.Size());
    }

    public virtual void TestExceedBounds()
    {
        TernaryLongHeap pq = new TernaryLongHeap(1);
        pq.Push(2);
        pq.Push(0);
        // the heap has been extended to a new max size
        AssertEquals(2, pq.Size());
        AssertEquals(0, pq.Top());
    }

    public virtual void TestFixedSize()
    {
        TernaryLongHeap pq = new TernaryLongHeap(3);
        pq.InsertWithOverflow(2);
        pq.InsertWithOverflow(3);
        pq.InsertWithOverflow(1);
        pq.InsertWithOverflow(5);
        pq.InsertWithOverflow(7);
        pq.InsertWithOverflow(1);
        AssertEquals(3, pq.Size());
        AssertEquals(3, pq.Top());
    }

    public virtual void TestDuplicateValues()
    {
        TernaryLongHeap pq = new TernaryLongHeap(3);
        pq.Push(2);
        pq.Push(3);
        pq.Push(1);
        AssertEquals(1, pq.Top());
        pq.UpdateTop(3);
        AssertEquals(3, pq.Size());
        AssertArrayEquals(new long[] { 0, 2, 3, 3 }, pq.GetHeapArray());
    }

    public virtual void TestInsertions()
    {
        Random random = Random();
        int numDocsInPQ = TestUtil.NextInt(random, 1, 100);
        TernaryLongHeap pq = new TernaryLongHeap(numDocsInPQ);
        long? lastLeast = null;
        // Basic insertion of new content
        List<long> sds = new List<long>(numDocsInPQ);
        for (int i = 0; i < numDocsInPQ * 10; i++)
        {
            long newEntry = Math.Abs(random.NextLong());
            sds.Add(newEntry);
            pq.InsertWithOverflow(newEntry);
            CheckValidity(pq);
            long newLeast = pq.Top();
            if ((lastLeast != null) && (newLeast != newEntry) && (newLeast != lastLeast))
            {
                // If there has been a change of least entry and it wasn't our new
                // addition we expect the scores to increase
                AssertTrue(newLeast <= newEntry);
                AssertTrue(newLeast >= lastLeast);
            }

            lastLeast = newLeast;
        }
    }

    public virtual void TestInvalid()
    {
        ExpectThrows(typeof(ArgumentException), (() => new TernaryLongHeap(-1)));
        ExpectThrows(typeof(ArgumentException), (() => new TernaryLongHeap(0)));
        ExpectThrows(typeof(ArgumentException), (() => new TernaryLongHeap(ArrayUtil.MAX_ARRAY_LENGTH)));
    }

    public virtual void TestUnbounded()
    {
        int initialSize = Random().NextInt(10) + 1;
        TernaryLongHeap pq = new TernaryLongHeap(initialSize);
        int num = Random().NextInt(100) + 1;
        long maxValue = long.MinValue;
        int count = 0;
        for (int i = 0; i < num; i++)
        {
            long value = Random().NextLong();
            if (Random().NextBoolean())
            {
                pq.Push(value);
                count++;
            }
            else
            {
                bool full = pq.Size() >= initialSize;
                if (pq.InsertWithOverflow(value))
                {
                    if (full == false)
                    {
                        count++;
                    }
                }
            }

            maxValue = Math.Max(maxValue, value);
        }

        AssertEquals(count, pq.Size());
        long last = long.MinValue;
        while (pq.Size() > 0)
        {
            long top = pq.Top();
            long next = pq.Pop();
            AssertEquals(top, next);
            --count;
            AssertTrue(next >= last);
            last = next;
        }

        AssertEquals(0, count);
        AssertEquals(maxValue, last);
    }
}
