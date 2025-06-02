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
public class TestFloatArrayList : LuceneTestCase
{
    private readonly float key0 = Cast(0);
    private readonly float key1 = Cast(1);
    private readonly float key2 = Cast(2);
    private readonly float key3 = Cast(3);
    private readonly float key4 = Cast(4);
    private readonly float key5 = Cast(5);
    private readonly float key6 = Cast(6);
    private readonly float key7 = Cast(7);
    /// <summary>
    /// Convert to target type from an integer used to test stuff.
    /// </summary>
    private float Cast(int v)
    {
        return v;
    }

    /// <summary>
    /// Per-test fresh initialized instance.
    /// </summary>
    private FloatArrayList list;
    [Before]
    public virtual void Initialize()
    {
        list = new FloatArrayList();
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
        FloatArrayList list2 = new FloatArrayList();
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
        FloatArrayList list = new FloatArrayList(0);
        AssertEquals(list.Count, list.buffer.Length);
        float[] buffer1 = list.buffer;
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
        foreach (FloatCursor cursor in list)
        {
            count++;
            AssertEquals(list[cursor.index], cursor.value);
            AssertEquals(list.buffer[cursor.index], cursor.value);
        }

        AssertEquals(count, list.Count);
        count = 0;
        list.Resize(0);
        foreach (FloatCursor cursor in list)
        {
            count++;
        }

        AssertEquals(0, count);
    }

    [Test]
    public virtual void TestIterator()
    {
        list.Add(AsArray(0, 1, 2, 3));
        IEnumerator<FloatCursor> iterator = list.GetEnumerator();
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
        list = FloatArrayList.From(key1, key2, key3);
        AssertEquals(3, list.Count);
        AssertListEquals(list.ToArray(), 1, 2, 3);
        AssertEquals(list.Count, list.buffer.Length);
    }

    [Test]
    public virtual void TestCopyList()
    {
        list.Add(AsArray(1, 2, 3));
        FloatArrayList copy = new FloatArrayList(list);
        AssertEquals(3, copy.Count);
        AssertListEquals(copy.ToArray(), 1, 2, 3);
        AssertEquals(copy.Count, copy.buffer.Length);
    }

    [Test]
    public virtual void TestHashCodeEquals()
    {
        FloatArrayList l0 = FloatArrayList.From();
        AssertEquals(1, l0.GetHashCode());
        AssertEquals(l0, FloatArrayList.From());
        FloatArrayList l1 = FloatArrayList.From(key1, key2, key3);
        FloatArrayList l2 = FloatArrayList.From(key1, key2);
        l2.Add(key3);
        AssertEquals(l1.GetHashCode(), l2.GetHashCode());
        AssertEquals(l1, l2);
    }

    [Test]
    public virtual void TestEqualElements()
    {
        FloatArrayList l1 = FloatArrayList.From(key1, key2, key3);
        FloatArrayList l2 = FloatArrayList.From(key1, key2);
        l2.Add(key3);
        AssertEquals(l1.GetHashCode(), l2.GetHashCode());
        AssertTrue(l2.EqualElements(l1));
    }

    [Test]
    public virtual void TestToArray()
    {
        FloatArrayList l1 = FloatArrayList.From(key1, key2, key3);
        l1.EnsureCapacity(100);
        float[] result = l1.ToArray();
        AssertArrayEquals(new float[] { key1, key2, key3 }, result);
    }

    [Test]
    public virtual void TestClone()
    {
        list.Add(key1, key2, key3);
        FloatArrayList cloned = list.Clone();
        cloned.RemoveAt(cloned.IndexOf(key1));
        AssertSortedListEquals(list.ToArray(), key1, key2, key3);
        AssertSortedListEquals(cloned.ToArray(), key2, key3);
    }

    [Test]
    public virtual void TestToString()
    {
        AssertEquals("[" + key1 + ", " + key2 + ", " + key3 + "]", FloatArrayList.From(key1, key2, key3).ToString());
    }

    [Test]
    public virtual void TestEqualsSameClass()
    {
        FloatArrayList l1 = FloatArrayList.From(key1, key2, key3);
        FloatArrayList l2 = FloatArrayList.From(key1, key2, key3);
        FloatArrayList l3 = FloatArrayList.From(key1, key3, key2);
        AssertEquals(l1, l2);
        AssertEquals(l1.GetHashCode(), l2.GetHashCode());
        AssertNotEquals(l1, l3);
    }

    [Test]
    public virtual void TestEqualsSubClass()
    {
        FloatArrayList l1 = FloatArrayList.From(key1, key2, key3);
        FloatArrayList l2 = new Sub();
        FloatArrayList l3 = new Sub();
        l2.AddAll(l1);
        l3.AddAll(l1);
        AssertEquals(l2, l3);
        AssertNotEquals(l1, l3);
    }

    internal class Sub : FloatArrayList
    {
    }

    [Test]
    public virtual void TestSort()
    {
        list.Add(key3, key1, key3, key2);
        FloatArrayList list2 = new FloatArrayList();
        list2.EnsureCapacity(100);
        list2.AddAll(list);
        AssertSame(list2, list2.Sort());
        AssertEquals(FloatArrayList.From(key1, key2, key3, key3), list2);
    }

    [Test]
    public virtual void TestReverse()
    {
        for (int i = 0; i < 10; i++)
        {
            float[] elements = new float[i];
            for (int j = 0; j < i; j++)
            {
                elements[j] = Cast(j);
            }

            FloatArrayList list = new FloatArrayList();
            list.EnsureCapacity(30);
            list.Add(elements);
            AssertSame(list, list.Reverse());
            AssertEquals(elements.Length, list.Count);
            int reverseIndex = elements.Length - 1;
            foreach (FloatCursor cursor in list)
            {
                AssertEquals(elements[reverseIndex--], cursor.value);
            }
        }
    }

    /// <summary>
    /// Check if the array's content is identical to a given sequence of elements.
    /// </summary>
    private static void AssertListEquals(float[] array, params float[] elements)
    {
        AssertEquals(elements.Length, array.Length);
        AssertArrayEquals(elements, array);
    }

    private static float[] AsArray(params float[] elements)
    {
        return elements;
    }

    /// <summary>
    /// Check if the array's content is identical to a given sequence of elements.
    /// </summary>
    private static void AssertSortedListEquals(float[] array, params float[] elements)
    {
        AssertEquals(elements.Length, array.Length);
        DummyArrays.Sort(array);
        DummyArrays.Sort(elements);
        AssertArrayEquals(elements, array);
    }

    private static void AssertEquals(float f1, float f2)
    {
        AssertEquals(f1, f2, 0F);
    }

    private static void AssertArrayEquals(float[] f1, float[] f2)
    {
        AssertArrayEquals(f1, f2, 0F);
    }
}
