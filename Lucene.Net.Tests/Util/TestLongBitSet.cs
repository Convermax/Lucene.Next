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
public class TestLongBitSet : LuceneTestCase
{
    internal virtual void DoGet(java.util.BitSet a, LongBitSet b)
    {
        AssertEquals(a.Cardinality(), b.Cardinality());
        long max = b.Length();
        for (int i = 0; i < max; i++)
        {
            if (a[i] != b[i])
            {
                Fail("mismatch: BitSet=[" + i + "]=" + a[i]);
            }
        }
    }

    internal virtual void DoNextSetBit(java.util.BitSet a, LongBitSet b)
    {
        AssertEquals(a.Cardinality(), b.Cardinality());
        int aa = -1;
        long bb = -1;
        do
        {
            aa = a.NextSetBit(aa + 1);
            bb = bb < b.Length() - 1 ? b.NextSetBit(bb + 1) : -1;
            AssertEquals(aa, bb);
        }
        while (aa >= 0);
    }

    internal virtual void DoPrevSetBit(java.util.BitSet a, LongBitSet b)
    {
        AssertEquals(a.Cardinality(), b.Cardinality());
        int aa = a.Count + Random().NextInt(100);
        long bb = aa;
        do
        {
            // aa = a.prevSetBit(aa-1);
            aa--;
            while ((aa >= 0) && (!a[aa]))
            {
                aa--;
            }

            if (b.Length() == 0)
            {
                bb = -1;
            }
            else if (bb > b.Length() - 1)
            {
                bb = b.PrevSetBit(b.Length() - 1);
            }
            else if (bb < 1)
            {
                bb = -1;
            }
            else
            {
                bb = bb >= 1 ? b.PrevSetBit(bb - 1) : -1;
            }

            AssertEquals(aa, bb);
        }
        while (aa >= 0);
    }

    internal virtual void DoRandomSets(int maxSize, int iter, int mode)
    {
        java.util.BitSet a0 = null;
        LongBitSet b0 = null;
        for (int i = 0; i < iter; i++)
        {
            int sz = TestUtil.NextInt(Random(), 2, maxSize);
            java.util.BitSet a = new java.util.BitSet(sz);
            LongBitSet b = new LongBitSet(sz);
            // test the various ways of setting bits
            if (sz > 0)
            {
                int nOper = Random().NextInt(sz);
                for (int j = 0; j < nOper; j++)
                {
                    int idx;
                    idx = Random().NextInt(sz);
                    a.Set(idx);
                    b.Set(idx);
                    idx = Random().NextInt(sz);
                    a.Clear(idx);
                    b.Clear(idx);
                    idx = Random().NextInt(sz);
                    a.Flip(idx, idx + 1);
                    b.Flip(idx, idx + 1);
                    idx = Random().NextInt(sz);
                    a.Flip(idx);
                    b.Flip(idx);
                    bool val2 = b[idx];
                    bool val = b.GetAndSet(idx);
                    AssertTrue(val2 == val);
                    AssertTrue(b[idx]);
                    if (!val)
                        b.Clear(idx);
                    AssertTrue(b[idx] == val);
                }
            }

            // test that the various ways of accessing the bits are equivalent
            DoGet(a, b);
            // test ranges, including possible extension
            int fromIndex, toIndex;
            fromIndex = Random().NextInt(sz / 2);
            toIndex = fromIndex + Random().NextInt(sz - fromIndex);
            java.util.BitSet aa = (java.util.BitSet)(a.Clone());
            aa.Flip(fromIndex, toIndex);
            LongBitSet bb = b.Clone();
            bb.Flip(fromIndex, toIndex);
            fromIndex = Random().NextInt(sz / 2);
            toIndex = fromIndex + Random().NextInt(sz - fromIndex);
            aa = (java.util.BitSet)(a.Clone());
            aa.Clear(fromIndex, toIndex);
            bb = b.Clone();
            bb.Clear(fromIndex, toIndex);
            // a problem here is from clear() or nextSetBit
            DoNextSetBit(aa, bb);
            DoPrevSetBit(aa, bb);
            fromIndex = Random().NextInt(sz / 2);
            toIndex = fromIndex + Random().NextInt(sz - fromIndex);
            aa = (java.util.BitSet)(a.Clone());
            aa[fromIndex] = toIndex;
            bb = b.Clone();
            bb[fromIndex] = toIndex;
            // a problem here is from set() or nextSetBit
            DoNextSetBit(aa, bb);
            DoPrevSetBit(aa, bb);
            if (b0 != null && b0.Length() <= b.Length())
            {
                AssertEquals(a.Cardinality(), b.Cardinality());
                java.util.BitSet a_and = (java.util.BitSet)(a.Clone());
                a_and.And(a0);
                java.util.BitSet a_or = (java.util.BitSet)(a.Clone());
                a_or.Or(a0);
                java.util.BitSet a_xor = (java.util.BitSet)(a.Clone());
                a_xor.Xor(a0);
                java.util.BitSet a_andn = (java.util.BitSet)(a.Clone());
                a_andn.AndNot(a0);
                LongBitSet b_and = b.Clone();
                AssertEquals(b, b_and);
                b_and.And(b0);
                LongBitSet b_or = b.Clone();
                b_or.Or(b0);
                LongBitSet b_xor = b.Clone();
                b_xor.Xor(b0);
                LongBitSet b_andn = b.Clone();
                b_andn.AndNot(b0);
                AssertEquals(a0.Cardinality(), b0.Cardinality());
                AssertEquals(a_or.Cardinality(), b_or.Cardinality());
                AssertEquals(a_and.Cardinality(), b_and.Cardinality());
                AssertEquals(a_or.Cardinality(), b_or.Cardinality());
                AssertEquals(a_xor.Cardinality(), b_xor.Cardinality());
                AssertEquals(a_andn.Cardinality(), b_andn.Cardinality());
            }

            a0 = a;
            b0 = b;
        }
    }

    // large enough to flush obvious bugs, small enough to run in <.5 sec as part of a
    // larger testsuite.
    public virtual void TestSmall()
    {
        int iters = TEST_NIGHTLY ? AtLeast(1000) : 100;
        DoRandomSets(AtLeast(1200), iters, 1);
        DoRandomSets(AtLeast(1200), iters, 2);
    }

    public virtual void TestEquals()
    {
        // This test can't handle numBits==0:
        int numBits = Random().NextInt(2000) + 1;
        LongBitSet b1 = new LongBitSet(numBits);
        LongBitSet b2 = new LongBitSet(numBits);
        AssertTrue(b1.Equals(b2));
        AssertTrue(b2.Equals(b1));
        for (int iter = 0; iter < 10 * RANDOM_MULTIPLIER; iter++)
        {
            int idx = Random().NextInt(numBits);
            if (!b1[idx])
            {
                b1.Set(idx);
                AssertFalse(b1.Equals(b2));
                AssertFalse(b2.Equals(b1));
                b2.Set(idx);
                AssertTrue(b1.Equals(b2));
                AssertTrue(b2.Equals(b1));
            }
        }

        // try different type of object
        AssertFalse(b1.Equals(new object ()));
    }

    public virtual void TestHashCodeEquals()
    {
        // This test can't handle numBits==0:
        int numBits = Random().NextInt(2000) + 1;
        LongBitSet b1 = new LongBitSet(numBits);
        LongBitSet b2 = new LongBitSet(numBits);
        AssertTrue(b1.Equals(b2));
        AssertTrue(b2.Equals(b1));
        for (int iter = 0; iter < 10 * RANDOM_MULTIPLIER; iter++)
        {
            int idx = Random().NextInt(numBits);
            if (!b1[idx])
            {
                b1.Set(idx);
                AssertFalse(b1.Equals(b2));
                AssertFalse(b1.GetHashCode() == b2.GetHashCode());
                b2.Set(idx);
                AssertEquals(b1, b2);
                AssertEquals(b1.GetHashCode(), b2.GetHashCode());
            }
        }
    }

    public virtual void TestTooLarge()
    {
        Exception e = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            new LongBitSet(LongBitSet.MAX_NUM_BITS + 1);
        }));
        AssertTrue(e.GetMessage().StartsWith("numBits must be 0 .. "));
    }

    public virtual void TestNegativeNumBits()
    {
        Exception e = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            new LongBitSet(-17);
        }));
        AssertTrue(e.GetMessage().StartsWith("numBits must be 0 .. "));
    }

    public virtual void TestSmallBitSets()
    {
        // Make sure size 0-10 bit sets are OK:
        for (int numBits = 0; numBits < 10; numBits++)
        {
            LongBitSet b1 = new LongBitSet(numBits);
            LongBitSet b2 = new LongBitSet(numBits);
            AssertTrue(b1.Equals(b2));
            AssertEquals(b1.GetHashCode(), b2.GetHashCode());
            AssertEquals(0, b1.Cardinality());
            if (numBits > 0)
            {
                b1[0] = numBits;
                AssertEquals(numBits, b1.Cardinality());
                b1.Flip(0, numBits);
                AssertEquals(0, b1.Cardinality());
            }
        }
    }

    private LongBitSet MakeLongBitSet(int[] a, int numBits)
    {
        LongBitSet bs;
        if (Random().NextBoolean())
        {
            int bits2words = LongBitSet.Bits2words(numBits);
            long[] words = new long[bits2words + Random().NextInt(100)];
            bs = new LongBitSet(words, numBits);
        }
        else
        {
            bs = new LongBitSet(numBits);
        }

        foreach (int e in a)
        {
            bs.Set(e);
        }

        return bs;
    }

    private java.util.BitSet MakeBitSet(int[] a)
    {
        java.util.BitSet bs = new java.util.BitSet();
        foreach (int e in a)
        {
            bs.Set(e);
        }

        return bs;
    }

    private void CheckPrevSetBitArray(int[] a, int numBits)
    {
        LongBitSet obs = MakeLongBitSet(a, numBits);
        java.util.BitSet bs = MakeBitSet(a);
        DoPrevSetBit(bs, obs);
    }

    public virtual void TestPrevSetBit()
    {
        CheckPrevSetBitArray(new int[] { }, 0);
        CheckPrevSetBitArray(new int[] { 0 }, 1);
        CheckPrevSetBitArray(new int[] { 0, 2 }, 3);
    }

    private void CheckNextSetBitArray(int[] a, int numBits)
    {
        LongBitSet obs = MakeLongBitSet(a, numBits);
        java.util.BitSet bs = MakeBitSet(a);
        DoNextSetBit(bs, obs);
    }

    public virtual void TestNextBitSet()
    {
        int[] setBits = new int[0 + Random().NextInt(1000)];
        for (int i = 0; i < setBits.Length; i++)
        {
            setBits[i] = Random().NextInt(setBits.Length);
        }

        CheckNextSetBitArray(setBits, setBits.Length + Random().NextInt(10));
        CheckNextSetBitArray(new int[0], setBits.Length + Random().NextInt(10));
    }

    public virtual void TestEnsureCapacity()
    {
        LongBitSet bits = new LongBitSet(5);
        bits.Set(1);
        bits.Set(4);
        // grow within the word
        LongBitSet newBits = LongBitSet.EnsureCapacity(bits, 8);
        AssertTrue(newBits[1]);
        AssertTrue(newBits[4]);
        newBits.Clear(1);
        // we align to 64-bits, so even though it shouldn't have, it re-allocated a long[1]
        AssertTrue(bits[1]);
        AssertFalse(newBits[1]);
        newBits.Set(1);
        // reuse
        newBits = LongBitSet.EnsureCapacity(newBits, newBits.Length() - 2);
        AssertTrue(newBits[1]);
        bits.Set(1);
        // grow beyond one word
        newBits = LongBitSet.EnsureCapacity(bits, 72);
        AssertTrue(newBits[1]);
        AssertTrue(newBits[4]);
        newBits.Clear(1);
        // we grew the long[], so it's not shared
        AssertTrue(bits[1]);
        AssertFalse(newBits[1]);
    }

    [Monster("needs hundreds of MB of heap")]
    public virtual void TestHugeCapacity()
    {
        long moreThanMaxInt = (long)(int.MaxValue) + 5;
        LongBitSet bits = new LongBitSet(42);
        AssertEquals(42, bits.Length());
        LongBitSet hugeBits = LongBitSet.EnsureCapacity(bits, moreThanMaxInt);
        AssertTrue(hugeBits.Length() >= moreThanMaxInt);
    }

    public virtual void TestBits2Words()
    {
        AssertEquals(0, LongBitSet.Bits2words(0));
        AssertEquals(1, LongBitSet.Bits2words(1));
        // ...
        AssertEquals(1, LongBitSet.Bits2words(64));
        AssertEquals(2, LongBitSet.Bits2words(65));
        // ...
        AssertEquals(2, LongBitSet.Bits2words(128));
        AssertEquals(3, LongBitSet.Bits2words(129));
        // ...
        // == 1L << 31
        AssertEquals(1 << (31 - 6), LongBitSet.Bits2words((long)(int.MaxValue) + 1));
        AssertEquals((1 << (31 - 6)) + 1, LongBitSet.Bits2words((long)(int.MaxValue) + 2)); // == (1L << 31) + 1
        // ...
        AssertEquals(1 << (32 - 6), LongBitSet.Bits2words(1L << 32));
        AssertEquals((1 << (32 - 6)) + 1, LongBitSet.Bits2words((1L << 32)) + 1);
        // ensure the claimed max num_bits doesn't throw exc; we can't enforce exact values here
        // because the value variees with JVM:
        AssertTrue(LongBitSet.Bits2words(LongBitSet.MAX_NUM_BITS) > 0);
    }
}