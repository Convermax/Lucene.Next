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
public class TestLongFloatHashMap : LuceneTestCase
{
    private readonly long keyE = 0;
    private readonly long key1 = Cast(1);
    private readonly long key2 = Cast(2);
    private readonly long key3 = Cast(3);
    private readonly long key4 = Cast(4);
    /// <summary>
    /// Convert to target type from an integer used to test stuff.
    /// </summary>
    private long Cast(int v)
    {
        return v;
    }

    /// <summary>
    /// Create a new array of a given type and copy the arguments to this array.
    /// </summary>
    private long[] NewArray(params long[] elements)
    {
        return elements;
    }

    private static int RandomIntBetween(int min, int max)
    {
        return min + Random().NextInt(max + 1 - min);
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

    private readonly int value0 = Vcast(0);
    private readonly int value1 = Vcast(1);
    private readonly int value2 = Vcast(2);
    private readonly int value3 = Vcast(3);
    private readonly int value4 = Vcast(4);
    /// <summary>
    /// Per-test fresh initialized instance.
    /// </summary>
    private LongFloatHashMap map = NewInstance();
    private LongFloatHashMap NewInstance()
    {
        return new LongFloatHashMap();
    }

    /// <summary>
    /// Convert to target type from an integer used to test stuff.
    /// </summary>
    private int Vcast(int value)
    {
        return value;
    }

    /// <summary>
    /// Create a new array of a given type and copy the arguments to this array.
    /// </summary>
     /*  */
    private float[] NewvArray(params int[] elements)
    {
        float[] v = new float[elements.Length];
        for (int i = 0; i < elements.Length; i++)
        {
            v[i] = elements[i];
        }

        return v;
    }

    private void AssertSameMap(LongFloatHashMap c1, LongFloatHashMap c2)
    {
        AssertEquals(c1.Count, c2.Count);
        foreach (LongFloatHashMap.LongFloatCursor entry in c1)
        {
            AssertTrue(c2.ContainsKey(entry.key));
            AssertEquals2(entry.value, c2[entry.key]);
        }
    }

    private static void AssertEquals2(float v1, float v2)
    {
        AssertEquals(v1, v2, 0F);
    }

    private static void AssertArrayEquals(float[] v1, float[] v2)
    {
        AssertArrayEquals(v1, v2, 0F);
    }

    /* */
    [Test]
    public virtual void TestEnsureCapacity()
    {
        AtomicInt32 expands = new AtomicInt32();
        LongFloatHashMap map = new AnonymousLongFloatHashMap(0, expands);
        // Add some elements.
        int max = Rarely() ? 0 : RandomIntBetween(0, 250);
        for (int i = 0; i < max; i++)
        {
            map.Put(Cast(i), value0);
        }

        int additions = RandomIntBetween(max, max + 5000);
        map.EnsureCapacity(additions + map.Count());
        int before = expands.Get();
        for (int i = 0; i < additions; i++)
        {
            map.Put(Cast(i), value0);
        }

        AssertEquals(before, expands.Get());
    }

    private sealed class AnonymousLongFloatHashMap : LongFloatHashMap
    {
        protected override void AllocateBuffers(int arraySize)
        {
            base.AllocateBuffers(arraySize);
            expands.IncrementAndGet();
        }

        private readonly object arg1;
        private readonly AtomicInt32 expands;
        public AnonymousLongFloatHashMap(object arg1, AtomicInt32 expands) : base(arg1)
        {
            this.expands = expands;
        }
    }

    [Test]
    public virtual void TestCursorIndexIsValid()
    {
        map.Put(keyE, value1);
        map.Put(key1, value2);
        map.Put(key2, value3);
        foreach (LongFloatHashMap.LongFloatCursor c in map)
        {
            AssertTrue(map.IndexExists(c.index));
            AssertEquals2(c.value, map.IndexGet(c.index));
        }
    }

    [Test]
    public virtual void TestIndexMethods()
    {
        map.Put(keyE, value1);
        map.Put(key1, value2);
        AssertTrue(map.IndexOf(keyE) >= 0);
        AssertTrue(map.IndexOf(key1) >= 0);
        AssertTrue(map.IndexOf(key2) < 0);
        AssertTrue(map.IndexExists(map.IndexOf(keyE)));
        AssertTrue(map.IndexExists(map.IndexOf(key1)));
        AssertFalse(map.IndexExists(map.IndexOf(key2)));
        AssertEquals2(value1, map.IndexGet(map.IndexOf(keyE)));
        AssertEquals2(value2, map.IndexGet(map.IndexOf(key1)));
        ExpectThrows(typeof(InvalidOperationException), (() =>
        {
            map.IndexGet(map.IndexOf(key2));
        }));
        AssertEquals2(value1, map.IndexReplace(map.IndexOf(keyE), value3));
        AssertEquals2(value2, map.IndexReplace(map.IndexOf(key1), value4));
        AssertEquals2(value3, map.IndexGet(map.IndexOf(keyE)));
        AssertEquals2(value4, map.IndexGet(map.IndexOf(key1)));
        map.IndexInsert(map.IndexOf(key2), key2, value1);
        AssertEquals2(value1, map.IndexGet(map.IndexOf(key2)));
        AssertEquals(3, map.Count);
        AssertEquals2(value3, map.IndexRemove(map.IndexOf(keyE)));
        AssertEquals(2, map.Count);
        AssertEquals2(value1, map.IndexRemove(map.IndexOf(key2)));
        AssertEquals(1, map.Count);
        AssertTrue(map.IndexOf(keyE) < 0);
        AssertTrue(map.IndexOf(key1) >= 0);
        AssertTrue(map.IndexOf(key2) < 0);
    }

    /* */
    [Test]
    public virtual void TestCloningConstructor()
    {
        map.Put(key1, value1);
        map.Put(key2, value2);
        map.Put(key3, value3);
        AssertSameMap(map, new LongFloatHashMap(map));
    }

    /* */
    [Test]
    public virtual void TestFromArrays()
    {
        map.Put(key1, value1);
        map.Put(key2, value2);
        map.Put(key3, value3);
        LongFloatHashMap map2 = LongFloatHashMap.From(NewArray(key1, key2, key3), NewvArray(value1, value2, value3));
        AssertSameMap(map, map2);
    }

    [Test]
    public virtual void TestGetOrDefault()
    {
        map.Put(key2, value2);
        AssertTrue(map.ContainsKey(key2));
        map.Put(key1, value1);
        AssertEquals2(value1, map.GetOrDefault(key1, value3));
        AssertEquals2(value3, map.GetOrDefault(key3, value3));
        map.Remove(key1);
        AssertEquals2(value3, map.GetOrDefault(key1, value3));
    }

    /* */
    [Test]
    public virtual void TestPut()
    {
        map.Put(key1, value1);
        AssertTrue(map.ContainsKey(key1));
        AssertEquals2(value1, map[key1]);
    }

    /* */
    [Test]
    public virtual void TestPutOverExistingKey()
    {
        map.Put(key1, value1);
        AssertEquals2(value1, map.Put(key1, value3));
        AssertEquals2(value3, map[key1]);
    }

    /* */
    [Test]
    public virtual void TestPutWithExpansions()
    {
        int COUNT = 10000;
        Random rnd = new Random(Random().NextLong());
        HashSet<object> values = new HashSet<object>();
        for (int i = 0; i < COUNT; i++)
        {
            int v = rnd.NextInt();
            bool hadKey = values.Contains(Cast(v));
            values.Add(Cast(v));
            AssertEquals(hadKey, map.ContainsKey(Cast(v)));
            map.Put(Cast(v), Vcast(v));
            AssertEquals(values.Count, map.Count);
        }

        AssertEquals(values.Count, map.Count);
    }

    /* */
    [Test]
    public virtual void TestPutAll()
    {
        map.Put(key1, value1);
        map.Put(key2, value1);
        LongFloatHashMap map2 = NewInstance();
        map2.Put(key2, value2);
        map2.Put(keyE, value1);
        // One new key (keyE).
        AssertEquals(1, map.PutAll(map2));
        // Assert the value under key2 has been replaced.
        AssertEquals2(value2, map[key2]);
        // And key3 has been added.
        AssertEquals2(value1, map[keyE]);
        AssertEquals(3, map.Count);
    }

    /* */
    [Test]
    public virtual void TestPutIfAbsent()
    {
        AssertTrue(map.PutIfAbsent(key1, value1));
        AssertFalse(map.PutIfAbsent(key1, value2));
        AssertEquals2(value1, map[key1]);
    }

    [Test]
    public virtual void TestPutOrAdd()
    {
        AssertEquals2(value1, map.PutOrAdd(key1, value1, value2));
        AssertEquals2(value3, map.PutOrAdd(key1, value1, value2));
    }

    [Test]
    public virtual void TestAddTo()
    {
        AssertEquals2(value1, map.AddTo(key1, value1));
        AssertEquals2(value3, map.AddTo(key1, value2));
    }

    /* */
    [Test]
    public virtual void TestRemove()
    {
        map.Put(key1, value1);
        AssertEquals2(value1, map.Remove(key1));
        AssertEquals2(0, map.Remove(key1));
        AssertEquals(0, map.Count);
        // These are internals, but perhaps worth asserting too.
        AssertEquals(0, map.assigned);
    }

    /* */
    [Test]
    public virtual void TestEmptyKey()
    {
        int empty = 0;
        map.Put(empty, value1);
        AssertEquals(1, map.Count);
        AssertFalse(map.IsEmpty());
        AssertEquals2(value1, map[empty]);
        AssertEquals2(value1, map.GetOrDefault(empty, value2));
        AssertTrue(map.GetEnumerator().HasNext());
        AssertEquals(empty, map.GetEnumerator().Next().key);
        AssertEquals2(value1, map.GetEnumerator().Next().value);
        map.Remove(empty);
        AssertEquals2(0, map[empty]);
        AssertEquals(0, map.Count);
        AssertEquals2(0, map.Put(empty, value1));
        AssertEquals2(value1, map.Put(empty, value2));
        map.Clear();
        AssertFalse(map.IndexExists(map.IndexOf(empty)));
        AssertEquals2(0, map.Put(empty, value1));
        map.Clear();
        AssertEquals2(0, map.Remove(empty));
    }

    /* */
    [Test]
    public virtual void TestMapKeySet()
    {
        map.Put(key1, value3);
        map.Put(key2, value2);
        map.Put(key3, value1);
        AssertSortedListEquals(map.Keys().ToArray(), key1, key2, key3);
    }

    /* */
    [Test]
    public virtual void TestMapKeySetIterator()
    {
        map.Put(key1, value3);
        map.Put(key2, value2);
        map.Put(key3, value1);
        int counted = 0;
        foreach (LongCursor c in map.Keys())
        {
            AssertEquals(map.keys[c.index], c.value);
            counted++;
        }

        AssertEquals(counted, map.Count);
    }

    /* */
    [Test]
    public virtual void TestClear()
    {
        map.Put(key1, value1);
        map.Put(key2, value1);
        map.Clear();
        AssertEquals(0, map.Count);
        // These are internals, but perhaps worth asserting too.
        AssertEquals(0, map.assigned);
        // Check values are cleared.
        AssertEquals2(0, map.Put(key1, value1));
        AssertEquals2(0, map.Remove(key2));
        map.Clear();
        // Check if the map behaves properly upon subsequent use.
        TestPutWithExpansions();
    }

    /* */
    [Test]
    public virtual void TestRelease()
    {
        map.Put(key1, value1);
        map.Put(key2, value1);
        map.Release();
        AssertEquals(0, map.Count);
        // These are internals, but perhaps worth asserting too.
        AssertEquals(0, map.assigned);
        // Check if the map behaves properly upon subsequent use.
        TestPutWithExpansions();
    }

    /* */
    [Test]
    public virtual void TestIterable()
    {
        map.Put(key1, value1);
        map.Put(key2, value2);
        map.Put(key3, value3);
        map.Remove(key2);
        int count = 0;
        foreach (LongFloatHashMap.LongFloatCursor cursor in map)
        {
            count++;
            AssertTrue(map.ContainsKey(cursor.key));
            AssertEquals2(cursor.value, map[cursor.key]);
            AssertEquals2(cursor.value, map.values[cursor.index]);
            AssertEquals(cursor.key, map.keys[cursor.index]);
        }

        AssertEquals(count, map.Count);
        map.Clear();
        AssertFalse(map.GetEnumerator().HasNext());
    }

    /* */
    [Test]
    public virtual void TestBug_HPPC73_FullCapacityGet()
    {
        AtomicInt32 reallocations = new AtomicInt32();
        int elements = 0x7F;
        map = new AnonymousLongFloatHashMap1(elements, 1F, reallocations);
        int reallocationsBefore = reallocations.Get();
        AssertEquals(reallocationsBefore, 1);
        for (int i = 1; i <= elements; i++)
        {
            map.Put(Cast(i), value1);
        }

        // Non-existent key.
        long outOfSet = Cast(elements + 1);
        map.Remove(outOfSet);
        AssertFalse(map.ContainsKey(outOfSet));
        AssertEquals(reallocationsBefore, reallocations.Get());
        // Should not expand because we're replacing an existing element.
        map.Put(key1, value2);
        AssertEquals(reallocationsBefore, reallocations.Get());
        // Remove from a full map.
        map.Remove(key1);
        AssertEquals(reallocationsBefore, reallocations.Get());
        map.Put(key1, value2);
        // Check expand on "last slot of a full map" condition.
        map.Put(outOfSet, value1);
        AssertEquals(reallocationsBefore + 1, reallocations.Get());
    }

    private sealed class AnonymousLongFloatHashMap1 : LongFloatHashMap
    {
        protected override double VerifyLoadFactor(double loadFactor)
        {
            // Skip load factor sanity range checking.
            return loadFactor;
        }

        protected override void AllocateBuffers(int arraySize)
        {
            base.AllocateBuffers(arraySize);
            reallocations.IncrementAndGet();
        }

        private readonly int elements;
        private readonly double loadFactor;
        private readonly AtomicInt32 reallocations;
        public AnonymousLongFloatHashMap1(int elements, double loadFactor, AtomicInt32 reallocations) : base(elements, loadFactor)
        {
            this.elements = elements;
            this.reallocations = reallocations;
        }
    }

    [Test]
    public virtual void TestHashCodeEquals()
    {
        LongFloatHashMap l0 = NewInstance();
        AssertEquals(0, l0.GetHashCode());
        AssertEquals(l0, NewInstance());
        LongFloatHashMap l1 = LongFloatHashMap.From(NewArray(key1, key2, key3), NewvArray(value1, value2, value3));
        LongFloatHashMap l2 = LongFloatHashMap.From(NewArray(key2, key1, key3), NewvArray(value2, value1, value3));
        LongFloatHashMap l3 = LongFloatHashMap.From(NewArray(key1, key2), NewvArray(value2, value1));
        AssertEquals(l1.GetHashCode(), l2.GetHashCode());
        AssertEquals(l1, l2);
        AssertNotEquals(l1, l3);
        AssertNotEquals(l2, l3);
    }

    [Test]
    public virtual void TestBug_HPPC37()
    {
        LongFloatHashMap l1 = LongFloatHashMap.From(NewArray(key1), NewvArray(value1));
        LongFloatHashMap l2 = LongFloatHashMap.From(NewArray(key2), NewvArray(value1));
        AssertNotEquals(l1, l2);
        AssertNotEquals(l2, l1);
    }

    /// <summary>
    /// Runs random insertions/deletions/clearing and compares the results against {@link HashMap}.
    /// </summary>
    [Test]
    public virtual void TestAgainstHashMap()
    {
        Random rnd = RandomizedTest.GetRandom();
        Dictionary other = new Dictionary();
        for (int size = 1000; size < 20000; size += 4000)
        {
            other.Clear();
            map.Clear();
            for (int round = 0; round < size * 20; round++)
            {
                long key = Cast(rnd.NextInt(size));
                if (rnd.NextInt(50) == 0)
                {
                    key = 0;
                }

                float value = Vcast(rnd.NextInt());
                bool hadOldValue = map.ContainsKey(key);
                if (rnd.NextBoolean())
                {
                    float previousValue;
                    if (rnd.NextBoolean())
                    {
                        int index = map.IndexOf(key);
                        if (map.IndexExists(index))
                        {
                            previousValue = map.IndexReplace(index, value);
                        }
                        else
                        {
                            map.IndexInsert(index, key, value);
                            previousValue = 0;
                        }
                    }
                    else
                    {
                        previousValue = map.Put(key, value);
                    }

                    AssertEquals(other.Put(key, value), ((previousValue) == 0) && !hadOldValue ? null : previousValue);
                    AssertEquals2(value, map[key]);
                    AssertEquals2(value, map.IndexGet(map.IndexOf(key)));
                    AssertTrue(map.ContainsKey(key));
                    AssertTrue(map.IndexExists(map.IndexOf(key)));
                }
                else
                {
                    AssertEquals(other.ContainsKey(key), map.ContainsKey(key));
                    float previousValue = map.ContainsKey(key) && rnd.NextBoolean() ? map.IndexRemove(map.IndexOf(key)) : map.Remove(key);
                    AssertEquals(other.Remove(key), ((previousValue) == 0) && !hadOldValue ? null : previousValue);
                }

                AssertEquals(other.Count, map.Count);
            }
        }
    }

    /*
     *
     */
    [Test]
    public virtual void TestClone()
    {
        this.map.Put(key1, value1);
        this.map.Put(key2, value2);
        this.map.Put(key3, value3);
        LongFloatHashMap cloned = map.Clone();
        cloned.Remove(key1);
        AssertSortedListEquals(map.Keys().ToArray(), key1, key2, key3);
        AssertSortedListEquals(cloned.Keys().ToArray(), key2, key3);
    }

    /* */
    [Test]
    public virtual void TestMapValues()
    {
        map.Put(key1, value3);
        map.Put(key2, value2);
        map.Put(key3, value1);
        AssertSortedListEquals(map.Values().ToArray(), value1, value2, value3);
        map.Clear();
        map.Put(key1, value1);
        map.Put(key2, value2);
        map.Put(key3, value2);
        AssertSortedListEquals(map.Values().ToArray(), value1, value2, value2);
    }

    /* */
    [Test]
    public virtual void TestMapValuesIterator()
    {
        map.Put(key1, value3);
        map.Put(key2, value2);
        map.Put(key3, value1);
        int counted = 0;
        foreach (FloatCursor c in map.Values())
        {
            AssertEquals2(map.values[c.index], c.value);
            counted++;
        }

        AssertEquals(counted, map.Count);
    }

    /* */
    [Test]
    public virtual void TestEqualsSameClass()
    {
        LongFloatHashMap l1 = NewInstance();
        l1.Put(key1, value0);
        l1.Put(key2, value1);
        l1.Put(key3, value2);
        LongFloatHashMap l2 = new LongFloatHashMap(l1);
        l2.PutAll(l1);
        LongFloatHashMap l3 = new LongFloatHashMap(l2);
        l3.PutAll(l2);
        l3.Put(key4, value0);
        AssertEquals(l2, l1);
        AssertEquals(l2.GetHashCode(), l1.GetHashCode());
        AssertNotEquals(l1, l3);
    }

    /* */
    [Test]
    public virtual void TestEqualsSubClass()
    {
        LongFloatHashMap l1 = NewInstance();
        l1.Put(key1, value0);
        l1.Put(key2, value1);
        l1.Put(key3, value2);
        LongFloatHashMap l2 = new Sub();
        l2.PutAll(l1);
        l2.Put(key4, value3);
        LongFloatHashMap l3 = new Sub();
        l3.PutAll(l2);
        AssertNotEquals(l1, l2);
        AssertEquals(l3.GetHashCode(), l2.GetHashCode());
        AssertEquals(l3, l2);
    }

    internal class Sub : LongFloatHashMap
    {
    }
}
