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
public class TestCharObjectHashMap : LuceneTestCase
{
    private readonly char keyE = 0;
    private readonly char key1 = Cast(1);
    private readonly char key2 = Cast(2);
    private readonly char key3 = Cast(3);
    private readonly char key4 = Cast(4);
    /// <summary>
    /// Convert to target type from an integer used to test stuff.
    /// </summary>
    private char Cast(int v)
    {
        return (char)(('a' + v));
    }

    /// <summary>
    /// Create a new array of a given type and copy the arguments to this array.
    /// </summary>
    private char[] NewArray(params char[] elements)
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
    private static void AssertSortedListEquals(char[] array, params char[] elements)
    {
        AssertEquals(elements.Length, array.Length);
        DummyArrays.Sort(array);
        DummyArrays.Sort(elements);
        AssertArrayEquals(elements, array);
    }

    /// <summary>
    /// Check if the array's content is identical to a given sequence of elements.
    /// </summary>
    private static void AssertSortedListEquals(object[] array, params object[] elements)
    {
        AssertEquals(elements.Length, array.Length);
        DummyArrays.Sort(array);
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
    private CharObjectHashMap<object> map = NewInstance();
    private CharObjectHashMap NewInstance()
    {
        return new CharObjectHashMap();
    }

    [After]
    public virtual void CheckEmptySlotsUninitialized()
    {
        if (map != null)
        {
            int occupied = 0;
            for (int i = 0; i <= map.mask; i++)
            {
                if (((map.keys[i]) == 0))
                {
                }
                else
                {
                    occupied++;
                }
            }

            AssertEquals(occupied, map.assigned);
            if (!map.hasEmptyKey)
            {
            }
        }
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
    private object[] NewvArray(params object[] elements)
    {
        return elements;
    }

    private void AssertSameMap(CharObjectHashMap<object> c1, CharObjectHashMap<object> c2)
    {
        AssertEquals(c1.Count, c2.Count);
        foreach (CharObjectHashMap.CharObjectCursor entry in c1)
        {
            AssertTrue(c2.ContainsKey(entry.key));
            AssertEquals(entry.value, c2[entry.key]);
        }
    }

    /* */
    [Test]
    public virtual void TestEnsureCapacity()
    {
        AtomicInt32 expands = new AtomicInt32();
        CharObjectHashMap map = new AnonymousCharObjectHashMap(0, expands);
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

    private sealed class AnonymousCharObjectHashMap : CharObjectHashMap
    {
        protected void AllocateBuffers(int arraySize)
        {
            base.AllocateBuffers(arraySize);
            expands.IncrementAndGet();
        }

        private readonly object arg1;
        private readonly AtomicInt32 expands;
        public AnonymousCharObjectHashMap(object arg1, AtomicInt32 expands) : base(arg1)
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
        foreach (CharObjectHashMap.CharObjectCursor c in map)
        {
            AssertTrue(map.IndexExists(c.index));
            AssertEquals(c.value, map.IndexGet(c.index));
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
        AssertEquals(value1, map.IndexGet(map.IndexOf(keyE)));
        AssertEquals(value2, map.IndexGet(map.IndexOf(key1)));
        ExpectThrows(typeof(InvalidOperationException), (() =>
        {
            map.IndexGet(map.IndexOf(key2));
        }));
        AssertEquals(value1, map.IndexReplace(map.IndexOf(keyE), value3));
        AssertEquals(value2, map.IndexReplace(map.IndexOf(key1), value4));
        AssertEquals(value3, map.IndexGet(map.IndexOf(keyE)));
        AssertEquals(value4, map.IndexGet(map.IndexOf(key1)));
        map.IndexInsert(map.IndexOf(key2), key2, value1);
        AssertEquals(value1, map.IndexGet(map.IndexOf(key2)));
        AssertEquals(3, map.Count);
        AssertEquals(value3, map.IndexRemove(map.IndexOf(keyE)));
        AssertEquals(2, map.Count);
        AssertEquals(value1, map.IndexRemove(map.IndexOf(key2)));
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
        AssertSameMap(map, new CharObjectHashMap(map));
    }

    /* */
    [Test]
    public virtual void TestFromArrays()
    {
        map.Put(key1, value1);
        map.Put(key2, value2);
        map.Put(key3, value3);
        CharObjectHashMap map2 = CharObjectHashMap.From(NewArray(key1, key2, key3), NewvArray(value1, value2, value3));
        AssertSameMap(map, map2);
    }

    [Test]
    public virtual void TestGetOrDefault()
    {
        map.Put(key2, value2);
        AssertTrue(map.ContainsKey(key2));
        map.Put(key1, value1);
        AssertEquals(value1, map.GetOrDefault(key1, value3));
        AssertEquals(value3, map.GetOrDefault(key3, value3));
        map.Remove(key1);
        AssertEquals(value3, map.GetOrDefault(key1, value3));
    }

    /* */
    [Test]
    public virtual void TestPut()
    {
        map.Put(key1, value1);
        AssertTrue(map.ContainsKey(key1));
        AssertEquals(value1, map[key1]);
    }

    /* */
    [Test]
    public virtual void TestNullValue()
    {
        map.Put(key1, null);
        AssertTrue(map.ContainsKey(key1));
        AssertNull(map[key1]);
    }

    [Test]
    public virtual void TestPutOverExistingKey()
    {
        map.Put(key1, value1);
        AssertEquals(value1, map.Put(key1, value3));
        AssertEquals(value3, map[key1]);
        AssertEquals(value3, map.Put(key1, null));
        AssertTrue(map.ContainsKey(key1));
        AssertNull(map[key1]);
        AssertNull(map.Put(key1, value1));
        AssertEquals(value1, map[key1]);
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
        CharObjectHashMap map2 = NewInstance();
        map2.Put(key2, value2);
        map2.Put(keyE, value1);
        // One new key (keyE).
        AssertEquals(1, map.PutAll(map2));
        // Assert the value under key2 has been replaced.
        AssertEquals(value2, map[key2]);
        // And key3 has been added.
        AssertEquals(value1, map[keyE]);
        AssertEquals(3, map.Count);
    }

    /* */
    [Test]
    public virtual void TestPutIfAbsent()
    {
        AssertTrue(map.PutIfAbsent(key1, value1));
        AssertFalse(map.PutIfAbsent(key1, value2));
        AssertEquals(value1, map[key1]);
    }

    /* */
    [Test]
    public virtual void TestRemove()
    {
        map.Put(key1, value1);
        AssertEquals(value1, map.Remove(key1));
        AssertEquals(null, map.Remove(key1));
        AssertEquals(0, map.Count);
        // These are internals, but perhaps worth asserting too.
        AssertEquals(0, map.assigned);
    }

    /* */
    [Test]
    public virtual void TestEmptyKey()
    {
        char empty = 0;
        map.Put(empty, value1);
        AssertEquals(1, map.Count);
        AssertEquals(false, map.IsEmpty());
        AssertEquals(value1, map[empty]);
        AssertEquals(value1, map.GetOrDefault(empty, value2));
        AssertEquals(true, map.GetEnumerator().HasNext());
        AssertEquals(empty, map.GetEnumerator().Next().key);
        AssertEquals(value1, map.GetEnumerator().Next().value);
        map.Remove(empty);
        AssertEquals(null, map[empty]);
        AssertEquals(0, map.Count);
        map.Put(empty, null);
        AssertEquals(1, map.Count);
        AssertTrue(map.ContainsKey(empty));
        AssertNull(map[empty]);
        map.Remove(empty);
        AssertEquals(0, map.Count);
        AssertFalse(map.ContainsKey(empty));
        AssertNull(map[empty]);
        AssertEquals(null, map.Put(empty, value1));
        AssertEquals(value1, map.Put(empty, value2));
        map.Clear();
        AssertFalse(map.IndexExists(map.IndexOf(empty)));
        AssertEquals(null, map.Put(empty, value1));
        map.Clear();
        AssertEquals(null, map.Remove(empty));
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
        foreach (CharCursor c in map.Keys())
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
        AssertEquals(null, map.Put(key1, value1));
        AssertEquals(null, map.Remove(key2));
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
        foreach (CharObjectHashMap.CharObjectCursor cursor in map)
        {
            count++;
            AssertTrue(map.ContainsKey(cursor.key));
            AssertEquals(cursor.value, map[cursor.key]);
            AssertEquals(cursor.value, map.values[cursor.index]);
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
        map = new AnonymousCharObjectHashMap1(elements, 1F, reallocations);
        int reallocationsBefore = reallocations.Get();
        AssertEquals(reallocationsBefore, 1);
        for (int i = 1; i <= elements; i++)
        {
            map.Put(Cast(i), value1);
        }

        // Non-existent key.
        char outOfSet = Cast(elements + 1);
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

    private sealed class AnonymousCharObjectHashMap1 : CharObjectHashMap
    {
        protected double VerifyLoadFactor(double loadFactor)
        {
            // Skip load factor sanity range checking.
            return loadFactor;
        }

        protected void AllocateBuffers(int arraySize)
        {
            base.AllocateBuffers(arraySize);
            reallocations.IncrementAndGet();
        }

        private readonly object elements;
        private readonly object arg1;
        private readonly AtomicInt32 reallocations;
        public AnonymousCharObjectHashMap1(object elements, object arg1, AtomicInt32 reallocations) : base(elements, arg1)
        {
            this.elements = elements;
            this.reallocations = reallocations;
        }
    }

    [Test]
    public virtual void TestHashCodeEquals()
    {
        CharObjectHashMap l0 = NewInstance();
        AssertEquals(0, l0.GetHashCode());
        AssertEquals(l0, NewInstance());
        CharObjectHashMap l1 = CharObjectHashMap.From(NewArray(key1, key2, key3), NewvArray(value1, value2, value3));
        CharObjectHashMap l2 = CharObjectHashMap.From(NewArray(key2, key1, key3), NewvArray(value2, value1, value3));
        CharObjectHashMap l3 = CharObjectHashMap.From(NewArray(key1, key2), NewvArray(value2, value1));
        AssertEquals(l1.GetHashCode(), l2.GetHashCode());
        AssertEquals(l1, l2);
        AssertFalse(l1.Equals(l3));
        AssertFalse(l2.Equals(l3));
    }

    [Test]
    public virtual void TestBug_HPPC37()
    {
        CharObjectHashMap l1 = CharObjectHashMap.From(NewArray(key1), NewvArray(value1));
        CharObjectHashMap l2 = CharObjectHashMap.From(NewArray(key2), NewvArray(value1));
        AssertFalse(l1.Equals(l2));
        AssertFalse(l2.Equals(l1));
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
                char key = Cast(rnd.NextInt(size));
                if (rnd.NextInt(50) == 0)
                {
                    key = 0;
                }

                int value = Vcast(rnd.NextInt());
                if (rnd.NextBoolean())
                {
                    object previousValue;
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
                            previousValue = null;
                        }
                    }
                    else
                    {
                        previousValue = map.Put(key, value);
                    }

                    AssertEquals(other.Put(key, value), previousValue);
                    AssertEquals(value, map[key]);
                    AssertEquals(value, map.IndexGet(map.IndexOf(key)));
                    AssertTrue(map.ContainsKey(key));
                    AssertTrue(map.IndexExists(map.IndexOf(key)));
                }
                else
                {
                    AssertEquals(other.ContainsKey(key), map.ContainsKey(key));
                    object previousValue = map.ContainsKey(key) && rnd.NextBoolean() ? map.IndexRemove(map.IndexOf(key)) : map.Remove(key);
                    AssertEquals(other.Remove(key), previousValue);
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
        CharObjectHashMap cloned = map.Clone();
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
        foreach (ObjectCursor c in map.Values())
        {
            AssertEquals(map.values[c.index], c.value);
            counted++;
        }

        AssertEquals(counted, map.Count);
    }

    /* */
    [Test]
    public virtual void TestEqualsSameClass()
    {
        CharObjectHashMap l1 = NewInstance();
        l1.Put(key1, value0);
        l1.Put(key2, value1);
        l1.Put(key3, value2);
        CharObjectHashMap l2 = new CharObjectHashMap(l1);
        l2.PutAll(l1);
        CharObjectHashMap l3 = new CharObjectHashMap(l2);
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
        CharObjectHashMap l1 = NewInstance();
        l1.Put(key1, value0);
        l1.Put(key2, value1);
        l1.Put(key3, value2);
        CharObjectHashMap l2 = new Sub();
        l2.PutAll(l1);
        l2.Put(key4, value3);
        CharObjectHashMap l3 = new Sub();
        l3.PutAll(l2);
        AssertNotEquals(l1, l2);
        AssertEquals(l3.GetHashCode(), l2.GetHashCode());
        AssertEquals(l3, l2);
    }

    internal class Sub : CharObjectHashMap
    {
    }
}
