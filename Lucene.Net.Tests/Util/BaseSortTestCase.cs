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
using Xunit;
using Xunit.Abstractions;

namespace Org.Apache.Lucene.Util;
public abstract class BaseSortTestCase : LuceneTestCase
{
    public class Entry : java.lang.Comparable<Org.Apache.Lucene.Util.BaseSortTestCase.Entry>
    {
        public readonly int value;
        public readonly int ord;
        public Entry(int value, int ord)
        {
            this.value = value;
            this.ord = ord;
        }

        public virtual int CompareTo(Org.Apache.Lucene.Util.BaseSortTestCase.Entry other)
        {
            return Integer.Compare(value, other.value);
        }
    }

    private readonly bool stable;
    public BaseSortTestCase(bool stable)
    {
        this.stable = stable;
    }

    public abstract Org.Apache.Lucene.Index.Sorter NewSorter(Org.Apache.Lucene.Util.BaseSortTestCase.Entry[] arr);
    public virtual void AssertSorted(Org.Apache.Lucene.Util.BaseSortTestCase.Entry[] original, Org.Apache.Lucene.Util.BaseSortTestCase.Entry[] sorted)
    {
        AssertEquals(original.Length, sorted.Length);
        Org.Apache.Lucene.Util.BaseSortTestCase.Entry[] actuallySorted = ArrayUtil.CopyArray(original);
        Arrays.Sort(actuallySorted);
        for (int i = 0; i < original.Length; ++i)
        {
            AssertEquals(actuallySorted[i].value, sorted[i].value);
            if (stable)
            {
                AssertEquals(actuallySorted[i].ord, sorted[i].ord);
            }
        }
    }

    public virtual void Test(Org.Apache.Lucene.Util.BaseSortTestCase.Entry[] arr)
    {
        int o = Random().NextInt(1000);
        Org.Apache.Lucene.Util.BaseSortTestCase.Entry[] toSort = new Org.Apache.Lucene.Util.BaseSortTestCase.Entry[o + arr.Length + Random().NextInt(3)];
        Array.Copy(arr, 0, toSort, o, arr.Length);
        Org.Apache.Lucene.Index.Sorter sorter = NewSorter(toSort);
        sorter.Sort(o, o + arr.Length);
        AssertSorted(arr, ArrayUtil.CopyOfSubArray(toSort, o, o + arr.Length));
    }

    internal enum Strategy
    {
        // RANDOM {
        // 
        //     @Override
        //     public void set(Entry[] arr, int i, Random random) {
        //         arr[i] = new Entry(random.nextInt(), i);
        //     }
        // }
        // 
        RANDOM,
        // RANDOM_LOW_CARDINALITY {
        // 
        //     @Override
        //     public void set(Entry[] arr, int i, Random random) {
        //         arr[i] = new Entry(random.nextInt(6), i);
        //     }
        // }
        // 
        RANDOM_LOW_CARDINALITY,
        // RANDOM_MEDIUM_CARDINALITY {
        // 
        //     @Override
        //     public void set(Entry[] arr, int i, Random random) {
        //         arr[i] = new Entry(random.nextInt(arr.length / 2), i);
        //     }
        // }
        // 
        RANDOM_MEDIUM_CARDINALITY,
        // ASCENDING {
        // 
        //     @Override
        //     public void set(Entry[] arr, int i, Random random) {
        //         arr[i] = i == 0 ? new Entry(random.nextInt(6), 0) : new Entry(arr[i - 1].value + random.nextInt(6), i);
        //     }
        // }
        // 
        ASCENDING,
        // DESCENDING {
        // 
        //     @Override
        //     public void set(Entry[] arr, int i, Random random) {
        //         arr[i] = i == 0 ? new Entry(random.nextInt(6), 0) : new Entry(arr[i - 1].value - random.nextInt(6), i);
        //     }
        // }
        // 
        DESCENDING,
        // STRICTLY_DESCENDING {
        // 
        //     @Override
        //     public void set(Entry[] arr, int i, Random random) {
        //         arr[i] = i == 0 ? new Entry(random.nextInt(6), 0) : new Entry(arr[i - 1].value - TestUtil.nextInt(random, 1, 5), i);
        //     }
        // }
        // 
        STRICTLY_DESCENDING,
        // ASCENDING_SEQUENCES {
        // 
        //     @Override
        //     public void set(Entry[] arr, int i, Random random) {
        //         arr[i] = i == 0 ? new Entry(random.nextInt(6), 0) : new Entry(rarely(random) ? random.nextInt(1000) : arr[i - 1].value + random.nextInt(6), i);
        //     }
        // }
        // 
        ASCENDING_SEQUENCES,
        // MOSTLY_ASCENDING {
        // 
        //     @Override
        //     public void set(Entry[] arr, int i, Random random) {
        //         arr[i] = i == 0 ? new Entry(random.nextInt(6), 0) : new Entry(arr[i - 1].value + TestUtil.nextInt(random, -8, 10), i);
        //     }
        // }
        // 
        MOSTLY_ASCENDING
    // --------------------
    // TODO enum body members
    // public abstract void set(Entry[] arr, int i, Random random);
    // --------------------
    }

    public virtual void Test(Org.Apache.Lucene.Util.BaseSortTestCase.Strategy strategy, int length)
    {
        Random random = Random();
        Org.Apache.Lucene.Util.BaseSortTestCase.Entry[] arr = new Org.Apache.Lucene.Util.BaseSortTestCase.Entry[length];
        for (int i = 0; i < arr.Length; ++i)
        {
            strategy.Set(arr, i, random);
        }

        Test(arr);
    }

    public virtual void Test(Org.Apache.Lucene.Util.BaseSortTestCase.Strategy strategy)
    {
        Test(strategy, Random().NextInt(20000));
    }

    public virtual void TestEmpty()
    {
        Test(new Org.Apache.Lucene.Util.BaseSortTestCase.Entry[0]);
    }

    public virtual void TestOne()
    {
        Test(Strategy.RANDOM, 1);
    }

    public virtual void TestTwo()
    {
        Test(Strategy.RANDOM_LOW_CARDINALITY, 2);
    }

    public virtual void TestRandom()
    {
        Test(Strategy.RANDOM);
    }

    public virtual void TestRandomLowCardinality()
    {
        Test(Strategy.RANDOM_LOW_CARDINALITY);
    }

    public virtual void TestAscending()
    {
        Test(Strategy.ASCENDING);
    }

    public virtual void TestAscendingSequences()
    {
        Test(Strategy.ASCENDING_SEQUENCES);
    }

    public virtual void TestDescending()
    {
        Test(Strategy.DESCENDING);
    }

    public virtual void TestStrictlyDescending()
    {
        Test(Strategy.STRICTLY_DESCENDING);
    }
}