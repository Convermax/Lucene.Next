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

namespace Lucene.Internal.Hppc;
public class TestLongArrayList : LuceneTestCase
{
    private readonly long key0 = Cast(0);
    private readonly long key1 = Cast(1);
    private readonly long key2 = Cast(2);
    private readonly long key3 = Cast(3);
    private readonly long key4 = Cast(4);
    private readonly long key5 = Cast(5);
    private readonly long key6 = Cast(6);
    private readonly long key7 = Cast(7);
    /// <summary>
    /// Convert to target type from an integer used to test stuff.
    /// </summary>
    private long Cast(int v)
    {
        return v;
    }

    /// <summary>
    /// Per-test fresh initialized instance.
    /// </summary>
    private LongArrayList list;
    [Before]
    public virtual void Initialize()
    {
        list = new LongArrayList();
    }

    [Test]
    public virtual void TestInitiallyEmpty()
    {
        AssertEquals(0, list.Count);
    }

    [Test]
    public virtual void TestAdd()
    {
        list.Add(key1, key2);
        AssertListEquals(list.ToArray(), 1, 2);
    }

    [Test]
    public virtual void TestAddTwoArgs()
    {
        list.Add(key1, key2);
        list.Add(key3, key4);
        AssertListEquals(list.ToArray(), 1, 2, 3, 4);
    }

    [Test]
    public virtual void TestAddArray()
    {
        list.Add(AsArray(0, 1, 2, 3), 1, 2);
        AssertListEquals(list.ToArray(), 1, 2);
    }

    [Test]
    public virtual void TestAddVarArg()
    {
        list.Add(AsArray(0, 1, 2, 3));
        list.Add(key4, key5, key6, key7);
        AssertListEquals(list.ToArray(), 0, 1, 2, 3, 4, 5, 6, 7);
    }

    [Test]
    public virtual void TestAddAll()
    {
        LongArrayList list2 = new LongArrayList();
        list2.Add(AsArray(0, 1, 2));
        list.AddAll(list2);
        list.AddAll(list2);
        AssertListEquals(list.ToArray(), 0, 1, 2, 0, 1, 2);
    }

    [Test]
    public virtual void TestInsert()
    {
        list.Insert(0, key1);
        list.Insert(0, key2);
        list.Insert(2, key3);
        list.Insert(1, key4);
        AssertListEquals(list.ToArray(), 2, 4, 1, 3);
    }

    [Test]
    public virtual void TestSet()
    {
        list.Add(AsArray(0, 1, 2));
        AssertEquals(0, list[0] = key3);
        AssertEquals(1, list[1] = key4);
        AssertEquals(2, list[2] = key5);
        AssertListEquals(list.ToArray(), 3, 4, 5);
    }

    [Test]
    public virtual void TestRemoveAt()
    {
        list.Add(AsArray(0, 1, 2, 3, 4));
        list.RemoveAt(0);
        list.RemoveAt(2);
        list.RemoveAt(1);
        AssertListEquals(list.ToArray(), 1, 4);
    }

    [Test]
    public virtual void TestRemoveLast()
    {
        list.Add(AsArray(0, 1, 2, 3, 4));
        AssertEquals(4, list.RemoveLast());
        AssertEquals(4, list.Count);
        AssertListEquals(list.ToArray(), 0, 1, 2, 3);
        AssertEquals(3, list.RemoveLast());
        AssertEquals(3, list.Count);
        AssertListEquals(list.ToArray(), 0, 1, 2);
        AssertEquals(2, list.RemoveLast());
        AssertEquals(1, list.RemoveLast());
        AssertEquals(0, list.RemoveLast());
        AssertTrue(list.IsEmpty());
    }

    [Test]
    public virtual void TestRemoveElement()
    {
        list.Add(AsArray(0, 1, 2, 3, 3, 4));
        AssertTrue(list.RemoveElement(3));
        AssertTrue(list.RemoveElement(2));
        AssertFalse(list.RemoveElement(5));
        AssertListEquals(list.ToArray(), 0, 1, 3, 4);
    }

    [Test]
    public virtual void TestRemoveRange()
    {
        list.Add(AsArray(0, 1, 2, 3, 4));
        list.RemoveRange(0, 2);
        AssertListEquals(list.ToArray(), 2, 3, 4);
        list.RemoveRange(2, 3);
        AssertListEquals(list.ToArray(), 2, 3);
        list.RemoveRange(1, 1);
        AssertListEquals(list.ToArray(), 2, 3);
        list.RemoveRange(0, 1);
        AssertListEquals(list.ToArray(), 3);
    }

    [Test]
    public virtual void TestRemoveFirstLast()
    {
        list.Add(AsArray(0, 1, 2, 1, 0));
        AssertEquals(-1, list.RemoveFirst(key5));
        AssertEquals(-1, list.RemoveLast(key5));
        AssertListEquals(list.ToArray(), 0, 1, 2, 1, 0);
        AssertEquals(1, list.RemoveFirst(key1));
        AssertListEquals(list.ToArray(), 0, 2, 1, 0);
        AssertEquals(3, list.RemoveLast(key0));
        AssertListEquals(list.ToArray(), 0, 2, 1);
        AssertEquals(0, list.RemoveLast(key0));
        AssertListEquals(list.ToArray(), 2, 1);
        AssertEquals(-1, list.RemoveLast(key0));
    }

    [Test]
    public virtual void TestRemoveAll()
    {
        list.Add(AsArray(0, 1, 0, 1, 0));
        AssertEquals(0, list.RemoveAll(key2));
        AssertEquals(3, list.RemoveAll(key0));
        AssertListEquals(list.ToArray(), 1, 1);
        AssertEquals(2, list.RemoveAll(key1));
        AssertTrue(list.IsEmpty());
    }

    [Test]
    public virtual void TestIndexOf()
    {
        list.Add(AsArray(0, 1, 2, 1, 0));
        AssertEquals(0, list.IndexOf(key0));
        AssertEquals(-1, list.IndexOf(key3));
        AssertEquals(2, list.IndexOf(key2));
    }

    [Test]
    public virtual void TestLastIndexOf()
    {
        list.Add(AsArray(0, 1, 2, 1, 0));
        AssertEquals(4, list.LastIndexOf(key0));
        AssertEquals(-1, list.LastIndexOf(key3));
        AssertEquals(2, list.LastIndexOf(key2));
    }

    [Test]
    public virtual void TestEnsureCapacity()
    {
        LongArrayList list = new LongArrayList(0);
        AssertEquals(list.Count, list.buffer.Length);
        long[] buffer1 = list.buffer;
        list.EnsureCapacity(100);
        AssertNotSame(buffer1, list.buffer);
    }

    [Test]
    public virtual void TestResizeAndCleanBuffer()
    {
        list.EnsureCapacity(20);
        DummyArrays.Fill(list.buffer, key1);
        list.Resize(10);
        AssertEquals(10, list.Count);
        for (int i = 0; i < list.Count(); i++)
        {
            AssertEquals(0, list[i]);
        }

        DummyArrays.Fill(list.buffer, 0);
        for (int i = 5; i < list.Count(); i++)
        {
            list[i] = key1;
        }

        list.Resize(5);
        AssertEquals(5, list.Count);
        for (int i = list.Count(); i < list.buffer.Length; i++)
        {
            AssertEquals(0, list.buffer[i]);
        }
    }

    [Test]
    public virtual void TestTrimToSize()
    {
        list.Add(AsArray(1, 2));
        list.TrimToSize();
        AssertEquals(2, list.buffer.Length);
    }

    [Test]
    public virtual void TestRelease()
    {
        list.Add(AsArray(1, 2));
        list.Release();
        AssertEquals(0, list.Count);
        list.Add(AsArray(1, 2));
        AssertEquals(2, list.Count);
    }

    [Test]
    public virtual void TestIterable()
    {
        list.Add(AsArray(0, 1, 2, 3));
        int count = 0;
        foreach (LongCursor cursor in list)
        {
            count++;
            AssertEquals(list[cursor.index], cursor.value);
            AssertEquals(list.buffer[cursor.index], cursor.value);
        }

        AssertEquals(count, list.Count);
        count = 0;
        list.Resize(0);
        foreach (LongCursor cursor in list)
        {
            count++;
        }

        AssertEquals(0, count);
    }

    [Test]
    public virtual void TestIterator()
    {
        list.Add(AsArray(0, 1, 2, 3));
        IEnumerator<LongCursor> iterator = list.GetEnumerator();
        int count = 0;
        while (iterator.HasNext())
        {
            iterator.HasNext();
            iterator.HasNext();
            iterator.HasNext();
            iterator.Next();
            count++;
        }

        AssertEquals(count, list.Count);
        list.Resize(0);
        AssertFalse(list.GetEnumerator().HasNext());
    }

    [Test]
    public virtual void TestClear()
    {
        list.Add(AsArray(1, 2, 3));
        list.Clear();
        AssertTrue(list.IsEmpty());
        AssertEquals(-1, list.IndexOf(Cast(1)));
    }

    [Test]
    public virtual void TestFrom()
    {
        list = LongArrayList.From(key1, key2, key3);
        AssertEquals(3, list.Count);
        AssertListEquals(list.ToArray(), 1, 2, 3);
        AssertEquals(list.Count, list.buffer.Length);
    }

    [Test]
    public virtual void TestCopyList()
    {
        list.Add(AsArray(1, 2, 3));
        LongArrayList copy = new LongArrayList(list);
        AssertEquals(3, copy.Count);
        AssertListEquals(copy.ToArray(), 1, 2, 3);
        AssertEquals(copy.Count, copy.buffer.Length);
    }

    [Test]
    public virtual void TestHashCodeEquals()
    {
        LongArrayList l0 = LongArrayList.From();
        AssertEquals(1, l0.GetHashCode());
        AssertEquals(l0, LongArrayList.From());
        LongArrayList l1 = LongArrayList.From(key1, key2, key3);
        LongArrayList l2 = LongArrayList.From(key1, key2);
        l2.Add(key3);
        AssertEquals(l1.GetHashCode(), l2.GetHashCode());
        AssertEquals(l1, l2);
    }

    [Test]
    public virtual void TestEqualElements()
    {
        LongArrayList l1 = LongArrayList.From(key1, key2, key3);
        LongArrayList l2 = LongArrayList.From(key1, key2);
        l2.Add(key3);
        AssertEquals(l1.GetHashCode(), l2.GetHashCode());
        AssertTrue(l2.EqualElements(l1));
    }

    [Test]
    public virtual void TestToArray()
    {
        LongArrayList l1 = LongArrayList.From(key1, key2, key3);
        l1.EnsureCapacity(100);
        long[] result = l1.ToArray();
        AssertArrayEquals(new long[] { key1, key2, key3 }, result);
    }

    [Test]
    public virtual void TestClone()
    {
        list.Add(key1, key2, key3);
        LongArrayList cloned = list.Clone();
        cloned.RemoveAt(cloned.IndexOf(key1));
        AssertSortedListEquals(list.ToArray(), key1, key2, key3);
        AssertSortedListEquals(cloned.ToArray(), key2, key3);
    }

    [Test]
    public virtual void TestToString()
    {
        AssertEquals("[" + key1 + ", " + key2 + ", " + key3 + "]", LongArrayList.From(key1, key2, key3).ToString());
    }

    [Test]
    public virtual void TestEqualsSameClass()
    {
        LongArrayList l1 = LongArrayList.From(key1, key2, key3);
        LongArrayList l2 = LongArrayList.From(key1, key2, key3);
        LongArrayList l3 = LongArrayList.From(key1, key3, key2);
        AssertEquals(l1, l2);
        AssertEquals(l1.GetHashCode(), l2.GetHashCode());
        AssertNotEquals(l1, l3);
    }

    [Test]
    public virtual void TestEqualsSubClass()
    {
        LongArrayList l1 = LongArrayList.From(key1, key2, key3);
        LongArrayList l2 = new Sub();
        LongArrayList l3 = new Sub();
        l2.AddAll(l1);
        l3.AddAll(l1);
        AssertEquals(l2, l3);
        AssertNotEquals(l1, l3);
    }

    internal class Sub : LongArrayList
    {
    }

    [Test]
    public virtual void TestStream()
    {
        AssertEquals(key1, LongArrayList.From(key1, key2, key3).Stream().Min().OrElseThrow());
        AssertEquals(key3, LongArrayList.From(key2, key1, key3).Stream().Max().OrElseThrow());
        AssertEquals(0, LongArrayList.From(key1, key2, -key3).Stream().Sum());
        ExpectThrows(typeof(NoSuchElementException), (() =>
        {
            LongArrayList.From().Stream().Min().OrElseThrow();
        }));
    }

    [Test]
    public virtual void TestSort()
    {
        list.Add(key3, key1, key3, key2);
        LongArrayList list2 = new LongArrayList();
        list2.EnsureCapacity(100);
        list2.AddAll(list);
        AssertSame(list2, list2.Sort());
        AssertEquals(LongArrayList.From(key1, key2, key3, key3), list2);
    }

    [Test]
    public virtual void TestReverse()
    {
        for (int i = 0; i < 10; i++)
        {
            long[] elements = new long[i];
            for (int j = 0; j < i; j++)
            {
                elements[j] = Cast(j);
            }

            LongArrayList list = new LongArrayList();
            list.EnsureCapacity(30);
            list.Add(elements);
            AssertSame(list, list.Reverse());
            AssertEquals(elements.Length, list.Count);
            int reverseIndex = elements.Length - 1;
            foreach (LongCursor cursor in list)
            {
                AssertEquals(elements[reverseIndex--], cursor.value);
            }
        }
    }

    /// <summary>
    /// Check if the array's content is identical to a given sequence of elements.
    /// </summary>
    private static void AssertListEquals(long[] array, params long[] elements)
    {
        AssertEquals(elements.Length, array.Length);
        AssertArrayEquals(elements, array);
    }

    private static long[] AsArray(params long[] elements)
    {
        return elements;
    }

    /// <summary>
    /// Check if the array's content is identical to a given sequence of elements.
    /// </summary>
    private static void AssertSortedListEquals(long[] array, params long[] elements)
    {
        AssertEquals(elements.Length, array.Length);
        DummyArrays.Sort(array);
        DummyArrays.Sort(elements);
        AssertArrayEquals(elements, array);
    }
}
