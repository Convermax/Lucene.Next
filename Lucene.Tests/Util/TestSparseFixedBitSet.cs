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
public class TestSparseFixedBitSet : BaseBitSetTestCase<SparseFixedBitSet>
{
    public override SparseFixedBitSet CopyOf(Lucene.Util.BitSet bs, int length)
    {
        SparseFixedBitSet set = new SparseFixedBitSet(length);
        for (int doc = bs.NextSetBit(0); doc != DocIdSetIterator.NO_MORE_DOCS; doc = doc + 1 >= length ? DocIdSetIterator.NO_MORE_DOCS : bs.NextSetBit(doc + 1))
        {
            set.Set(doc);
        }

        return set;
    }

    protected override void AssertEquals(Lucene.Util.BitSet set1, SparseFixedBitSet set2, int maxDoc)
    {
        base.AssertEquals(set1, set2, maxDoc);
        // check invariants of the sparse set
        int nonZeroLongCount = 0;
        for (int i = 0; i < set2.indices.Length; ++i)
        {
            int n = LongUtils.BitCount(set2.indices[i]);
            if (n != 0)
            {
                nonZeroLongCount += n;
                for (int j = n; j < set2.bits[i].Length; ++j)
                {
                    AssertEquals(0, set2.bits[i][j]);
                }
            }
        }

        AssertEquals(nonZeroLongCount, set2.nonZeroLongCount);
    }

    public virtual void TestApproximateCardinality()
    {
        SparseFixedBitSet set = new SparseFixedBitSet(10000);
        int first = Random().NextInt(1000);
        int interval = 200 + Random().NextInt(1000);
        for (int i = first; i < set.Length(); i += interval)
        {
            set.Set(i);
        }

        AssertEquals(set.Cardinality(), set.ApproximateCardinality(), 20);
    }

    public virtual void TestApproximateCardinalityOnDenseSet()
    {
        // this tests that things work as expected in approximateCardinality when
        // all longs are different than 0, in which case we divide by zero
        int numDocs = TestUtil.NextInt(Random(), 1, 10000);
        SparseFixedBitSet set = new SparseFixedBitSet(numDocs);
        for (int i = 0; i < set.Length(); ++i)
        {
            set.Set(i);
        }

        AssertEquals(numDocs, set.ApproximateCardinality());
    }

    public virtual void TestRamBytesUsed()
    {
        int size = 1000 + Random().NextInt(10000);
        Lucene.Util.BitSet original = new SparseFixedBitSet(size);
        for (int i = 0; i < 3; i++)
        {
            original.Set(Random().NextInt(size));
        }

        AssertTrue(original.RamBytesUsed() > 0);
        // Take union with a random sparse iterator, then check memory usage
        Lucene.Util.BitSet copy = CopyOf(original, size);
        Lucene.Util.BitSet otherBitSet = new SparseFixedBitSet(size);
        int interval = 10 + Random().NextInt(100);
        for (int i = 0; i < size; i += interval)
        {
            otherBitSet.Set(i);
        }

        copy.Or(new BitSetIterator(otherBitSet, size));
        AssertTrue(copy.RamBytesUsed() > original.RamBytesUsed());
        // Take union with a dense iterator, then check memory usage
        copy = CopyOf(original, size);
        copy.Or(DocIdSetIterator.All(size));
        AssertTrue(copy.RamBytesUsed() > original.RamBytesUsed());
        AssertTrue(copy.RamBytesUsed() > size / (sizeof(byte) * 8));
        // Check that both "copy" strategies result in bit sets with
        // (roughly) same memory usage as original
        Lucene.Util.BitSet setCopy = CopyOf(original, size);
        AssertEquals(setCopy.RamBytesUsed(), original.RamBytesUsed());
        Lucene.Util.BitSet orCopy = new SparseFixedBitSet(size);
        orCopy.Or(new BitSetIterator(original, size));
        AssertTrue(Math.Abs(original.RamBytesUsed() - orCopy.RamBytesUsed()) <= 64L);
    }

    private static int BruteNextUnset(SparseFixedBitSet set, int from, int upperBound)
    {
        for (int i = from; i < upperBound; i++)
        {
            if (set[i] == false)
            {
                return i;
            }
        }

        return DocIdSetIterator.NO_MORE_DOCS;
    }

    public virtual void TestSetRange()
    {
        Random random = Random();
        int numBits = 1 + random.NextInt(100000);
        foreach (float percentSet in new float[]
        {
            0,
            0.01F,
            0.1F,
            0.5F,
            0.9F,
            0.99F,
            1F
        }

        )
        {
            FixedBitSet expected = new FixedBitSet(numBits);
            int numInitial = (int)((percentSet * numBits));
            for (int j = 0; j < numInitial; j++)
            {
                expected.Set(random.NextInt(numBits));
            }

            SparseFixedBitSet set = CopyOf(expected, numBits);
            int iters = AtLeast(random, 10);
            for (int i = 0; i < iters; ++i)
            {
                int from = random.NextInt(numBits);
                int to = random.NextInt(numBits + 1);
                expected.Set(from, to);
                set.Set(from, to);
                AssertEquals(expected, set, numBits);
            }
        }
    }

    public virtual void TestNextClearBit()
    {
        Random rand = Random();
        int outer = TEST_NIGHTLY ? 300 : 60;
        for (int iter = 0; iter < outer; iter++)
        {
            int n = TestUtil.NextInt(rand, 1, 40000);
            SparseFixedBitSet set = new SparseFixedBitSet(n);
            int numSets = TestUtil.NextInt(rand, 0, Math.Min(n, 8000));
            for (int s = 0; s < numSets; s++)
            {
                set.Set(rand.NextInt(n));
            }

            for (int t = 0; t < 300; t++)
            {
                int from = rand.NextInt(n);
                AssertEquals(BruteNextUnset(set, from, n), set.NextClearBit(from));
                int ub = from + 1 + rand.NextInt(n - from);
                AssertEquals(BruteNextUnset(set, from, ub), set.NextClearBit(from, ub));
            }
        }
    }

    public virtual void TestAndNotRange()
    {
        // Three 4096-bit blocks: the first one has all 64 words of its `indices` set, the second one is
        // strided, and the third one is empty so that the block scan has to skip it.
        int numBits = 3 * 4096;
        SparseFixedBitSet source = new SparseFixedBitSet(numBits);
        for (int i = 0; i < 4096; ++i)
        {
            source.Set(i);
        }

        for (int i = 4096; i < 2 * 4096; i += 3)
        {
            source.Set(i);
        }

        // Test all possible alignments, and both a "short" (less than 64) and a long length, with the
        // range sweeping the last word before a 4096-bit block boundary across that boundary: first
        // into a block that has bits set, then into an empty one.
        foreach (int blockBoundary in new int[] { 4096, 2 * 4096 })
        {
            for (int sourceFrom = blockBoundary - 64; sourceFrom < blockBoundary; ++sourceFrom)
            {
                for (int alignment = 0; alignment < 64; ++alignment)
                {
                    foreach (int length in new int[] { 0, TestUtil.NextInt(Random(), 1, sizeof(long) * 8 - 1), TestUtil.NextInt(Random(), sizeof(long) * 8, 512), blockBoundary - sourceFrom, /* ends exactly on the block boundary */ blockBoundary - sourceFrom + 64 /* one word past it */ })
                    {
                        // The general case: dest starts a few words in and ends well after the range.
                        AssertAndNotRange(source, sourceFrom, 256 + alignment, length, 1_000);
                        // destFrom in dest's first word: a word of source may map before dest's first word.
                        AssertAndNotRange(source, sourceFrom, alignment, length, 1_000);
                        if (length > 0)
                        {
                            // dest ends exactly where the range ends: a word of source may map past dest's last
                            // word.
                            AssertAndNotRange(source, sourceFrom, alignment, length, alignment + length);
                        }
                    }
                }
            }
        }
    }

    /// <summary>
    /// Sets every other bit of a {@code destLength}-bit set, and-nots the given range of {@code
    /// source} into it, and checks every bit of the result.
    /// </summary>
    private static void AssertAndNotRange(SparseFixedBitSet source, int sourceFrom, int destFrom, int length, int destLength)
    {
        FixedBitSet dest = new FixedBitSet(destLength);
        for (int i = 0; i < dest.Length(); i += 2)
        {
            dest.Set(i);
        }

        SparseFixedBitSet.AndNotRange(source, sourceFrom, dest, destFrom, length);
        for (int i = 0; i < dest.Length(); ++i)
        {
            bool destSet = i % 2 == 0;
            bool expected;
            if (i < destFrom || i >= destFrom + length)
            {
                // Outside of the range, unmodified
                expected = destSet;
            }
            else
            {
                expected = destSet && source.Get(sourceFrom + (i - destFrom)) == false;
            }

            if (expected != dest.Get(i))
            {
                Fail("sourceFrom=" + sourceFrom + ", destFrom=" + destFrom + ", length=" + length + ", destLength=" + destLength + ", bit=" + i);
            }
        }
    }

    public virtual void TestLargeValuesDoNotOverflow()
    {
        AssertEquals(524288, SparseFixedBitSet.BlockCount(2147479553));
    }
}