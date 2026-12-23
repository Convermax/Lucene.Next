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

using static System.MatcherAssert.Matchers;
namespace Lucene.Util;
public class TestRoaringDocIdSet : BaseDocIdSetTestCase<RoaringDocIdSet>
{
    public override RoaringDocIdSet CopyOf(System.BitSet bs, int length)
    {
        RoaringDocIdSet.Builder builder = new RoaringDocIdSet.Builder(length);
        for (int i = bs.NextSetBit(0); i != -1; i = bs.NextSetBit(i + 1))
        {
            builder.Add(i);
        }

        return builder.Build();
    }

    public override void AssertEquals(int numBits, System.BitSet ds1, RoaringDocIdSet ds2)
    {
        base.AssertEquals(numBits, ds1, ds2);
        AssertEquals(ds1.Cardinality(), ds2.Cardinality());
    }

    public virtual void TestDocIDRunEndContiguousWithinBlock()
    {
        int maxDoc = Random().NextInt(2, 50000);
        System.BitSet bs = new System.BitSet();
        int start = Random().NextInt(0, maxDoc - 1);
        int end = Random().NextInt(start + 1, maxDoc);
        for (int d = start; d < end; d++)
        {
            bs.Set(d);
        }

        RoaringDocIdSet set = CopyOf(bs, maxDoc);
        AssertDocIDRunEndMatches(bs, maxDoc, set);
    }

    public virtual void TestDocIDRunEndFinishInBoundary()
    {
        int boundary = 1 << 16;
        int maxDoc = boundary + 100;
        System.BitSet bs = new System.BitSet();
        for (int d = boundary - 3; d < boundary; d++)
        {
            bs.Set(d);
        }

        RoaringDocIdSet set = CopyOf(bs, maxDoc);
        AssertDocIDRunEndMatches(bs, maxDoc, set);
    }

    public virtual void TestDocIDRunEndAcross64KBoundary()
    {
        int boundary = 1 << 16;
        int maxDoc = boundary + 100;
        System.BitSet bs = new System.BitSet();
        for (int d = boundary - 3; d < boundary + 7; d++)
        {
            bs.Set(d);
        }

        RoaringDocIdSet set = CopyOf(bs, maxDoc);
        AssertDocIDRunEndMatches(bs, maxDoc, set);
    }

    private static System.BitSet RandomBitSet(int numBits, float percentSet)
    {
        int numBitsSet = Math.Min(numBits, (int)((percentSet * numBits)));
        System.BitSet set = new System.BitSet(numBits);
        if (numBitsSet >= numBits)
        {
            set.Set(0, numBits);
            return set;
        }

        for (int i = 0; i < numBitsSet; ++i)
        {
            while (true)
            {
                int o = Random().NextInt(numBits);
                if (!set[o])
                {
                    set.Set(o);
                    break;
                }
            }
        }

        return set;
    }

    public virtual void TestRandomDocIDRunEnd()
    {
        int iters = TEST_NIGHTLY ? 50 : 5;
        for (int iter = 0; iter < iters; iter++)
        {
            int maxDoc = Random().NextInt(50, 1 << 18);
            System.BitSet bs = RandomBitSet(maxDoc, Random().NextFloat());
            if (bs.IsEmpty())
            {
                AssertNull(CopyOf(bs, maxDoc).GetEnumerator());
                continue;
            }

            AssertDocIDRunEndMatches(bs, maxDoc, CopyOf(bs, maxDoc));
        }
    }

    private static int ExpectedDocIDRunEnd(System.BitSet bs, int maxDoc, int doc)
    {
        int end = doc + 1;
        while (end < maxDoc && bs[end])
        {
            end++;
        }

        return end;
    }

    private static void AssertDocIDRunEndMatches(System.BitSet bs, int maxDoc, RoaringDocIdSet set)
    {
        DocIdSetIterator it = set.GetEnumerator();
        AssertNotNull(it);
        for (int doc = it.NextDoc(); doc != DocIdSetIterator.NO_MORE_DOCS; doc = it.NextDoc())
        {
            AssertTrue(bs[doc]);
            AssertEquals(ExpectedDocIDRunEnd(bs, maxDoc, doc), it.DocIDRunEnd());
        }
    }

    public virtual void TestAddRangeSmall()
    {
        int maxDoc = 100;
        long bytesSparseValues;
        long bytesDenseRange;
        {
            System.BitSet expected = new System.BitSet(maxDoc);
            expected.Set(10, 79);
            expected.Set(80);
            RoaringDocIdSet.Builder b = new RoaringDocIdSet.Builder(maxDoc);
            b.Add(10, 79);
            b.Add(80);
            RoaringDocIdSet set = b.Build();
            AssertEquals(maxDoc, expected, set);
            bytesSparseValues = set.RamBytesUsed();
        }

        {
            System.BitSet expected = new System.BitSet(maxDoc);
            expected.Set(10, 80);
            RoaringDocIdSet.Builder b = new RoaringDocIdSet.Builder(maxDoc);
            b.Add(10, 80);
            RoaringDocIdSet set = b.Build();
            AssertEquals(maxDoc, expected, set);
            bytesDenseRange = set.RamBytesUsed();
        }

        AssertThat(bytesSparseValues, GreaterThan(bytesDenseRange));
    }

    public virtual void TestAddRangeDenseBig()
    {
        int maxDoc = 50000;
        long bytesSparseValues;
        long bytesDenseRange;
        {
            System.BitSet expected = new System.BitSet(maxDoc);
            expected.Set(7, 42999);
            expected.Set(43000);
            RoaringDocIdSet.Builder b = new RoaringDocIdSet.Builder(maxDoc);
            b.Add(7, 42999);
            b.Add(43000);
            RoaringDocIdSet set = b.Build();
            AssertEquals(maxDoc, expected, set);
            bytesSparseValues = set.RamBytesUsed();
        }

        {
            System.BitSet expected = new System.BitSet(maxDoc);
            expected.Set(7, 43000);
            RoaringDocIdSet.Builder b = new RoaringDocIdSet.Builder(maxDoc);
            b.Add(7, 43000);
            RoaringDocIdSet set = b.Build();
            AssertEquals(maxDoc, expected, set);
            bytesDenseRange = set.RamBytesUsed();
        }

        AssertThat(bytesSparseValues, GreaterThan(bytesDenseRange));
    }

    public virtual void TestAddRangeCrossesBlockBoundary()
    {
        int maxDoc = 70000;
        System.BitSet expected = new System.BitSet(maxDoc);
        expected.Set(65530, 65545);
        RoaringDocIdSet.Builder b = new RoaringDocIdSet.Builder(maxDoc);
        b.Add(65530, 65545);
        AssertEquals(maxDoc, expected, b.Build());
    }

    public virtual void TestAddRangeAfterSingletonAdd()
    {
        int maxDoc = 1000;
        System.BitSet expected = new System.BitSet(maxDoc);
        expected.Set(5);
        expected.Set(100, 200);
        RoaringDocIdSet.Builder b = new RoaringDocIdSet.Builder(maxDoc);
        b.Add(5);
        b.Add(100, 200);
        AssertEquals(maxDoc, expected, b.Build());
    }

    public virtual void TestAddRangeBlockCardinalityAtSparseBufferCapacity()
    {
        int maxDoc = 5000;
        // Cover the boundary at the sparse buffer capacity
        foreach (int blockCardinality in new int[]
        {
            4095,
            4096,
            4097
        }

        )
        {
            System.BitSet expected = new System.BitSet(maxDoc);
            expected.Set(0);
            // contiguous-range after the singleton at doc 0
            int docsInRange = blockCardinality - 1;
            // added via the contiguous-range add(min, max)
            int rangeEnd = 2 + docsInRange;
            expected.Set(2, rangeEnd);
            RoaringDocIdSet.Builder b = new RoaringDocIdSet.Builder(maxDoc);
            b.Add(0);
            b.Add(2, rangeEnd);
            AssertEquals(maxDoc, expected, b.Build());
        }
    }

    public virtual void TestAddRangeEmptyNoOp()
    {
        int maxDoc = 100;
        RoaringDocIdSet.Builder b = new RoaringDocIdSet.Builder(maxDoc);
        b.Add(10, 10);
        b.Add(0, 100);
        System.BitSet expected = new System.BitSet(maxDoc);
        expected.Set(0, 100);
        AssertEquals(maxDoc, expected, b.Build());
    }

    public virtual void TestAddRandomRange()
    {
        int maxDoc = Random().NextInt(10, 250000);
        System.BitSet expected = new System.BitSet(maxDoc);
        RoaringDocIdSet.Builder b = new RoaringDocIdSet.Builder(maxDoc);
        int index = 0;
        int iters = 0;
        while (index + 1 < maxDoc && iters++ < 10)
        {
            int end = Random().NextInt(index + 1, maxDoc);
            expected.Set(index, end);
            b.Add(index, end);
            index = end;
        }

        AssertEquals(maxDoc, expected, b.Build());
    }

    public virtual void TestAddRangeOutOfOrderThrows()
    {
        RoaringDocIdSet.Builder b = new RoaringDocIdSet.Builder(100);
        b.Add(5);
        ExpectThrows(typeof(ArgumentException), (() => b.Add(3, 10)));
    }

    public virtual void TestAddRangeExceedsMaxDocThrows()
    {
        RoaringDocIdSet.Builder b = new RoaringDocIdSet.Builder(100);
        ExpectThrows(typeof(ArgumentException), (() => b.Add(0, 101)));
    }

    public virtual void TestAddRangeMinGreaterThanMaxThrows()
    {
        RoaringDocIdSet.Builder b = new RoaringDocIdSet.Builder(100);
        ExpectThrows(typeof(ArgumentException), (() => b.Add(10, 5)));
    }

    public virtual void TestIntoBitSetWhenExhausted()
    {
        int maxDoc = 3 << 16; // 3 blocks; docs only in block 0
        RoaringDocIdSet set = new RoaringDocIdSet.Builder(maxDoc).Add(5).Add(10).Add(20).Build();
        DocIdSetIterator it = set.GetEnumerator();
        while (it.NextDoc() != DocIdSetIterator.NO_MORE_DOCS)
        {
        }

        FixedBitSet bitSet = new FixedBitSet(maxDoc);
        it.IntoBitSet(maxDoc, bitSet, 0);
        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, it.DocID());
        AssertTrue(bitSet.ScanIsEmpty());
        it = set.GetEnumerator();
        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, it.Advance(maxDoc));
        bitSet = new FixedBitSet(maxDoc);
        it.IntoBitSet(maxDoc, bitSet, 0);
        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, it.DocID());
        AssertTrue(bitSet.ScanIsEmpty());
    }

    public virtual void TestRamBytesUsedFullBlocks()
    {
        int blockSize = 1 << 16;
        int maxDoc = blockSize * Random().NextInt(1, 5) + Random().NextInt(blockSize);
        System.BitSet bs = new System.BitSet(maxDoc);
        bs.Set(0, maxDoc);
        AssertRamBytesUsed(bs, maxDoc);
        // all blocks but the one holding the missing doc remain full
        bs.Clear(Random().NextInt(maxDoc));
        AssertRamBytesUsed(bs, maxDoc);
    }
}