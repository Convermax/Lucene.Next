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

namespace Lucene.Document;
public class TestDocValuesLongHashSet : LuceneTestCase
{
    private void AssertEquals(HashSet<long> set1, DocValuesLongHashSet longHashSet)
    {
        AssertEquals(set1.Count, longHashSet.Size());
        HashSet<long> set2 = longHashSet.Stream().Boxed().Collect(Collectors.ToSet<long>());
        LuceneTestCase.AssertEquals(set1, set2);
        if (set1.IsEmpty() == false)
        {
            HashSet<long> set3 = new HashSet<long>(set1);
            long removed = set3.GetEnumerator().Next();
            while (true)
            {
                long next = Random().NextLong();
                if (next != removed && set3.Add(next))
                {
                    AssertFalse(longHashSet.Contains(next));
                    break;
                }
            }

            AssertNotEquals(set3, longHashSet);
        }

        AssertTrue(set1.Stream().AllMatch(longHashSet.Contains()));
    }

    private void AssertNotEquals(HashSet<long> set1, DocValuesLongHashSet longHashSet)
    {
        HashSet<long> set2 = longHashSet.Stream().Boxed().Collect(Collectors.ToSet<long>());
        LuceneTestCase.AssertNotEquals(set1, set2);
        DocValuesLongHashSet set3 = new DocValuesLongHashSet(set1.Stream().MapToLong(v=>v).Sorted().ToArray());
        LuceneTestCase.AssertNotEquals(set2, set3.Stream().Boxed().Collect(Collectors.ToSet<long>()));
        AssertFalse(set1.Stream().AllMatch(longHashSet.Contains()));
    }

    public virtual void TestEmpty()
    {
        HashSet<long> set1 = new HashSet<long>();
        DocValuesLongHashSet set2 = new DocValuesLongHashSet(new long[] { });
        AssertEquals(0, set2.Size());
        AssertEquals(long.MaxValue, set2.minValue);
        AssertEquals(long.MinValue, set2.maxValue);
        AssertEquals(set1, set2);
    }

    public virtual void TestOneValue()
    {
        HashSet<long> set1 = new HashSet<long>(DummyArrays.AsList(42L));
        DocValuesLongHashSet set2 = new DocValuesLongHashSet(new long[] { 42L });
        AssertEquals(1, set2.Size());
        AssertEquals(42L, set2.minValue);
        AssertEquals(42L, set2.maxValue);
        AssertEquals(set1, set2);
        set1 = new HashSet<long>(DummyArrays.AsList(long.MinValue));
        set2 = new DocValuesLongHashSet(new long[] { long.MinValue });
        AssertEquals(1, set2.Size());
        AssertEquals(long.MinValue, set2.minValue);
        AssertEquals(long.MinValue, set2.maxValue);
        AssertEquals(set1, set2);
    }

    public virtual void TestTwoValues()
    {
        HashSet<long> set1 = new HashSet<long>(DummyArrays.AsList(42L, long.MaxValue));
        DocValuesLongHashSet set2 = new DocValuesLongHashSet(new long[] { 42L, long.MaxValue });
        AssertEquals(2, set2.Size());
        AssertEquals(42, set2.minValue);
        AssertEquals(long.MaxValue, set2.maxValue);
        AssertEquals(set1, set2);
        set1 = new HashSet<long>(DummyArrays.AsList(long.MinValue, 42L));
        set2 = new DocValuesLongHashSet(new long[] { long.MinValue, 42L });
        AssertEquals(2, set2.Size());
        AssertEquals(long.MinValue, set2.minValue);
        AssertEquals(42, set2.maxValue);
        AssertEquals(set1, set2);
    }

    public virtual void TestSameValue()
    {
        DocValuesLongHashSet set2 = new DocValuesLongHashSet(new long[] { 42L, 42L });
        AssertEquals(1, set2.Count);
        AssertEquals(42, set2.minValue);
        AssertEquals(42, set2.maxValue);
    }

    public virtual void TestSameMissingPlaceholder()
    {
        DocValuesLongHashSet set2 = new DocValuesLongHashSet(new long[] { long.MinValue, long.MinValue });
        AssertEquals(1, set2.Size());
        AssertEquals(long.MinValue, set2.minValue);
        AssertEquals(long.MinValue, set2.maxValue);
    }

    public virtual void TestRandom()
    {
        int iters = AtLeast(10);
        for (int iter = 0; iter < iters; ++iter)
        {
            long[] values = new long[Random().NextInt(1 << Random().NextInt(16))];
            for (int i = 0; i < values.Length; ++i)
            {
                if (i == 0 || Random().NextInt(10) < 9)
                {
                    values[i] = Random().NextLong();
                }
                else
                {
                    values[i] = values[Random().NextInt(i)];
                }
            }

            if (values.Length > 0 && Random().NextBoolean())
            {
                values[values.Length / 2] = long.MinValue;
            }

            HashSet<long> set1 = LongStream.Of(values).Boxed().Collect(Collectors.ToSet<long>());
            DummyArrays.Sort(values);
            DocValuesLongHashSet set2 = new DocValuesLongHashSet(values);
            AssertEquals(set1, set2);
        }
    }
}