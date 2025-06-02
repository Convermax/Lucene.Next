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
public class TestCharHashSet : LuceneTestCase
{
    private static readonly char EMPTY_KEY = (char)(0);
    private readonly char keyE = 0;
    private readonly char key1 = Cast(1);
    private readonly char key2 = Cast(2);
    private readonly char key3 = Cast(3);
    private readonly char key4 = Cast(4);
    /// <summary>
    /// Per-test fresh initialized instance.
    /// </summary>
    private CharHashSet set;
    /// <summary>
    /// Convert to target type from an integer used to test stuff.
    /// </summary>
    private static char Cast(int v)
    {
        return (char)(('a' + v));
    }

    [Before]
    public virtual void Initialize()
    {
        set = new CharHashSet();
    }

    [Test]
    public virtual void TestAddAllViaInterface()
    {
        set.AddAll(key1, key2);
        CharHashSet iface = new CharHashSet();
        iface.Clear();
        iface.AddAll(set);
        MatcherAssert.AssertThat(Set(iface.ToArray()), Is(EqualTo(Set(key1, key2))));
    }

    [Test]
    public virtual void TestIndexMethods()
    {
        set.Add(keyE);
        set.Add(key1);
        MatcherAssert.AssertThat(set.IndexOf(keyE), Is(GreaterThanOrEqualTo(0)));
        MatcherAssert.AssertThat(set.IndexOf(key1), Is(GreaterThanOrEqualTo(0)));
        MatcherAssert.AssertThat(set.IndexOf(key2), Is(LessThan(0)));
        MatcherAssert.AssertThat(set.IndexExists(set.IndexOf(keyE)), Is(true));
        MatcherAssert.AssertThat(set.IndexExists(set.IndexOf(key1)), Is(true));
        MatcherAssert.AssertThat(set.IndexExists(set.IndexOf(key2)), Is(false));
        MatcherAssert.AssertThat(set.IndexGet(set.IndexOf(keyE)), Is(EqualTo(keyE)));
        MatcherAssert.AssertThat(set.IndexGet(set.IndexOf(key1)), Is(EqualTo(key1)));
        ExpectThrows(typeof(InvalidOperationException), (() =>
        {
            set.IndexGet(set.IndexOf(key2));
        }));
        MatcherAssert.AssertThat(set.IndexReplace(set.IndexOf(keyE), keyE), Is(EqualTo(keyE)));
        MatcherAssert.AssertThat(set.IndexReplace(set.IndexOf(key1), key1), Is(EqualTo(key1)));
        set.IndexInsert(set.IndexOf(key2), key2);
        MatcherAssert.AssertThat(set.IndexGet(set.IndexOf(key2)), Is(EqualTo(key2)));
        MatcherAssert.AssertThat(set.Count, Is(EqualTo(3)));
        set.IndexRemove(set.IndexOf(keyE));
        MatcherAssert.AssertThat(set.Count, Is(EqualTo(2)));
        set.IndexRemove(set.IndexOf(key2));
        MatcherAssert.AssertThat(set.Count, Is(EqualTo(1)));
        MatcherAssert.AssertThat(set.IndexOf(keyE), Is(LessThan(0)));
        MatcherAssert.AssertThat(set.IndexOf(key1), Is(GreaterThanOrEqualTo(0)));
        MatcherAssert.AssertThat(set.IndexOf(key2), Is(LessThan(0)));
    }

    [Test]
    public virtual void TestCursorIndexIsValid()
    {
        set.Add(keyE);
        set.Add(key1);
        set.Add(key2);
        foreach (CharCursor c in set)
        {
            MatcherAssert.AssertThat(set.IndexExists(c.index), Is(true));
            MatcherAssert.AssertThat(set.IndexGet(c.index), Is(EqualTo(c.value)));
        }
    }

    [Test]
    public virtual void TestEmptyKey()
    {
        CharHashSet set = new CharHashSet();
        bool b = set.Add(EMPTY_KEY);
        MatcherAssert.AssertThat(b, Is(true));
        MatcherAssert.AssertThat(set.Add(EMPTY_KEY), Is(false));
        MatcherAssert.AssertThat(set.Count, Is(EqualTo(1)));
        MatcherAssert.AssertThat(set.IsEmpty(), Is(false));
        MatcherAssert.AssertThat(Set(set.ToArray()), Is(EqualTo(Set(EMPTY_KEY))));
        MatcherAssert.AssertThat(set.Contains(EMPTY_KEY), Is(true));
        int index = set.IndexOf(EMPTY_KEY);
        MatcherAssert.AssertThat(set.IndexExists(index), Is(true));
        MatcherAssert.AssertThat(set.IndexGet(index), Is(EqualTo(EMPTY_KEY)));
        MatcherAssert.AssertThat(set.IndexReplace(index, EMPTY_KEY), Is(EqualTo(EMPTY_KEY)));
        if (Random().NextBoolean())
        {
            b = set.Remove(EMPTY_KEY);
            MatcherAssert.AssertThat(b, Is(true));
        }
        else
        {
            set.IndexRemove(index);
        }

        MatcherAssert.AssertThat(set.Count, Is(EqualTo(0)));
        MatcherAssert.AssertThat(set.IsEmpty(), Is(true));
        MatcherAssert.AssertThat(Set(set.ToArray()), Is(Empty()));
        MatcherAssert.AssertThat(set.Contains(EMPTY_KEY), Is(false));
        index = set.IndexOf(EMPTY_KEY);
        MatcherAssert.AssertThat(set.IndexExists(index), Is(false));
        set.IndexInsert(index, EMPTY_KEY);
        set.Add(key1);
        MatcherAssert.AssertThat(set.Count, Is(EqualTo(2)));
        MatcherAssert.AssertThat(set.Contains(EMPTY_KEY), Is(true));
        index = set.IndexOf(EMPTY_KEY);
        MatcherAssert.AssertThat(set.IndexExists(index), Is(true));
        MatcherAssert.AssertThat(set.IndexGet(index), Is(EqualTo(EMPTY_KEY)));
    }

    [Test]
    public virtual void TestEnsureCapacity()
    {
        AtomicInt32 expands = new AtomicInt32();
        CharHashSet set = new AnonymousCharHashSet(0, expands);
        // Add some elements.
        int max = Rarely() ? 0 : RandomIntBetween(0, 250);
        for (int i = 0; i < max; i++)
        {
            set.Add(Cast(i));
        }

        int additions = RandomIntBetween(max, max + 5000);
        set.EnsureCapacity(additions + set.Count());
        int before = expands.Get();
        for (int i = 0; i < additions; i++)
        {
            set.Add(Cast(i));
        }

        AssertEquals(before, expands.Get());
    }

    private sealed class AnonymousCharHashSet : CharHashSet
    {
        protected override void AllocateBuffers(int arraySize)
        {
            base.AllocateBuffers(arraySize);
            expands.IncrementAndGet();
        }

        private readonly object arg1;
        private readonly AtomicInt32 expands;
        public AnonymousCharHashSet(object arg1, AtomicInt32 expands) : base(arg1)
        {
            this.expands = expands;
        }
    }

    [Test]
    public virtual void TestInitiallyEmpty()
    {
        AssertEquals(0, set.Count);
    }

    [Test]
    public virtual void TestAdd()
    {
        AssertTrue(set.Add(key1));
        AssertFalse(set.Add(key1));
        AssertEquals(1, set.Count);
    }

    [Test]
    public virtual void TestAdd2()
    {
        set.AddAll(key1, key1);
        AssertEquals(1, set.Count);
        AssertEquals(1, set.AddAll(key1, key2));
        AssertEquals(2, set.Count);
    }

    [Test]
    public virtual void TestAddVarArgs()
    {
        set.AddAll(AsArray(0, 1, 2, 1, 0));
        AssertEquals(3, set.Count);
        AssertSortedListEquals(set.ToArray(), AsArray(0, 1, 2));
    }

    [Test]
    public virtual void TestAddAll()
    {
        CharHashSet set2 = new CharHashSet();
        set2.AddAll(AsArray(1, 2));
        set.AddAll(AsArray(0, 1));
        AssertEquals(1, set.AddAll(set2));
        AssertEquals(0, set.AddAll(set2));
        AssertEquals(3, set.Count);
        AssertSortedListEquals(set.ToArray(), AsArray(0, 1, 2));
    }

    [Test]
    public virtual void TestRemove()
    {
        set.AddAll(AsArray(0, 1, 2, 3, 4));
        AssertTrue(set.Remove(key2));
        AssertFalse(set.Remove(key2));
        AssertEquals(4, set.Count);
        AssertSortedListEquals(set.ToArray(), AsArray(0, 1, 3, 4));
    }

    [Test]
    public virtual void TestInitialCapacityAndGrowth()
    {
        for (int i = 0; i < 256; i++)
        {
            CharHashSet set = new CharHashSet(i);
            for (int j = 0; j < i; j++)
            {
                set.Add(Cast(j));
            }

            AssertEquals(i, set.Count);
        }
    }

    [Test]
    public virtual void TestBug_HPPC73_FullCapacityGet()
    {
        AtomicInt32 reallocations = new AtomicInt32();
        int elements = 0x7F;
        set = new AnonymousCharHashSet1(elements, 1F, reallocations);
        int reallocationsBefore = reallocations.Get();
        AssertEquals(reallocationsBefore, 1);
        for (int i = 1; i <= elements; i++)
        {
            set.Add(Cast(i));
        }

        // Non-existent key.
        char outOfSet = Cast(elements + 1);
        set.Remove(outOfSet);
        AssertFalse(set.Contains(outOfSet));
        AssertEquals(reallocationsBefore, reallocations.Get());
        // Should not expand because we're replacing an existing element.
        AssertFalse(set.Add(key1));
        AssertEquals(reallocationsBefore, reallocations.Get());
        // Remove from a full set.
        set.Remove(key1);
        AssertEquals(reallocationsBefore, reallocations.Get());
        set.Add(key1);
        // Check expand on "last slot of a full map" condition.
        set.Add(outOfSet);
        AssertEquals(reallocationsBefore + 1, reallocations.Get());
    }

    private sealed class AnonymousCharHashSet1 : CharHashSet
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
        public AnonymousCharHashSet1(int elements, double loadFactor, AtomicInt32 reallocations) : base(elements, loadFactor)
        {
            this.elements = elements;
            this.reallocations = reallocations;
        }
    }

    [Test]
    public virtual void TestRemoveAllFromLookupContainer()
    {
        set.AddAll(AsArray(0, 1, 2, 3, 4));
        CharHashSet list2 = new CharHashSet();
        list2.AddAll(AsArray(1, 3, 5));
        AssertEquals(2, set.RemoveAll(list2));
        AssertEquals(3, set.Count);
        AssertSortedListEquals(set.ToArray(), AsArray(0, 2, 4));
    }

    [Test]
    public virtual void TestClear()
    {
        set.AddAll(AsArray(1, 2, 3));
        set.Clear();
        AssertEquals(0, set.Count);
    }

    [Test]
    public virtual void TestRelease()
    {
        set.AddAll(AsArray(1, 2, 3));
        set.Release();
        AssertEquals(0, set.Count);
        set.AddAll(AsArray(1, 2, 3));
        AssertEquals(3, set.Count);
    }

    [Test]
    public virtual void TestIterable()
    {
        set.AddAll(AsArray(1, 2, 2, 3, 4));
        set.Remove(key2);
        AssertEquals(3, set.Count);
        int count = 0;
        foreach (CharCursor cursor in set)
        {
            count++;
            AssertTrue(set.Contains(cursor.value));
        }

        AssertEquals(count, set.Count);
        set.Clear();
        AssertFalse(set.GetEnumerator().HasNext());
    }

    /// <summary>
    /// Runs random insertions/deletions/clearing and compares the results against {@link HashSet}.
    /// </summary>
    [Test]
    public virtual void TestAgainstHashSet()
    {
        Random rnd = RandomizedTest.GetRandom();
        HashSet other = new HashSet();
        for (int size = 1000; size < 20000; size += 4000)
        {
            other.Clear();
            set.Clear();
            for (int round = 0; round < size * 20; round++)
            {
                char key = Cast(rnd.NextInt(size));
                if (rnd.NextInt(50) == 0)
                {
                    key = EMPTY_KEY;
                }

                if (rnd.NextBoolean())
                {
                    if (rnd.NextBoolean())
                    {
                        int index = set.IndexOf(key);
                        if (set.IndexExists(index))
                        {
                            set.IndexReplace(index, key);
                        }
                        else
                        {
                            set.IndexInsert(index, key);
                        }
                    }
                    else
                    {
                        set.Add(key);
                    }

                    other.Add(key);
                    AssertTrue(set.Contains(key));
                    AssertTrue(set.IndexExists(set.IndexOf(key)));
                }
                else
                {
                    AssertEquals(other.Contains(key), set.Contains(key));
                    bool removed;
                    if (set.Contains(key) && rnd.NextBoolean())
                    {
                        set.IndexRemove(set.IndexOf(key));
                        removed = true;
                    }
                    else
                    {
                        removed = set.Remove(key);
                    }

                    AssertEquals(other.Remove(key), removed);
                }

                AssertEquals(other.Count, set.Count);
            }
        }
    }

    [Test]
    public virtual void TestHashCodeEquals()
    {
        CharHashSet l0 = new CharHashSet();
        AssertEquals(0, l0.GetHashCode());
        AssertEquals(l0, new CharHashSet());
        CharHashSet l1 = CharHashSet.From(key1, key2, key3);
        CharHashSet l2 = CharHashSet.From(key1, key2);
        l2.Add(key3);
        AssertEquals(l1.GetHashCode(), l2.GetHashCode());
        AssertEquals(l1, l2);
    }

    [Test]
    public virtual void TestClone()
    {
        this.set.AddAll(AsArray(1, 2, 3));
        CharHashSet cloned = set.Clone();
        cloned.Remove(key1);
        AssertSortedListEquals(set.ToArray(), AsArray(1, 2, 3));
        AssertSortedListEquals(cloned.ToArray(), AsArray(2, 3));
    }

    [Test]
    public virtual void TestEqualsSameClass()
    {
        CharHashSet l1 = CharHashSet.From(key1, key2, key3);
        CharHashSet l2 = CharHashSet.From(key1, key2, key3);
        CharHashSet l3 = CharHashSet.From(key1, key2, key4);
        MatcherAssert.AssertThat(l1, Is(EqualTo(l2)));
        MatcherAssert.AssertThat(l1.GetHashCode(), Is(EqualTo(l2.GetHashCode())));
        MatcherAssert.AssertThat(l1, Is(Not(EqualTo(l3))));
    }

    [Test]
    public virtual void TestEqualsSubClass()
    {
        CharHashSet l1 = CharHashSet.From(key1, key2, key3);
        CharHashSet l2 = new Sub();
        CharHashSet l3 = new Sub();
        l2.AddAll(l1);
        l3.AddAll(l1);
        MatcherAssert.AssertThat(l2, Is(EqualTo(l3)));
        MatcherAssert.AssertThat(l1, Is(Not(EqualTo(l2))));
    }

    internal class Sub : CharHashSet
    {
    }

    private static int RandomIntBetween(int min, int max)
    {
        return min + Random().NextInt(max + 1 - min);
    }

    private static HashSet<Character> Set(params char[] elements)
    {
        HashSet<Character> set = new HashSet();
        foreach (char element in elements)
        {
            set.Add(element);
        }

        return set;
    }

    private static char[] AsArray(params int[] elements)
    {
        char[] result = new char[elements.Length];
        for (int i = 0; i < elements.Length; i++)
        {
            result[i] = Cast(elements[i]);
        }

        return result;
    }

    /// <summary>
    /// Check if the array's content is identical to a given sequence of elements.
    /// </summary>
    private static void AssertSortedListEquals(char[] array, char[] elements)
    {
        AssertEquals(elements.Length, array.Length);
        DummyArrays.Sort(array);
        AssertArrayEquals(elements, array);
    }
}
