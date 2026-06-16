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
        Random random = NonAssertingRandom(Random());
        int from = random.NextInt(5);
        int to = from + TestUtil.NextInt(random, 1, 10000);
        int maxLen = TestUtil.NextInt(random, 1, 12);
        BytesRef[] arr = new BytesRef[from + to + random.NextInt(5)];
        for (int i = 0; i < arr.Length; ++i)
        {
            byte[] bytes = new byte[TestUtil.NextInt(random, 0, maxLen)];
            random.NextBytes(bytes);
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
        Random random = NonAssertingRandom(Random());
        int from = random.NextInt(5);
        int to = from + TestUtil.NextInt(random, 1, 10000);
        int maxLen = TestUtil.NextInt(random, 1, 12);
        BytesRef[] arr = new BytesRef[from + to + random.NextInt(5)];
        for (int i = 0; i < arr.Length; ++i)
        {
            byte[] bytes = new byte[TestUtil.NextInt(random, 0, maxLen)];
            random.NextBytes(bytes);
            arr[i] = new BytesRef(bytes);
        }

        int sharedPrefixLength = Math.Min(arr[0].length, TestUtil.NextInt(random, 1, maxLen));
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
        AssertThat(actual[k], EqualTo(expected[k]));
        for (int i = 0; i < actual.Length; ++i)
        {
            if (i < from || i >= to)
            {
                AssertThat(actual[i], SameInstance(arr[i]));
            }
            else if (i <= k)
            {
                AssertThat(actual[i], LessThanOrEqualTo(actual[k]));
            }
            else
            {
                AssertThat(actual[i], GreaterThanOrEqualTo(actual[k]));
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