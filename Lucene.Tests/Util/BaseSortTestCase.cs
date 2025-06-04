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
public abstract class BaseSortTestCase : LuceneTestCase
{
    public record Entry(int value, int ord) : IComparable<Entry>
    {
        public virtual int CompareTo(Entry other)
        {
            return value.CompareTo(other.value);
        }
    }

    private readonly bool stable;
    public BaseSortTestCase(bool stable)
    {
        this.stable = stable;
    }

    public abstract Lucene.Util.Sorter NewSorter(Entry[] arr);
    public virtual void AssertSorted(Entry[] original, Entry[] sorted)
    {
        AssertEquals(original.Length, sorted.Length);
        Entry[] actuallySorted = ArrayUtil.CopyArray(original);
        DummyArrays.Sort(actuallySorted);
        for (int i = 0; i < original.Length; ++i)
        {
            AssertEquals(actuallySorted[i].value, sorted[i].value);
            if (stable)
            {
                AssertEquals(actuallySorted[i].ord, sorted[i].ord);
            }
        }
    }

    public virtual void Test(Entry[] arr)
    {
        int o = Random().NextInt(1000);
        Entry[] toSort = new Entry[o + arr.Length + Random().NextInt(3)];
        Array.Copy(arr, 0, toSort, o, arr.Length);
        Lucene.Util.Sorter sorter = NewSorter(toSort);
        sorter.Sort(o, o + arr.Length);
        AssertSorted(arr, ArrayUtil.CopyOfSubArray(toSort, o, o + arr.Length));
    }

    public enum Strategy
    {
        RANDOM,
        RANDOM_LOW_CARDINALITY,
        RANDOM_MEDIUM_CARDINALITY,
        ASCENDING,
        DESCENDING,
        STRICTLY_DESCENDING,
        ASCENDING_SEQUENCES,
        MOSTLY_ASCENDING
    }

    public virtual void Test(Lucene.Util.BaseSortTestCase.Strategy strategy, int length)
    {
        Random random = Random();
        Entry[] arr = new Entry[length];
        for (int i = 0; i < arr.Length; ++i)
        {
            strategy.Set(arr, i, random);
        }

        Test(arr);
    }

    public virtual void Test(Lucene.Util.BaseSortTestCase.Strategy strategy)
    {
        Test(strategy, Random().NextInt(20000));
    }

    public virtual void TestEmpty()
    {
        Test(new Entry[0]);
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


public static class StrategyUtils
{
    public static void Set(this BaseSortTestCase.Strategy strategy, BaseSortTestCase.Entry[] arr, int i, Random random)
    {
        switch (strategy)
        {
            case BaseSortTestCase.Strategy.RANDOM:
                arr[i] = new BaseSortTestCase.Entry(random.NextInt(), i);
                break;
            case BaseSortTestCase.Strategy.RANDOM_LOW_CARDINALITY:
                arr[i] = new BaseSortTestCase.Entry(random.NextInt(6), i);
                break;
            case BaseSortTestCase.Strategy.RANDOM_MEDIUM_CARDINALITY:
                arr[i] = new BaseSortTestCase.Entry(random.NextInt(arr.Length / 2), i);
                break;
            case BaseSortTestCase.Strategy.ASCENDING:
                arr[i] = i == 0 ? new BaseSortTestCase.Entry(random.NextInt(6), 0) : new BaseSortTestCase.Entry(arr[i - 1].value + random.NextInt(6), i);
                break;
            case BaseSortTestCase.Strategy.DESCENDING:
                arr[i] = i == 0 ? new BaseSortTestCase.Entry(random.NextInt(6), 0) : new BaseSortTestCase.Entry(arr[i - 1].value - random.NextInt(6), i);
                break;
            case BaseSortTestCase.Strategy.STRICTLY_DESCENDING:
                arr[i] = i == 0 ? new BaseSortTestCase.Entry(random.NextInt(6), 0) : new BaseSortTestCase.Entry(arr[i - 1].value - TestUtil.NextInt(random, 1, 5), i);
                break;
            case BaseSortTestCase.Strategy.ASCENDING_SEQUENCES:
                arr[i] = i == 0 ? new BaseSortTestCase.Entry(random.NextInt(6), 0) : new BaseSortTestCase.Entry(LuceneTestCase.Rarely(random) ? random.NextInt(1000) : arr[i - 1].value + random.NextInt(6), i);
                break;
            case BaseSortTestCase.Strategy.MOSTLY_ASCENDING:
                arr[i] = i == 0 ? new BaseSortTestCase.Entry(random.NextInt(6), 0) : new BaseSortTestCase.Entry(arr[i - 1].value + TestUtil.NextInt(random, -8, 10), i);
                break;
            default:
                throw new NotImplementedException();
        }
    }
}