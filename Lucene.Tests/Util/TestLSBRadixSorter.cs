using Lucene.Tests.Util;
using Lucene.Util.Packed;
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
public class TestLSBRadixSorter : LuceneTestCase
{
    public virtual void Test(LSBRadixSorter sorter, int maxLen)
    {
        for (int iter = 0; iter < 10; ++iter)
        {
            int len = TestUtil.NextInt(Random(), 0, maxLen);
            int[] arr = new int[len + Random().NextInt(10)];
            int numBits = Random().NextInt(31);
            int maxValue = (1 << numBits) - 1;
            for (int i = 0; i < arr.Length; ++i)
            {
                arr[i] = TestUtil.NextInt(Random(), 0, maxValue);
            }

            Test(sorter, arr, len);
        }
    }

    public virtual void Test(LSBRadixSorter sorter, int[] arr, int len)
    {
        int[] expected = ArrayUtil.CopyOfSubArray(arr, 0, len);
        DummyArrays.Sort(expected);
        int numBits = 0;
        for (int i = 0; i < len; ++i)
        {
            numBits = Math.Max(numBits, PackedInts.BitsRequired(arr[i]));
        }

        if (Random().NextBoolean())
        {
            numBits = TestUtil.NextInt(Random(), numBits, 32);
        }

        sorter.Sort(numBits, arr, len);
        int[] actual = ArrayUtil.CopyOfSubArray(arr, 0, len);
        AssertArrayEquals(expected, actual);
    }

    public virtual void TestEmpty()
    {
        Test(new LSBRadixSorter(), 0);
    }

    public virtual void TestOne()
    {
        Test(new LSBRadixSorter(), 1);
    }

    public virtual void TestTwo()
    {
        Test(new LSBRadixSorter(), 2);
    }

    public virtual void TestSimple()
    {
        Test(new LSBRadixSorter(), 100);
    }

    public virtual void TestRandom()
    {
        Test(new LSBRadixSorter(), 10000);
    }

    public virtual void TestSorted()
    {
        LSBRadixSorter sorter = new LSBRadixSorter();
        for (int iter = 0; iter < 10; ++iter)
        {
            int[] arr = new int[10000];
            int a = 0;
            for (int i = 0; i < arr.Length; ++i)
            {
                a += Random().NextInt(10);
                arr[i] = a;
            }

            int len = TestUtil.NextInt(Random(), 0, arr.Length);
            Test(sorter, arr, len);
        }
    }

    public virtual void TestClustered()
    {
        LSBRadixSorter sorter = new LSBRadixSorter();
        for (int iter = 0; iter < 100; ++iter)
        {
            int span = 1 << Random().NextInt(24);
            int min = TestUtil.NextInt(Random(), 0, int.MaxValue - span);
            int[] arr = new int[TestUtil.NextInt(Random(), 0, 2000)];
            for (int i = 0; i < arr.Length; ++i)
            {
                arr[i] = min + Random().NextInt(span);
            }

            Test(sorter, arr, arr.Length);
        }
    }

    public virtual void TestClusteredAcrossByteBoundary()
    {
        LSBRadixSorter sorter = new LSBRadixSorter();
        for (int iter = 0; iter < 100; ++iter)
        {
            // A narrow range of values whose high bytes differ.
            int boundary = 1 << TestUtil.NextInt(Random(), 8, 30);
            int halfSpan = TestUtil.NextInt(Random(), 1, Math.Min(boundary, 1 << 10));
            int[] arr = new int[TestUtil.NextInt(Random(), 30, 2000)];
            for (int i = 0; i < arr.Length; ++i)
            {
                arr[i] = TestUtil.NextInt(Random(), boundary - halfSpan, boundary + halfSpan - 1);
            }

            Test(sorter, arr, arr.Length);
        }
    }

    public virtual void TestUnsigned()
    {
        // Values that need 32 bits are sorted as unsigned ints.
        LSBRadixSorter sorter = new LSBRadixSorter();
        for (int iter = 0; iter < 10; ++iter)
        {
            int[] arr = new int[TestUtil.NextInt(Random(), 30, 2000)];
            int min = Random().NextInt();
            for (int i = 0; i < arr.Length; ++i)
            {
                arr[i] = min + Random().NextInt(1 << 10);
            }

            int[] expected = ArrayUtil.CopyOfSubArray(arr, 0, arr.Length);
            for (int i = 0; i < expected.Length; ++i)
            {
                expected[i] ^= int.MinValue;
            }

            DummyArrays.Sort(expected);
            for (int i = 0; i < expected.Length; ++i)
            {
                expected[i] ^= int.MinValue;
            }

            sorter.Sort(32, arr, arr.Length);
            AssertArrayEquals(expected, arr);
        }
    }
}