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
using System.Diagnostics;
using Xunit;
using Xunit.Abstractions;

namespace Org.Apache.Lucene.Util;
public class TestRadixSelector : LuceneTestCase
{
    public virtual void TestSelect()
    {
        for (int iter = 0; iter < 100; ++iter)
        {
            DoTestSelect();
        }
    }

    private void DoTestSelect()
    {
        int from = Random().NextInt(5);
        int to = from + TestUtil.NextInt(Random(), 1, 10000);
        int maxLen = TestUtil.NextInt(Random(), 1, 12);
        BytesRef[] arr = new BytesRef[from + to + Random().NextInt(5)];
        for (int i = 0; i < arr.Length; ++i)
        {
            byte[] bytes = new byte[TestUtil.NextInt(Random(), 0, maxLen)];
            Random().NextBytes(bytes);
            arr[i] = new BytesRef(bytes);
        }

        DoTest(arr, from, to, maxLen);
    }

    public virtual void TestSharedPrefixes()
    {
        for (int iter = 0; iter < 100; ++iter)
        {
            DoTestSharedPrefixes();
        }
    }

    private void DoTestSharedPrefixes()
    {
        int from = Random().NextInt(5);
        int to = from + TestUtil.NextInt(Random(), 1, 10000);
        int maxLen = TestUtil.NextInt(Random(), 1, 12);
        BytesRef[] arr = new BytesRef[from + to + Random().NextInt(5)];
        for (int i = 0; i < arr.Length; ++i)
        {
            byte[] bytes = new byte[TestUtil.NextInt(Random(), 0, maxLen)];
            Random().NextBytes(bytes);
            arr[i] = new BytesRef(bytes);
        }

        int sharedPrefixLength = Math.Min(arr[0].length, TestUtil.NextInt(Random(), 1, maxLen));
        for (int i = 1; i < arr.Length; ++i)
        {
            Array.Copy(arr[0].bytes, arr[0].offset, arr[i].bytes, arr[i].offset, Math.Min(sharedPrefixLength, arr[i].length));
        }

        DoTest(arr, from, to, maxLen);
    }

    private void DoTest(BytesRef[] arr, int from, int to, int maxLen)
    {
        int k = TestUtil.NextInt(Random(), from, to - 1);
        BytesRef[] expected = arr.Clone();
        DummyArrays.Sort(expected, from, to);
        BytesRef[] actual = arr.Clone();
        int enforcedMaxLen = Random().NextBoolean() ? maxLen : int.MaxValue;
        RadixSelector selector = new AnonymousRadixSelector(enforcedMaxLen, actual, enforcedMaxLen);
        selector.Select(from, to, k);
        AssertEquals(expected[k], actual[k]);
        for (int i = 0; i < actual.Length; ++i)
        {
            if (i < from || i >= to)
            {
                AssertSame(arr[i], actual[i]);
            }
            else if (i <= k)
            {
                AssertTrue(actual[i].CompareTo(actual[k]) <= 0);
            }
            else
            {
                AssertTrue(actual[i].CompareTo(actual[k]) >= 0);
            }
        }
    }

    private sealed class AnonymousRadixSelector : RadixSelector
    {
        protected override void Swap(int i, int j)
        {
            ArrayUtil.Swap(actual, i, j);
        }

        protected override int ByteAt(int i, int k)
        {
            AssertTrue(k < enforcedMaxLen);
            BytesRef b = actual[i];
            if (k >= b.length)
            {
                return -1;
            }
            else
            {
                return (uint)(b.bytes[b.offset + k]);
            }
        }

        private readonly int enforcedMaxLen;
        private readonly BytesRef[] actual;
        private readonly int enforcedMaxLen;
        public AnonymousRadixSelector(int enforcedMaxLen, BytesRef[] actual, int enforcedMaxLen) : base(enforcedMaxLen)
        {
            this.enforcedMaxLen = enforcedMaxLen;
            this.actual = actual;
            this.enforcedMaxLen = enforcedMaxLen;
        }
    }
}