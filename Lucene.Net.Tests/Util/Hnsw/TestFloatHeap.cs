using Org.Apache.Lucene.Tests.Util;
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

namespace Org.Apache.Lucene.Util.Hnsw;
public class TestFloatHeap : LuceneTestCase
{
    public virtual void TestBasicOperations()
    {
        FloatHeap heap = new FloatHeap(3);
        heap.Offer(2);
        heap.Offer(4);
        heap.Offer(1);
        heap.Offer(3);
        AssertEquals(3, heap.Count);
        AssertEquals(2, heap.Peek(), 0);
        AssertEquals(2, heap.Poll(), 0);
        AssertEquals(3, heap.Poll(), 0);
        AssertEquals(4, heap.Poll(), 0);
        AssertEquals(0, heap.Count, 0);
    }

    public virtual void TestBasicOperations2()
    {
        int size = AtLeast(10);
        FloatHeap heap = new FloatHeap(size);
        double sum = 0, sum2 = 0;
        for (int i = 0; i < size; i++)
        {
            float next = Random().NextFloat(100F);
            sum += next;
            heap.Offer(next);
        }

        float last = Float.NEGATIVE_INFINITY;
        for (long i = 0; i < size; i++)
        {
            float next = heap.Poll();
            AssertTrue(next >= last);
            last = next;
            sum2 += last;
        }

        AssertEquals(sum, sum2, 0.01);
    }

    public virtual void TestClear()
    {
        FloatHeap heap = new FloatHeap(3);
        heap.Offer(20);
        heap.Offer(40);
        heap.Offer(30);
        AssertEquals(3, heap.Count);
        AssertEquals(20, heap.Peek(), 0);
        heap.Clear();
        AssertEquals(0, heap.Count, 0);
        AssertEquals(20, heap.Peek(), 0);
        heap.Offer(15);
        heap.Offer(35);
        AssertEquals(2, heap.Count);
        AssertEquals(15, heap.Peek(), 0);
        AssertEquals(15, heap.Poll(), 0);
        AssertEquals(35, heap.Poll(), 0);
        AssertEquals(0, heap.Count, 0);
    }
}