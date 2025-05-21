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
public class TestStringSorter : LuceneTestCase
{
    private void Test(BytesRef[] refs, int len)
    {
        Test(ArrayUtil.CopyOfSubArray(refs, 0, len), len, BytesRefComparator.NATURAL);
        Test(ArrayUtil.CopyOfSubArray(refs, 0, len), len, Comparator.NaturalOrder());
        TestStable(ArrayUtil.CopyOfSubArray(refs, 0, len), len, BytesRefComparator.NATURAL);
        TestStable(ArrayUtil.CopyOfSubArray(refs, 0, len), len, Comparator.NaturalOrder());
    }

    private void Test(BytesRef[] refs, int len, IComparer<BytesRef> comparator)
    {
        BytesRef[] expected = ArrayUtil.CopyOfSubArray(refs, 0, len);
        DummyArrays.Sort(expected);
        new AnonymousStringSorter(comparator, refs).Sort(0, len);
        BytesRef[] actual = ArrayUtil.CopyOfSubArray(refs, 0, len);
        AssertArrayEquals(expected, actual);
    }

    private sealed class AnonymousStringSorter : StringSorter
    {
        protected override void Get(BytesRefBuilder builder, BytesRef result, int i)
        {
            BytesRef @ref = refs[i];
            result.offset = @ref.offset;
            result.length = @ref.length;
            result.bytes = @ref.bytes;
        }

        protected void Swap(int i, int j)
        {
            BytesRef tmp = refs[i];
            refs[i] = refs[j];
            refs[j] = tmp;
        }

        private readonly System.Collections.Generic.IComparer<Org.Apache.Lucene.Util.BytesRef> comparator;
        private readonly BytesRef[] refs;
        public AnonymousStringSorter(System.Collections.Generic.IComparer<Org.Apache.Lucene.Util.BytesRef> comparator, BytesRef[] refs) : base(comparator)
        {
            this.comparator = comparator;
            this.refs = refs;
        }
    }

    private void TestStable(BytesRef[] refs, int len, IComparer<BytesRef> comparator)
    {
        BytesRef[] expected = ArrayUtil.CopyOfSubArray(refs, 0, len);
        DummyArrays.Sort(expected);
        int[] ord = new int[len];
        IntStream.Range(0, len).ForEach(((i) => ord[i] = i));
        new AnonymousStableStringSorter(comparator, len, ord, refs).Sort(0, len);
        for (int i = 0; i < len; i++)
        {
            AssertEquals(expected[i], refs[ord[i]]);
            if (i > 0 && expected[i].Equals(expected[i - 1]))
            {
                AssertTrue("not stable: " + ord[i] + " <= " + ord[i - 1], ord[i] > ord[i - 1]);
            }
        }
    }

    private sealed class AnonymousStableStringSorter : StableStringSorter
    {
        internal readonly int[] tmp = new int[len];
        protected override void Save(int i, int j)
        {
            tmp[j] = ord[i];
        }

        protected override void Restore(int i, int j)
        {
            Array.Copy(tmp, i, ord, i, j - i);
        }

        protected override void Get(BytesRefBuilder builder, BytesRef result, int i)
        {
            BytesRef @ref = refs[ord[i]];
            result.offset = @ref.offset;
            result.length = @ref.length;
            result.bytes = @ref.bytes;
        }

        protected void Swap(int i, int j)
        {
            int tmp = ord[i];
            ord[i] = ord[j];
            ord[j] = tmp;
        }

        private readonly System.Collections.Generic.IComparer<Org.Apache.Lucene.Util.BytesRef> comparator;
        private readonly int len;
        private readonly int[] ord;
        private readonly BytesRef[] refs;
        public AnonymousStableStringSorter(System.Collections.Generic.IComparer<Org.Apache.Lucene.Util.BytesRef> comparator, int len, int[] ord, BytesRef[] refs) : base(comparator)
        {
            this.comparator = comparator;
            this.len = len;
            this.ord = ord;
            this.refs = refs;
        }
    }

    public virtual void TestEmpty()
    {
        Test(new BytesRef[Random().NextInt(5)], 0);
    }

    public virtual void TestOneValue()
    {
        BytesRef bytes = new BytesRef(TestUtil.RandomSimpleString(Random()));
        Test(new BytesRef[] { bytes }, 1);
    }

    public virtual void TestTwoValues()
    {
        BytesRef bytes1 = new BytesRef(TestUtil.RandomSimpleString(Random()));
        BytesRef bytes2 = new BytesRef(TestUtil.RandomSimpleString(Random()));
        Test(new BytesRef[] { bytes1, bytes2 }, 2);
    }

    private void TestRandom(int commonPrefixLen, int maxLen)
    {
        byte[] commonPrefix = new byte[commonPrefixLen];
        Random().NextBytes(commonPrefix);
        int len = Random().NextInt(100000);
        BytesRef[] bytes = new BytesRef[len + Random().NextInt(50)];
        for (int i = 0; i < len; ++i)
        {
            byte[] b = new byte[commonPrefixLen + Random().NextInt(maxLen)];
            Random().NextBytes(b);
            Array.Copy(commonPrefix, 0, b, 0, commonPrefixLen);
            bytes[i] = new BytesRef(b);
        }

        Test(bytes, len);
    }

    public virtual void TestRandom()
    {
        int numIters = AtLeast(3);
        for (int iter = 0; iter < numIters; ++iter)
        {
            TestRandom(0, 10);
        }
    }

    public virtual void TestRandomWithLotsOfDuplicates()
    {
        int numIters = AtLeast(3);
        for (int iter = 0; iter < numIters; ++iter)
        {
            TestRandom(0, 2);
        }
    }

    public virtual void TestRandomWithSharedPrefix()
    {
        int numIters = AtLeast(3);
        for (int iter = 0; iter < numIters; ++iter)
        {
            TestRandom(TestUtil.NextInt(Random(), 1, 30), 10);
        }
    }

    public virtual void TestRandomWithSharedPrefixAndLotsOfDuplicates()
    {
        int numIters = AtLeast(3);
        for (int iter = 0; iter < numIters; ++iter)
        {
            TestRandom(TestUtil.NextInt(Random(), 1, 30), 2);
        }
    }
}