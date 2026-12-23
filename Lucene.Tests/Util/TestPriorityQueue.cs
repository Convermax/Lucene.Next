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
using static System.MatcherAssert;


using static System.MatcherAssert.Matchers;
namespace Lucene.Util;
public class TestPriorityQueue : LuceneTestCase
{
    private class IntegerQueue : PriorityQueue<int?>
    {
        public IntegerQueue(int count) : base(count, ((a, b) => a < b))
        {
        }

        protected internal void CheckValidity()
        {
            int?[] heapArray = GetHeapArray();
            for (int i = 1; i <= Size(); i++)
            {
                int parent = i >>> 1;
                if (parent > 1)
                {
                    AssertThat((int)(heapArray[i]), GreaterThanOrEqualTo((int)(heapArray[parent])));
                }
            }
        }
    }

    public virtual void TestZeroSizedQueue()
    {
        PriorityQueue<int?> pq = new IntegerQueue(0);
        AssertEquals((object)(1), pq.InsertWithOverflow(1));
        AssertEquals(0, pq.Count());
        // should fail, but passes and modifies the top...
        pq.Add(1);
        AssertEquals((object)(1), pq.Top());
    }

    public virtual void TestNoExtraWorkOnEqualElements()
    {
        PriorityQueue<Value> pq = new PriorityQueue<Value>(5, ((a, b) => a.value < b.value));
        // Make all elements equal but record insertion order.
        for (int i = 0; i < 100; i++)
        {
            pq.InsertWithOverflow(new Value(i, 0));
        }

        List<int> indexes = new List<int>();
        foreach (Value e in pq)
        {
            indexes.Add(e.index);
        }

        // All elements are "equal" so we should have exactly the indexes of those elements that were
        // added first.
        AssertThat(indexes, Matchers.ContainsInAnyOrder(0, 1, 2, 3, 4));
    }

    internal class Value
    {
        public readonly int index;
        public readonly int value;
        internal Value(int index, int value)
        {
            this.index = index;
            this.value = value;
        }
    }

    public virtual void TestPQ()
    {
        int size = AtLeast(10000);
        TestPQ(new IntegerQueue(size), size, Random());
    }

    public virtual void TestComparatorPQ()
    {
        int size = AtLeast(10000);
        TestPQ(PriorityQueue.UsingComparator(size, Comparer<int?>.Default), size, Random());
    }

    public static void TestPQ(PriorityQueue<int?> pq, int count, Random gen)
    {
        int sum = 0, sum2 = 0;
        for (int i = 0; i < count; i++)
        {
            int next = gen.NextInt();
            sum += next;
            pq.Add(next);
        }

        int last = int.MinValue;
        for (int i = 0; i < count; i++)
        {
            int next = pq.Pop().Value;
            AssertThat(next, GreaterThanOrEqualTo(last));
            last = next;
            sum2 += last;
        }

        AssertEquals(sum, sum2);
    }

    public virtual void TestClear()
    {
        PriorityQueue<int?> pq = new IntegerQueue(3);
        pq.Add(2);
        pq.Add(3);
        pq.Add(1);
        AssertEquals(3, pq.Count());
        pq.Clear();
        AssertEquals(0, pq.Count());
    }

    public virtual void TestFixedSize()
    {
        PriorityQueue<int?> pq = new IntegerQueue(3);
        pq.InsertWithOverflow(2);
        pq.InsertWithOverflow(3);
        pq.InsertWithOverflow(1);
        pq.InsertWithOverflow(5);
        pq.InsertWithOverflow(7);
        pq.InsertWithOverflow(1);
        AssertEquals(3, pq.Count());
        AssertEquals((int)(3), pq.Top());
    }

    public virtual void TestInsertWithOverflow()
    {
        int size = 4;
        PriorityQueue<int?> pq = new IntegerQueue(size);
        int i1 = 2;
        int i2 = 3;
        int i3 = 1;
        int i4 = 5;
        int i5 = 7;
        int i6 = 1;
        AssertNull(pq.InsertWithOverflow(i1));
        AssertNull(pq.InsertWithOverflow(i2));
        AssertNull(pq.InsertWithOverflow(i3));
        AssertNull(pq.InsertWithOverflow(i4));
        // i3 should have been dropped
        AssertEquals((object)i3, pq.InsertWithOverflow(i5));
        // i6 should not have been inserted
        AssertEquals((object)i6, pq.InsertWithOverflow(i6));
        AssertThat(pq.Size(), EqualTo(size));
        AssertEquals((object)2, pq.Top());
    }

    public virtual void TestAddAllWithStream()
    {
        PriorityQueue<int?> pq = new IntegerQueue(6);
        IList<string> elements = new List<string>();
        foreach (string s in DummyArrays.AsList("a", "b", "c", "d", "e", "f"))
        {
            if (Random().NextBoolean())
            {
                elements.Insert(0, s);
            }
            else
            {
                elements.Add(s);
            }
        }

        pq.AddAll(elements.Stream().Map<int?>(s => TestUtil.StableHashCode(s)));
        AssertEquals(TestUtil.StableHashCode("a"), pq.Top());
    }

    public virtual void TestAddAllWithStreamNotFitIntoQueue()
    {
        PriorityQueue<int?> pq = new IntegerQueue(10);
        IList<string> elements = new List<string>();
        foreach (string s in DummyArrays.AsList("a", "b", "c", "d", "e", "f", "g", "h", "i", "j", "k"))
        {
            if (Random().NextBoolean())
            {
                elements.Insert(0, s);
            }
            else
            {
                elements.Add(s);
            }
        }

        AssertThrows("Cannot add 11 elements to a queue with remaining capacity: 10", typeof(IndexOutOfRangeException), (() => pq.AddAll(elements.Stream().Map<int?>(s => TestUtil.StableHashCode(s)))));
        // Partly added.
        AssertEquals(10, pq.Size());
        AssertTrue(AssertHeap(pq));
    }

    private bool AssertHeap(PriorityQueue<int?> pq)
    {
        int?[] heapArray = pq.GetHeapArray();
        // The loop goes down to 1 as heap is 1-based not 0-based.
        for (int i = (heapArray.Length >>> 1); i >= 1; i--)
        {
            int left = i << 1;
            int right = left + 1;
            if (right < heapArray.Length)
            {
                if ((int)(heapArray[i]) > (int)(heapArray[right]))
                {
                    return false;
                }

                if ((int)(heapArray[i]) > (int)(heapArray[left]))
                {
                    return false;
                }
            }
            else if (left < heapArray.Length)
            {
                if ((int)(heapArray[i]) > (int)(heapArray[left]))
                {
                    return false;
                }
            }
        }

        return true;
    }

    public virtual void TestAddAllToEmptyQueue()
    {
        Random random = Random();
        int size = 10;
        IList<int?> list = new List<int?>();
        for (int i = 0; i < size; i++)
        {
            list.Add(random.NextInt());
        }

        IntegerQueue pq = new IntegerQueue(size);
        pq.AddAll(list);
        pq.CheckValidity();
        AssertOrderedWhenDrained(pq, list);
    }

    public virtual void TestAddAllToPartiallyFilledQueue()
    {
        IntegerQueue pq = new IntegerQueue(20);
        IList<int?> oneByOne = new List<int?>();
        IList<int?> bulkAdded = new List<int?>();
        Random random = Random();
        for (int i = 0; i < 10; i++)
        {
            bulkAdded.Add(random.NextInt());
            int x = random.NextInt();
            pq.Add(x);
            oneByOne.Add(x);
        }

        pq.AddAll(bulkAdded);
        pq.CheckValidity();
        // Gather all "reference" data.
        oneByOne.AddAll(bulkAdded);
        AssertOrderedWhenDrained(pq, oneByOne);
    }

    public virtual void TestAddAllDoesNotFitIntoQueue()
    {
        IntegerQueue pq = new IntegerQueue(20);
        IList<int?> list = new List<int?>();
        Random random = Random();
        for (int i = 0; i < 11; i++)
        {
            list.Add(random.NextInt());
            pq.Add(random.NextInt());
        }

        AssertEquals(11, pq.Size());
        AssertThrows("Cannot add 11 elements to a queue with remaining capacity: 9", typeof(IndexOutOfRangeException), (() => pq.AddAll(list)));
        // Partly added.
        AssertEquals(20, pq.Size());
        AssertTrue(AssertHeap(pq));
    }

    /// <summary>
    /// Randomly add some elements, comparing against the reference java.util.PriorityQueue.
    /// </summary>
    public virtual void TestRandomAdditionsAgainstJavaPq()
    {
        int maxElement = RandomNumbers.RandomIntBetween(Random(), 1, 500);
        int size = maxElement / 2 + 1;
        var reference = new System.Collections.Generic.PriorityQueue<int, int>();
        var pq = new IntegerQueue(size);
        Random localRandom = NonAssertingRandom(Random());
        // Lucene's PriorityQueue.remove uses reference equality, not .equals to determine which
        // elements
        // to remove (!).
        Dictionary<int, int> ints = new Dictionary<int, int>();
        for (int i = 0, iters = size * 2; i < iters; i++)
        {
            int element = ints.ComputeIfAbsent(localRandom.NextInt(maxElement), ((k) => k));
            // additions.
            var dropped = pq.InsertWithOverflow(element);
            reference.Enqueue(element, element);
            int? droppedReference;
            if (reference.Count > size)
            {
                droppedReference = reference.Dequeue();
            }
            else
            {
                droppedReference = null;
            }

            AssertEquals("insertWithOverflow() difference.", dropped, droppedReference);
            AssertEquals("insertWithOverflow() size difference?", reference.Count, pq.Size());
            AssertEquals("top() difference?", (int?)reference.Peek(), pq.Top());
        }

        pq.CheckValidity();
    }

    public virtual void TestIteratorEmpty()
    {
        IntegerQueue queue = new IntegerQueue(3);
        IPeekableEnumerator<int?> it = queue.GetEnumerator();
        AssertFalse(it.HasNext());
        ExpectThrows<NoSuchElementException>(typeof(NoSuchElementException), (() =>
        {
            it.Next();
        }));
    }

    public virtual void TestIteratorOne()
    {
        IntegerQueue queue = new IntegerQueue(3);
        queue.Add(1);
        IPeekableEnumerator<int?> it = queue.GetEnumerator();
        AssertTrue(it.MoveNext());
        AssertEquals(1, it.Current);
        AssertFalse(it.HasNext());
        ExpectThrows<NoSuchElementException>(typeof(NoSuchElementException), (() =>
        {
            it.Next();
        }));
    }

    public virtual void TestIteratorTwo()
    {
        IntegerQueue queue = new IntegerQueue(3);
        queue.Add(1);
        queue.Add(2);
        IPeekableEnumerator<int?> it = queue.GetEnumerator();
        AssertTrue(it.MoveNext());
        AssertEquals(1, it.Current);
        AssertTrue(it.MoveNext());
        AssertEquals(2, it.Current);
        AssertFalse(it.HasNext());
        ExpectThrows<NoSuchElementException>(typeof(NoSuchElementException), (() =>
        {
            it.Next();
        }));
    }

    public virtual void TestIteratorRandom()
    {
        int maxSize = TestUtil.NextInt(Random(), 1, 20);
        IntegerQueue queue = new IntegerQueue(maxSize);
        int iters = AtLeast(100);
        IList<int> expected = new List<int>();
        for (int iter = 0; iter < iters; ++iter)
        {
            if (queue.Count() == 0 || (queue.Count() < maxSize && Random().NextBoolean()))
            {
                int value = Random().NextInt(10);
                queue.Add(value);
                expected.Add(value);
            }
            else
            {
                expected.Remove(queue.Pop().Value);
            }

            IList<int> actual = new List<int>();
            foreach (int value in queue)
            {
                actual.Add(value);
            }

            CollectionUtil.IntroSort(expected);
            CollectionUtil.IntroSort(actual);
            AssertEquals(expected, actual);
        }
    }

    public virtual void TestMaxIntSize()
    {
        ExpectThrows(typeof(ArgumentException), (() => new PriorityQueue<bool>(int.MaxValue, ((_, _) => true))));
    }

    private void AssertOrderedWhenDrained(IntegerQueue pq, IList<int?> referenceDataList)
    {
        Collections.Sort(referenceDataList);
        int i = 0;
        while (pq.Count() > 0)
        {
            AssertEquals(pq.Pop(), referenceDataList[i]);
            i++;
        }
    }
}
