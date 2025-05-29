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
public class TestStableMSBRadixSorter : LuceneTestCase
{
    private void Test(BytesRef[] refs, int len)
    {
        BytesRef[] expected = ArrayUtil.CopyOfSubArray(refs, 0, len);
        DummyArrays.Sort(expected);
        int maxLength = 0;
        for (int i = 0; i < len; ++i)
        {
            BytesRef @ref = refs[i];
            maxLength = Math.Max(maxLength, @ref.length);
        }

        switch (Random().NextInt(3))
        {
            case 0:
                maxLength += TestUtil.NextInt(Random(), 1, 5);
                break;
            case 1:
                maxLength = int.MaxValue;
                break;
            default:
                // leave unchanged
                break;
        }

        int finalMaxLength = maxLength;
        new AnonymousStableMSBRadixSorter(maxLength, finalMaxLength, refs).Sort(0, len);
        BytesRef[] actual = ArrayUtil.CopyOfSubArray(refs, 0, len);
        AssertArrayEquals(expected, actual);
        // Verify that the arrays are not only equal after sorting with Arrays#sort and
        // StableMSBRadixSorter
        // but also that they have the very same instance at every index.
        // This is different from MSBRadixSorter which does not guarantee ordering of the same value.
        AssertEquals(expected.Length, actual.Length);
        for (int i = 0; i < expected.Length; i++)
        {
            AssertSame(expected[i].bytes, actual[i].bytes);
        }
    }

    private sealed class AnonymousStableMSBRadixSorter : StableMSBRadixSorter
    {
        private BytesRef[] temp;
        protected override int ByteAt(int i, int k)
        {
            AssertTrue(k < finalMaxLength);
            BytesRef @ref = refs[i];
            if (@ref.length <= k)
            {
                return -1;
            }

            return @ref.bytes[@ref.offset + k] & 0xff;
        }

        protected void Swap(int i, int j)
        {
            BytesRef tmp = refs[i];
            refs[i] = refs[j];
            refs[j] = tmp;
        }

        protected override void Save(int i, int j)
        {
            if (temp == null)
            {
                temp = new BytesRef[refs.length];
            }

            temp[j] = refs[i];
        }

        protected override void Restore(int i, int j)
        {
            if (temp != null)
            {
                Array.Copy(temp, i, refs, i, j - i);
            }
        }

        private readonly int maxLength;
        private readonly int finalMaxLength;
        private readonly BytesRef[] refs;
        public AnonymousStableMSBRadixSorter(int maxLength, int finalMaxLength, BytesRef[] refs) : base(maxLength)
        {
            this.maxLength = maxLength;
            this.finalMaxLength = finalMaxLength;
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
        for (int iter = 0; iter < 10; ++iter)
        {
            TestRandom(0, 10);
        }
    }

    public virtual void TestRandomWithLotsOfDuplicates()
    {
        for (int iter = 0; iter < 10; ++iter)
        {
            TestRandom(0, 2);
        }
    }

    public virtual void TestRandomWithSharedPrefix()
    {
        for (int iter = 0; iter < 10; ++iter)
        {
            TestRandom(TestUtil.NextInt(Random(), 1, 30), 10);
        }
    }

    public virtual void TestRandomWithSharedPrefixAndLotsOfDuplicates()
    {
        for (int iter = 0; iter < 10; ++iter)
        {
            TestRandom(TestUtil.NextInt(Random(), 1, 30), 2);
        }
    }

    public virtual void TestRandom2()
    {
        // how large our alphabet is
        int letterCount = TestUtil.NextInt(Random(), 2, 10);
        // how many substring fragments to use
        int substringCount = TestUtil.NextInt(Random(), 2, 10);
        HashSet<BytesRef> substringsSet = new HashSet();
        // how many strings to make
        int stringCount = AtLeast(10000);
        // System.out.println("letterCount=" + letterCount + " substringCount=" + substringCount + "
        // stringCount=" + stringCount);
        while (substringsSet.Count < substringCount)
        {
            int length = TestUtil.NextInt(Random(), 2, 10);
            byte[] bytes = new byte[length];
            for (int i = 0; i < length; i++)
            {
                bytes[i] = (byte)(Random().NextInt(letterCount));
            }

            BytesRef br = new BytesRef(bytes);
            substringsSet.Add(br); // System.out.println("add substring count=" + substringsSet.size() + ": " + br);
        }

        BytesRef[] substrings = substringsSet.ToArray(new BytesRef[substringsSet.Count]);
        double[] chance = new double[substrings.Length];
        double sum = 0.0;
        for (int i = 0; i < substrings.Length; i++)
        {
            chance[i] = Random().NextDouble();
            sum += chance[i];
        }

        // give each substring a random chance of occurring:
        double accum = 0.0;
        for (int i = 0; i < substrings.Length; i++)
        {
            accum += chance[i] / sum;
            chance[i] = accum;
        }

        HashSet<BytesRef> stringsSet = new HashSet();
        int iters = 0;
        while (stringsSet.Count < stringCount && iters < stringCount * 5)
        {
            int count = TestUtil.NextInt(Random(), 1, 5);
            BytesRefBuilder b = new BytesRefBuilder();
            for (int i = 0; i < count; i++)
            {
                double v = Random().NextDouble();
                accum = 0.0;
                for (int j = 0; j < substrings.Length; j++)
                {
                    accum += chance[j];
                    if (accum >= v)
                    {
                        b.Append(substrings[j]);
                        break;
                    }
                }
            }

            BytesRef br = b.ToBytesRef();
            stringsSet.Add(br);
            // System.out.println("add string count=" + stringsSet.size() + ": " + br);
            iters++;
        }

        Test(stringsSet.ToArray(new BytesRef[stringsSet.Count]), stringsSet.Count);
    }
}