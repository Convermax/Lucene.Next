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

namespace Org.Apache.Lucene.Util;
public class TestPriorityQueue : LuceneTestCase
{
    private class IntegerQueue : PriorityQueue<int>
    {
        public IntegerQueue(int count) : base(count)
        {
        }

        protected override bool LessThan(int a, int b)
        {
            return (a < b);
        }

        protected void CheckValidity()
        {
            object[] heapArray = GetHeapArray();
            for (int i = 1; i <= Size(); i++)
            {
                int parent = i >>> 1;
                if (parent > 1)
                {
                    if (LessThan((int)(heapArray[parent]), (int)(heapArray[i])) == false)
                    {
                        AssertEquals(heapArray[parent], heapArray[i]);
                    }
                }
            }
        }
    }

    public virtual void TestZeroSizedQueue()
    {
        PriorityQueue<int> pq = new IntegerQueue(0);
        AssertEquals((object)(1), pq.InsertWithOverflow(1));
        AssertEquals(0, pq.Count);
        // should fail, but passes and modifies the top...
        pq.Add(1);
        AssertEquals((object)(1), pq.Top());
    }

    public virtual void TestNoExtraWorkOnEqualElements()
    {
        PriorityQueue<Value> pq = new AnonymousPriorityQueue(5);
        // Make all elements equal but record insertion order.
        for (int i = 0; i < 100; i++)
        {
            pq.InsertWithOverflow(new Value(i, 0));
        }

        List<int> indexes = new List();
        foreach (Value e in pq)
        {
            indexes.Add(e.index);
        }

        // All elements are "equal" so we should have exactly the indexes of those elements that were
        // added first.
        MatcherAssert.AssertThat(indexes, Matchers.ContainsInAnyOrder(0, 1, 2, 3, 4));
    }

    internal class Value
    {
        private readonly int index;
        private readonly int value;
        internal Value(int index, int value)
        {
            this.index = index;
            this.value = value;
        }
    }

    private sealed class AnonymousPriorityQueue : PriorityQueue
    {
        protected bool LessThan(Value a, Value b)
        {
            return a.value < b.value;
        }
    }

    public virtual void TestPQ()
    {
        TestPQ(AtLeast(10000), Random());
    }

    public static void TestPQ(int count, Random gen)
    {
        PriorityQueue<int> pq = new IntegerQueue(count);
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
            int next = pq.Pop();
            AssertTrue(next.IntValue() >= last);
            last = next.IntValue();
            sum2 += last;
        }

        AssertEquals(sum, sum2);
    }

    public virtual void TestClear()
    {
        PriorityQueue<int> pq = new IntegerQueue(3);
        pq.Add(2);
        pq.Add(3);
        pq.Add(1);
        AssertEquals(3, pq.Count);
        pq.Clear();
        AssertEquals(0, pq.Count);
    }

    public virtual void TestFixedSize()
    {
        PriorityQueue<int> pq = new IntegerQueue(3);
        pq.InsertWithOverflow(2);
        pq.InsertWithOverflow(3);
        pq.InsertWithOverflow(1);
        pq.InsertWithOverflow(5);
        pq.InsertWithOverflow(7);
        pq.InsertWithOverflow(1);
        AssertEquals(3, pq.Count);
        AssertEquals((int)(3), pq.Top());
    }

    public virtual void TestInsertWithOverflow()
    {
        int size = 4;
        PriorityQueue<int> pq = new IntegerQueue(size);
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
        AssertTrue(pq.InsertWithOverflow(i5) == i3);
        // i6 should not have been inserted
        AssertTrue(pq.InsertWithOverflow(i6) == i6);
        AssertEquals(size, pq.Count);
        AssertEquals((int)(2), pq.Top());
    }

    public virtual void TestAddAllToEmptyQueue()
    {
        Random random = Random();
        int size = 10;
        IList<int> list = new List();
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
        IList<int> oneByOne = new List();
        IList<int> bulkAdded = new List();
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
        IList<int> list = new List();
        Random random = Random();
        for (int i = 0; i < 11; i++)
        {
            list.Add(random.NextInt());
            pq.Add(random.NextInt());
        }

        AssertThrows("Cannot add 11 elements to a queue with remaining capacity: 9", typeof(IndexOutOfBoundsException), (() => pq.AddAll(list)));
    }

    public virtual void TestRemovalsAndInsertions()
    {
        Random random = Random();
        int numDocsInPQ = TestUtil.NextInt(random, 1, 100);
        IntegerQueue pq = new IntegerQueue(numDocsInPQ);
        int lastLeast = null;
        // Basic insertion of new content
        List<int> sds = new List<int>(numDocsInPQ);
        for (int i = 0; i < numDocsInPQ * 10; i++)
        {
            int newEntry = Math.Abs(random.NextInt());
            sds.Add(newEntry);
            int evicted = pq.InsertWithOverflow(newEntry);
            pq.CheckValidity();
            if (evicted != null)
            {
                AssertTrue(sds.Remove(evicted));
                if (evicted != newEntry)
                {
                    AssertSame(evicted, lastLeast);
                }
            }

            int newLeast = pq.Top();
            if ((lastLeast != null) && (newLeast != newEntry) && (newLeast != lastLeast))
            {
                // If there has been a change of least entry and it wasn't our new
                // addition we expect the scores to increase
                AssertTrue(newLeast <= newEntry);
                AssertTrue(newLeast >= lastLeast);
            }

            lastLeast = newLeast;
        }

        // Try many random additions to existing entries - we should always see
        // increasing scores in the lowest entry in the PQ
        for (int p = 0; p < 500000; p++)
        {
            int element = (int)((random.NextFloat() * (sds.Count - 1)));
            int objectToRemove = sds[element];
            AssertSame(sds.Remove(element), objectToRemove);
            AssertTrue(pq.Remove(objectToRemove));
            pq.CheckValidity();
            int newEntry = Math.Abs(random.NextInt());
            sds.Add(newEntry);
            AssertNull(pq.InsertWithOverflow(newEntry));
            pq.CheckValidity();
            int newLeast = pq.Top();
            if ((objectToRemove != lastLeast) && (lastLeast != null) && (newLeast != newEntry))
            {
                // If there has been a change of least entry and it wasn't our new
                // addition or the loss of our randomly removed entry we expect the
                // scores to increase
                AssertTrue(newLeast <= newEntry);
                AssertTrue(newLeast >= lastLeast);
            }

            lastLeast = newLeast;
        }
    }

    public virtual void TestIteratorEmpty()
    {
        IntegerQueue queue = new IntegerQueue(3);
        IEnumerator<int> it = queue.GetEnumerator();
        AssertFalse(it.HasNext());
        ExpectThrows(typeof(NoSuchElementException), (() =>
        {
            it.Next();
        }));
    }

    public virtual void TestIteratorOne()
    {
        IntegerQueue queue = new IntegerQueue(3);
        queue.Add(1);
        IEnumerator<int> it = queue.GetEnumerator();
        AssertTrue(it.HasNext());
        AssertEquals(Integer.ValueOf(1), it.Next());
        AssertFalse(it.HasNext());
        ExpectThrows(typeof(NoSuchElementException), (() =>
        {
            it.Next();
        }));
    }

    public virtual void TestIteratorTwo()
    {
        IntegerQueue queue = new IntegerQueue(3);
        queue.Add(1);
        queue.Add(2);
        IEnumerator<int> it = queue.GetEnumerator();
        AssertTrue(it.HasNext());
        AssertEquals(Integer.ValueOf(1), it.Next());
        AssertTrue(it.HasNext());
        AssertEquals(Integer.ValueOf(2), it.Next());
        AssertFalse(it.HasNext());
        ExpectThrows(typeof(NoSuchElementException), (() =>
        {
            it.Next();
        }));
    }

    public virtual void TestIteratorRandom()
    {
        int maxSize = TestUtil.NextInt(Random(), 1, 20);
        IntegerQueue queue = new IntegerQueue(maxSize);
        int iters = AtLeast(100);
        IList<int> expected = new List();
        for (int iter = 0; iter < iters; ++iter)
        {
            if (queue.Count()() == 0 || (queue.Count()() < maxSize && Random().NextBoolean()))
            {
                int value = Random().NextInt(10);
                queue.Add(value);
                expected.Add(value);
            }
            else
            {
                expected.Remove(queue.Pop());
            }

            IList<int> actual = new List();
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
        ExpectThrows(typeof(ArgumentException), (() =>
        {
            new AnonymousPriorityQueue1(int.MaxValue);
        }));
    }

    private sealed class AnonymousPriorityQueue1 : PriorityQueue<bool>
    {
        public override bool LessThan(bool a, bool b)
        {
            // uncalled
            return true;
        }
    }

    private void AssertOrderedWhenDrained(IntegerQueue pq, IList<int> referenceDataList)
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
