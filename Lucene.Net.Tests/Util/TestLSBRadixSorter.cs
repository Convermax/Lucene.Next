using Org.Apache.Lucene.Tests.Util;
using Org.Apache.Lucene.Util.Packed;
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
}