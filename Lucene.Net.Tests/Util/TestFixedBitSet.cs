using Lucene.Search;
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
public class TestFixedBitSet : BaseBitSetTestCase<FixedBitSet>
{
    public override FixedBitSet CopyOf(Lucene.Util.BitSet bs, int length)
    {
        FixedBitSet set = new FixedBitSet(length);
        for (int doc = bs.NextSetBit(0); doc != DocIdSetIterator.NO_MORE_DOCS; doc = doc + 1 >= length ? DocIdSetIterator.NO_MORE_DOCS : bs.NextSetBit(doc + 1))
        {
            set.Set(doc);
        }

        return set;
    }

    public virtual void TestApproximateCardinality()
    {
        // The approximate cardinality works in such a way that it should be pretty accurate on a bitset
        // whose bits are uniformly distributed.
        FixedBitSet set = new FixedBitSet(TestUtil.NextInt(Random(), 100000, 200000));
        int first = Random().NextInt(10);
        int interval = TestUtil.NextInt(Random(), 10, 20);
        for (int i = first; i < set.Length(); i += interval)
        {
            set.Set(i);
        }

        int cardinality = set.Cardinality();
        // 5% error at most
        AssertEquals(cardinality, set.ApproximateCardinality(), cardinality / 20);
    }

    internal virtual void DoGet(java.util.BitSet a, FixedBitSet b)
    {
        AssertEquals(a.Cardinality(), b.Cardinality());
        int max = b.Length();
        for (int i = 0; i < max; i++)
        {
            if (a[i] != b[i])
            {
                Fail("mismatch: BitSet=[" + i + "]=" + a[i]);
            }
        }
    }

    internal virtual void DoNextSetBit(java.util.BitSet a, FixedBitSet b)
    {
        AssertEquals(a.Cardinality(), b.Cardinality());
        int aa = -1;
        int bb = -1;
        do
        {
            aa = a.NextSetBit(aa + 1);
            if (aa == -1)
            {
                aa = DocIdSetIterator.NO_MORE_DOCS;
            }

            bb = bb < b.Length() - 1 ? b.NextSetBit(bb + 1) : DocIdSetIterator.NO_MORE_DOCS;
            AssertEquals(aa, bb);
        }
        while (aa != DocIdSetIterator.NO_MORE_DOCS);
    }

    internal virtual void DoNextClearBit(java.util.BitSet a, FixedBitSet b)
    {
        AssertEquals(a.Cardinality(), b.Cardinality());
        int len = b.Length();
        int aa = -1;
        int bb = -1;
        do
        {
            int from = aa + 1;
            if (from >= len)
            {
                aa = DocIdSetIterator.NO_MORE_DOCS;
            }
            else
            {
                int nc = a.NextClearBit(from);
                aa = nc < len ? nc : DocIdSetIterator.NO_MORE_DOCS;
            }

            bb = bb < len - 1 ? b.NextClearBit(bb + 1) : DocIdSetIterator.NO_MORE_DOCS;
            AssertEquals(aa, bb);
        }
        while (aa != DocIdSetIterator.NO_MORE_DOCS);
    }

    internal virtual void DoPrevSetBit(java.util.BitSet a, FixedBitSet b)
    {
        AssertEquals(a.Cardinality(), b.Cardinality());
        int aa = a.Count + Random().NextInt(100);
        int bb = aa;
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

    // test interleaving different FixedBitSetIterator.next()/skipTo()
    internal virtual void DoIterate(java.util.BitSet a, FixedBitSet b)
    {
        AssertEquals(a.Cardinality(), b.Cardinality());
        int aa = -1, bb = -1;
        DocIdSetIterator iterator = new BitSetIterator(b, 0);
        do
        {
            aa = a.NextSetBit(aa + 1);
            bb = Random().NextBoolean() ? iterator.NextDoc() : iterator.Advance(bb + 1);
            AssertEquals(aa == -1 ? DocIdSetIterator.NO_MORE_DOCS : aa, bb);
        }
        while (aa >= 0);
    }

    internal virtual void DoRandomSets(int maxSize, int iter)
    {
        java.util.BitSet a0 = null;
        FixedBitSet b0 = null;
        for (int i = 0; i < iter; i++)
        {
            int sz = TestUtil.NextInt(Random(), 2, maxSize);
            java.util.BitSet a = new java.util.BitSet(sz);
            FixedBitSet b = new FixedBitSet(sz);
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
            FixedBitSet bb = b.Clone();
            bb.Flip(fromIndex, toIndex);
            // a problem here is from flip or doIterate
            DoIterate(aa, bb);
            fromIndex = Random().NextInt(sz / 2);
            toIndex = fromIndex + Random().NextInt(sz - fromIndex);
            aa = (java.util.BitSet)(a.Clone());
            aa.Clear(fromIndex, toIndex);
            bb = b.Clone();
            bb.Clear(fromIndex, toIndex);
            // a problem here is from clear() or nextSetBit
            DoNextSetBit(aa, bb);
            DoNextClearBit(aa, bb);
            DoPrevSetBit(aa, bb);
            fromIndex = Random().NextInt(sz / 2);
            toIndex = fromIndex + Random().NextInt(sz - fromIndex);
            aa = (java.util.BitSet)(a.Clone());
            aa[fromIndex] = toIndex;
            bb = b.Clone();
            bb[fromIndex] = toIndex;
            // a problem here is from set() or nextSetBit
            DoNextSetBit(aa, bb);
            DoNextClearBit(aa, bb);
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
                FixedBitSet b_and = b.Clone();
                AssertEquals(b, b_and);
                b_and.And(b0);
                FixedBitSet b_or = b.Clone();
                b_or.Or(b0);
                FixedBitSet b_xor = b.Clone();
                b_xor.Xor(b0);
                FixedBitSet b_andn = b.Clone();
                b_andn.AndNot(b0);
                AssertEquals(a0.Cardinality(), b0.Cardinality());
                AssertEquals(a_or.Cardinality(), b_or.Cardinality());
                DoIterate(a_and, b_and);
                DoIterate(a_or, b_or);
                DoIterate(a_andn, b_andn);
                DoIterate(a_xor, b_xor);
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
        DoRandomSets(AtLeast(1200), iters);
    }

    public virtual void TestEquals()
    {
        // This test can't handle numBits==0:
        int numBits = Random().NextInt(2000) + 1;
        FixedBitSet b1 = new FixedBitSet(numBits);
        FixedBitSet b2 = new FixedBitSet(numBits);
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
        FixedBitSet b1 = new FixedBitSet(numBits);
        FixedBitSet b2 = new FixedBitSet(numBits);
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

    public virtual void TestSmallBitSets()
    {
        // Make sure size 0-10 bit sets are OK:
        for (int numBits = 0; numBits < 10; numBits++)
        {
            FixedBitSet b1 = new FixedBitSet(numBits);
            FixedBitSet b2 = new FixedBitSet(numBits);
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

    private FixedBitSet MakeFixedBitSet(int[] a, int numBits)
    {
        FixedBitSet bs;
        if (Random().NextBoolean())
        {
            int bits2words = FixedBitSet.Bits2words(numBits);
            long[] words = new long[bits2words + Random().NextInt(100)];
            bs = new FixedBitSet(words, numBits);
        }
        else
        {
            bs = new FixedBitSet(numBits);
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
        FixedBitSet obs = MakeFixedBitSet(a, numBits);
        java.util.BitSet bs = MakeBitSet(a);
        DoPrevSetBit(bs, obs);
    }

    public override void TestPrevSetBit()
    {
        CheckPrevSetBitArray(new int[] { }, 0);
        CheckPrevSetBitArray(new int[] { 0 }, 1);
        CheckPrevSetBitArray(new int[] { 0, 2 }, 3);
    }

    private void CheckNextSetBitArray(int[] a, int numBits)
    {
        FixedBitSet obs = MakeFixedBitSet(a, numBits);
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
        FixedBitSet bits = new FixedBitSet(5);
        bits.Set(1);
        bits.Set(4);
        // grow within the word
        FixedBitSet newBits = FixedBitSet.EnsureCapacity(bits, 8);
        AssertTrue(newBits[1]);
        AssertTrue(newBits[4]);
        newBits.Clear(1);
        // we align to 64-bits, so even though it shouldn't have, it re-allocated a long[1]
        AssertTrue(bits[1]);
        AssertFalse(newBits[1]);
        newBits.Set(1);
        // reuse
        newBits = FixedBitSet.EnsureCapacity(newBits, newBits.Length() - 2);
        AssertTrue(newBits[1]);
        bits.Set(1);
        // grow beyond one word
        newBits = FixedBitSet.EnsureCapacity(bits, 72);
        AssertTrue(newBits[1]);
        AssertTrue(newBits[4]);
        newBits.Clear(1);
        // we grew the long[], so it's not shared
        AssertTrue(bits[1]);
        AssertFalse(newBits[1]);
    }

    public virtual void TestBits2Words()
    {
        AssertEquals(0, FixedBitSet.Bits2words(0));
        AssertEquals(1, FixedBitSet.Bits2words(1));
        // ...
        AssertEquals(1, FixedBitSet.Bits2words(64));
        AssertEquals(2, FixedBitSet.Bits2words(65));
        // ...
        AssertEquals(2, FixedBitSet.Bits2words(128));
        AssertEquals(3, FixedBitSet.Bits2words(129));
        // ...
        AssertEquals(1024, FixedBitSet.Bits2words(65536));
        AssertEquals(1025, FixedBitSet.Bits2words(65537));
        // ...
        AssertEquals(1 << (31 - 6), FixedBitSet.Bits2words(int.MaxValue));
    }

    private int[] MakeIntArray(Random random, int count, int min, int max)
    {
        int[] rv = new int[count];
        for (int i = 0; i < count; ++i)
        {
            rv[i] = TestUtil.NextInt(random, min, max);
        }

        return rv;
    }

    // Demonstrates that the presence of ghost bits in the last used word can cause spurious failures
    public virtual void TestIntersectionCount()
    {
        Random random = Random();
        int numBits1 = TestUtil.NextInt(random, 1000, 2000);
        int numBits2 = TestUtil.NextInt(random, 1000, 2000);
        int count1 = TestUtil.NextInt(random, 0, numBits1 - 1);
        int count2 = TestUtil.NextInt(random, 0, numBits2 - 1);
        int[] bits1 = MakeIntArray(random, count1, 0, numBits1 - 1);
        int[] bits2 = MakeIntArray(random, count2, 0, numBits2 - 1);
        FixedBitSet fixedBitSet1 = MakeFixedBitSet(bits1, numBits1);
        FixedBitSet fixedBitSet2 = MakeFixedBitSet(bits2, numBits2);
        long intersectionCount = FixedBitSet.IntersectionCount(fixedBitSet1, fixedBitSet2);
        java.util.BitSet bitSet1 = MakeBitSet(bits1);
        java.util.BitSet bitSet2 = MakeBitSet(bits2);
        bitSet1.And(bitSet2);
        AssertEquals(bitSet1.Cardinality(), intersectionCount);
    }

    public virtual void TestAndNot()
    {
        Random random = Random();
        int numBits2 = TestUtil.NextInt(random, 1000, 2000);
        int numBits1 = TestUtil.NextInt(random, 1000, numBits2);
        int count1 = TestUtil.NextInt(random, 0, numBits1 - 1);
        int count2 = TestUtil.NextInt(random, 0, numBits2 - 1);
        int min = TestUtil.NextInt(random, 0, numBits1 - 1);
        int offSetWord1 = min >> 6;
        int offset1 = offSetWord1 << 6;
        int[] bits1 = MakeIntArray(random, count1, min, numBits1 - 1);
        int[] bits2 = MakeIntArray(random, count2, 0, numBits2 - 1);
        java.util.BitSet bitSet1 = MakeBitSet(bits1);
        java.util.BitSet bitSet2 = MakeBitSet(bits2);
        bitSet2.AndNot(bitSet1);
        {
            // test BitSetIterator
            FixedBitSet fixedBitSet2 = MakeFixedBitSet(bits2, numBits2);
            DocIdSetIterator disi = new BitSetIterator(MakeFixedBitSet(bits1, numBits1), count1);
            fixedBitSet2.AndNot(disi);
            DoGet(bitSet2, fixedBitSet2);
        }

        {
            // test DocBaseBitSetIterator
            FixedBitSet fixedBitSet2 = MakeFixedBitSet(bits2, numBits2);
            int[] offsetBits = DummyArrays.Stream(bits1).Map(((i) => i - offset1)).ToArray();
            DocIdSetIterator disi = new DocBaseBitSetIterator(MakeFixedBitSet(offsetBits, numBits1 - offset1), count1, offset1);
            fixedBitSet2.AndNot(disi);
            DoGet(bitSet2, fixedBitSet2);
        }

        {
            // test other
            FixedBitSet fixedBitSet2 = MakeFixedBitSet(bits2, numBits2);
            int[] sorted = new int[bits1.Length + 1];
            Array.Copy(bits1, 0, sorted, 0, bits1.Length);
            sorted[bits1.Length] = DocIdSetIterator.NO_MORE_DOCS;
            DocIdSetIterator disi = new IntArrayDocIdSet.IntArrayDocIdSetIterator(sorted, count1);
            fixedBitSet2.AndNot(disi);
            DoGet(bitSet2, fixedBitSet2);
        }
    }

    // Demonstrates that the presence of ghost bits in the last used word can cause spurious failures
    public virtual void TestUnionCount()
    {
        Random random = Random();
        int numBits1 = TestUtil.NextInt(random, 1000, 2000);
        int numBits2 = TestUtil.NextInt(random, 1000, 2000);
        int count1 = TestUtil.NextInt(random, 0, numBits1 - 1);
        int count2 = TestUtil.NextInt(random, 0, numBits2 - 1);
        int[] bits1 = MakeIntArray(random, count1, 0, numBits1 - 1);
        int[] bits2 = MakeIntArray(random, count2, 0, numBits2 - 1);
        FixedBitSet fixedBitSet1 = MakeFixedBitSet(bits1, numBits1);
        FixedBitSet fixedBitSet2 = MakeFixedBitSet(bits2, numBits2);
        long unionCount = FixedBitSet.UnionCount(fixedBitSet1, fixedBitSet2);
        java.util.BitSet bitSet1 = MakeBitSet(bits1);
        java.util.BitSet bitSet2 = MakeBitSet(bits2);
        bitSet1.Or(bitSet2);
        AssertEquals(bitSet1.Cardinality(), unionCount);
    }

    // Demonstrates that the presence of ghost bits in the last used word can cause spurious failures
    public virtual void TestAndNotCount()
    {
        Random random = Random();
        int numBits1 = TestUtil.NextInt(random, 1000, 2000);
        int numBits2 = TestUtil.NextInt(random, 1000, 2000);
        int count1 = TestUtil.NextInt(random, 0, numBits1 - 1);
        int count2 = TestUtil.NextInt(random, 0, numBits2 - 1);
        int[] bits1 = MakeIntArray(random, count1, 0, numBits1 - 1);
        int[] bits2 = MakeIntArray(random, count2, 0, numBits2 - 1);
        FixedBitSet fixedBitSet1 = MakeFixedBitSet(bits1, numBits1);
        FixedBitSet fixedBitSet2 = MakeFixedBitSet(bits2, numBits2);
        long andNotCount = FixedBitSet.AndNotCount(fixedBitSet1, fixedBitSet2);
        java.util.BitSet bitSet1 = MakeBitSet(bits1);
        java.util.BitSet bitSet2 = MakeBitSet(bits2);
        bitSet1.AndNot(bitSet2);
        AssertEquals(bitSet1.Cardinality(), andNotCount);
    }

    public virtual void TestCopyOf()
    {
        Random random = Random();
        int numBits = TestUtil.NextInt(random, 1000, 2000);
        int count = TestUtil.NextInt(random, 0, numBits - 1);
        int[] bits = MakeIntArray(random, count, 0, numBits - 1);
        FixedBitSet fixedBitSet = new FixedBitSet(numBits);
        foreach (int e in bits)
        {
            fixedBitSet.Set(e);
        }

        foreach (bool readOnly in new bool[]
        {
            false,
            true
        }

        )
        {
            Bits bitsToCopy = readOnly ? fixedBitSet.AsReadOnlyBits() : fixedBitSet;
            FixedBitSet mutableCopy = FixedBitSet.CopyOf(bitsToCopy);
            AssertNotSame(mutableCopy, bitsToCopy);
            AssertEquals(mutableCopy, fixedBitSet);
        }

        Bits bitsToCopy = new AnonymousBits(fixedBitSet);
        FixedBitSet mutableCopy = FixedBitSet.CopyOf(bitsToCopy);
        AssertNotSame(bitsToCopy, mutableCopy);
        AssertNotSame(fixedBitSet, mutableCopy);
        AssertEquals(mutableCopy, fixedBitSet);
    }

    private sealed class AnonymousBits : Bits
    {
        public bool Get(int index)
        {
            return fixedBitSet[index];
        }

        public int Length()
        {
            return fixedBitSet.Length();
        }

        private readonly FixedBitSet fixedBitSet;
        public AnonymousBits(FixedBitSet fixedBitSet)
        {
            this.fixedBitSet = fixedBitSet;
        }
    }

    public virtual void TestAsBits()
    {
        FixedBitSet set = new FixedBitSet(10);
        set.Set(3);
        set.Set(4);
        set.Set(9);
        Bits bits = set.AsReadOnlyBits();
        AssertFalse(bits is FixedBitSet);
        AssertEquals(set.Length(), bits.Length());
        for (int i = 0; i < set.Length(); ++i)
        {
            AssertEquals(set[i], bits[i]);
        }

        // Further changes are reflected
        set.Set(5);
        AssertTrue(bits[5]);
    }

    public virtual void TestScanIsEmpty()
    {
        FixedBitSet set = new FixedBitSet(0);
        AssertTrue(set.ScanIsEmpty());
        set = new FixedBitSet(13);
        AssertTrue(set.ScanIsEmpty());
        set.Set(10);
        AssertFalse(set.ScanIsEmpty());
        set = new FixedBitSet(1024);
        AssertTrue(set.ScanIsEmpty());
        set.Set(3);
        AssertFalse(set.ScanIsEmpty());
        set.Clear(3);
        set.Set(1020);
        AssertFalse(set.ScanIsEmpty());
        set = new FixedBitSet(1030);
        AssertTrue(set.ScanIsEmpty());
        set.Set(3);
        AssertFalse(set.ScanIsEmpty());
        set.Clear(3);
        set.Set(1028);
        AssertFalse(set.ScanIsEmpty());
    }

    public virtual void TestOrRange()
    {
        FixedBitSet dest = new FixedBitSet(1000);
        FixedBitSet source = new FixedBitSet(10000);
        for (int i = 0; i < source.Length(); i += 3)
        {
            source.Set(i);
        }

        // Test all possible alignments, and both a "short" (less than 64) and a long length.
        for (int sourceFrom = 64; sourceFrom < 128; ++sourceFrom)
        {
            for (int destFrom = 256; destFrom < 320; ++destFrom)
            {
                foreach (int length in new int[]
                {
                    0,
                    TestUtil.NextInt(Random(), 1, (sizeof(long) * 8) - 1),
                    TestUtil.NextInt(Random(), (sizeof(long) * 8), 512)
                }

                )
                {
                    dest.Clear();
                    for (int i = 0; i < dest.Length(); i += 10)
                    {
                        dest.Set(i);
                    }

                    FixedBitSet.OrRange(source, sourceFrom, dest, destFrom, length);
                    for (int i = 0; i < dest.Length(); ++i)
                    {
                        bool destSet = i % 10 == 0;
                        if (i < destFrom || i >= destFrom + length)
                        {
                            // Outside of the range, unmodified
                            AssertEquals("" + i, destSet, dest[i]);
                        }
                        else
                        {
                            bool sourceSet = source[sourceFrom + (i - destFrom)];
                            AssertEquals(sourceSet || destSet, dest[i]);
                        }
                    }
                }
            }
        }
    }

    public virtual void TestAndRange()
    {
        FixedBitSet dest = new FixedBitSet(1000);
        FixedBitSet source = new FixedBitSet(10000);
        for (int i = 0; i < source.Length(); i += 3)
        {
            source.Set(i);
        }

        // Test all possible alignments, and both a "short" (less than 64) and a long length.
        for (int sourceFrom = 64; sourceFrom < 128; ++sourceFrom)
        {
            for (int destFrom = 256; destFrom < 320; ++destFrom)
            {
                foreach (int length in new int[]
                {
                    0,
                    TestUtil.NextInt(Random(), 1, (sizeof(long) * 8) - 1),
                    TestUtil.NextInt(Random(), (sizeof(long) * 8), 512)
                }

                )
                {
                    dest.Clear();
                    for (int i = 0; i < dest.Length(); i += 2)
                    {
                        dest.Set(i);
                    }

                    FixedBitSet.AndRange(source, sourceFrom, dest, destFrom, length);
                    for (int i = 0; i < dest.Length(); ++i)
                    {
                        bool destSet = i % 2 == 0;
                        if (i < destFrom || i >= destFrom + length)
                        {
                            // Outside of the range, unmodified
                            AssertEquals("" + i, destSet, dest[i]);
                        }
                        else
                        {
                            bool sourceSet = source[sourceFrom + (i - destFrom)];
                            AssertEquals("" + i, sourceSet && destSet, dest[i]);
                        }
                    }
                }
            }
        }
    }

    private static int SlowCardinality(FixedBitSet bitSet, int from, int to)
    {
        BitSetIterator iterator = new BitSetIterator(bitSet, bitSet.Cardinality());
        int cardinality = 0;
        for (int i = iterator.Advance(from); i < to; i = iterator.NextDoc())
        {
            cardinality += 1;
        }

        return cardinality;
    }

    public virtual void TestRangeCardinality()
    {
        FixedBitSet bitSet = new FixedBitSet(0);
        AssertEquals(0, bitSet.Cardinality(0, 0));
        bitSet = new FixedBitSet(TestUtil.NextInt(Random(), 64, 4096));
        for (int i = 0; i < bitSet.Length(); i += TestUtil.NextInt(Random(), 1, 16))
        {
            bitSet.Set(i);
        }

        AssertEquals(0, bitSet.Cardinality(0, 0));
        AssertEquals(0, bitSet.Cardinality(bitSet.Length(), bitSet.Length()));
        AssertEquals(SlowCardinality(bitSet, 0, 1), bitSet.Cardinality(0, 1));
        AssertEquals(SlowCardinality(bitSet, bitSet.Length() - 1, bitSet.Length()), bitSet.Cardinality(bitSet.Length() - 1, bitSet.Length()));
        AssertEquals(SlowCardinality(bitSet, 0, 63), bitSet.Cardinality(0, 63));
        AssertEquals(SlowCardinality(bitSet, bitSet.Length() - 63, bitSet.Length()), bitSet.Cardinality(bitSet.Length() - 63, bitSet.Length()));
        AssertEquals(SlowCardinality(bitSet, 1, bitSet.Length() - 1), bitSet.Cardinality(1, bitSet.Length() - 1));
    }

    public virtual void TestForEach()
    {
        FixedBitSet bitSet = new FixedBitSet(TestUtil.NextInt(Random(), 64, 4096));
        for (int i = 0; i < bitSet.Length(); i += TestUtil.NextInt(Random(), 1, 16))
        {
            bitSet.Set(i);
        }

        for (int iter = 0; iter < 100; ++iter)
        {
            int from = TestUtil.NextInt(Random(), 0, bitSet.Length());
            int to = TestUtil.NextInt(Random(), from, bitSet.Length());
            DoTestForEach(bitSet, from, to);
        }
    }

    private void DoTestForEach(FixedBitSet bitSet, int from, int to)
    {
        int @base = TestUtil.NextInt(Random(), 0, 100);
        IList<int> expected = new List();
        BitSetIterator iterator = new BitSetIterator(bitSet, bitSet.ApproximateCardinality());
        for (int doc = iterator.Advance(from); doc < to; doc = iterator.NextDoc())
        {
            expected.Add(@base + doc);
        }

        IList<int> actual = new List();
        bitSet.ForEach(from, to, @base, actual.Add());
        AssertEquals(expected, actual);
    }

    public virtual void TestIntoArray()
    {
        for (int outerIter = 0; outerIter < 100; outerIter++)
        {
            int numBits = TestUtil.NextInt(Random(), 10, 1000);
            int numSetBits = TestUtil.NextInt(Random(), 0, numBits);
            FixedBitSet bitSet = new FixedBitSet(numBits);
            while (bitSet.Cardinality() < numSetBits)
            {
                bitSet.Set(Random().NextInt(bitSet.Length()));
            }

            for (int innerIter = 0; innerIter < 100; ++innerIter)
            {
            }

            int[] array = new int[TestUtil.NextInt(Random(), 0, numSetBits + 10)];
            int from, to;
            if (Random().NextBoolean())
            {
                from = 0;
                to = bitSet.Length();
            }
            else
            {
                from = Random().NextInt(bitSet.Length());
                to = from + Random().NextInt(bitSet.Length() - from);
            }

            int @base = Random().NextInt(1000);
            int size = bitSet.IntoArray(from, to, @base, array);
            if (size < array.Length)
            {
                // All set bits should have been copied
                AssertEquals(bitSet.Cardinality(from, to), size);
            }

            int[] index = new int[]
            {
                0
            };
            bitSet.ForEach(from, to, @base, ((bit) =>
            {
                if (index[0] < array.length)
                {
                    AssertEquals(bit, array[index[0]++]);
                }
            }));
            AssertEquals(size, index[0]);
        }
    }

    /// <summary>
    /// Tests that orMask produces the same result as setting bits individually.
    /// </summary>
    public virtual void TestOrMask()
    {
        Random rng = Random();
        // Test with various mask lengths (simulating 2/4/8 SIMD lanes) and all alignments
        foreach (int maskLen in new int[]
        {
            2,
            4,
            8
        }

        )
        {
            // Test all possible bit offsets within a word (0-63) to cover alignment cases
            for (int startBit = 0; startBit < 128; startBit++)
            {
                long mask = rng.NextLong() & ((1L << maskLen) - 1);
                FixedBitSet fast = new FixedBitSet(256);
                FixedBitSet slow = new FixedBitSet(256);
                // This is done to ensure some bits are already set and get don't wiped off.
                for (int i = 0; i < 256; i += 7)
                {
                    fast.Set(i);
                    slow.Set(i);
                }

                // Fast path: orMask
                fast.OrMask(startBit, mask, maskLen);
                // Slow path: per-bit set
                long m = mask;
                while (m != 0)
                {
                    int bit = Long.NumberOfTrailingZeros(m);
                    slow.Set(startBit + bit);
                    m &= m - 1;
                }

                // Verify fast and slow path bit matches
                AssertEquals("orMask mismatch: startBit=" + startBit + ", mask=0b" + Long.ToBinaryString(mask) + ", maskLen=" + maskLen, slow, fast);
            }
        }
    }

    /// <summary>
    /// Tests orMask at word boundaries (straddling two longs).
    /// </summary>
    public virtual void TestOrMaskStraddling()
    {
        // Force straddling: startBit near end of a 64-bit word
        foreach (int maskLen in new int[]
        {
            4,
            8
        }

        )
        {
            for (int bitOffset = 64 - maskLen + 1; bitOffset < 64; bitOffset++)
            {
                // positions 61-63 for maskLen=4, 57-63 for maskLen=8
                // all bits set
                long mask = (1L << maskLen) - 1;
                FixedBitSet fast = new FixedBitSet(128);
                fast.OrMask(bitOffset, mask, maskLen);
                FixedBitSet slow = new FixedBitSet(128);
                for (int i = 0; i < maskLen; i++)
                {
                    slow.Set(bitOffset + i);
                }

                AssertEquals("Straddling mismatch: startBit=" + bitOffset + ", maskLen=" + maskLen, slow, fast);
            }
        }
    }
}