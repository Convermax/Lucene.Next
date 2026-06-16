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
public class TestRoaringDocIdSet : BaseDocIdSetTestCase<RoaringDocIdSet>
{
    public override RoaringDocIdSet CopyOf(Lucene.Util.BitSet bs, int length)
    {
        RoaringDocIdSet.Builder builder = new RoaringDocIdSet.Builder(length);
        for (int i = bs.NextSetBit(0); i != -1; i = bs.NextSetBit(i + 1))
        {
            builder.Add(i);
        }

        return builder.Build();
    }

    public override void AssertEquals(int numBits, Lucene.Util.BitSet ds1, RoaringDocIdSet ds2)
    {
        base.AssertEquals(numBits, ds1, ds2);
        AssertEquals(ds1.Cardinality(), ds2.Cardinality());
    }

    public virtual void TestDocIDRunEndContiguousWithinBlock()
    {
        int maxDoc = Random().NextInt(2, 50000);
        Lucene.Util.BitSet bs = new Lucene.Util.BitSet();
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
        Lucene.Util.BitSet bs = new Lucene.Util.BitSet();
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
        Lucene.Util.BitSet bs = new Lucene.Util.BitSet();
        for (int d = boundary - 3; d < boundary + 7; d++)
        {
            bs.Set(d);
        }

        RoaringDocIdSet set = CopyOf(bs, maxDoc);
        AssertDocIDRunEndMatches(bs, maxDoc, set);
    }

    private static Lucene.Util.BitSet RandomBitSet(int numBits, float percentSet)
    {
        int numBitsSet = Math.Min(numBits, (int)((percentSet * numBits)));
        Lucene.Util.BitSet set = new Lucene.Util.BitSet(numBits);
        if (numBitsSet >= numBits)
        {
            set[0] = numBits;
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
            Lucene.Util.BitSet bs = RandomBitSet(maxDoc, Random().NextFloat());
            if (bs.IsEmpty())
            {
                AssertNull(CopyOf(bs, maxDoc).GetEnumerator());
                continue;
            }

            AssertDocIDRunEndMatches(bs, maxDoc, CopyOf(bs, maxDoc));
        }
    }

    private static int ExpectedDocIDRunEnd(Lucene.Util.BitSet bs, int maxDoc, int doc)
    {
        int end = doc + 1;
        while (end < maxDoc && bs[end])
        {
            end++;
        }

        return end;
    }

    private static void AssertDocIDRunEndMatches(Lucene.Util.BitSet bs, int maxDoc, RoaringDocIdSet set)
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
            Lucene.Util.BitSet expected = new Lucene.Util.BitSet(maxDoc);
            expected[10] = 79;
            expected.Set(80);
            RoaringDocIdSet.Builder b = new RoaringDocIdSet.Builder(maxDoc);
            b.Add(10, 79);
            b.Add(80);
            RoaringDocIdSet set = b.Build();
            AssertEquals(maxDoc, expected, set);
            bytesSparseValues = set.RamBytesUsed();
        }

        {
            Lucene.Util.BitSet expected = new Lucene.Util.BitSet(maxDoc);
            expected[10] = 80;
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
            Lucene.Util.BitSet expected = new Lucene.Util.BitSet(maxDoc);
            expected[7] = 42999;
            expected.Set(43000);
            RoaringDocIdSet.Builder b = new RoaringDocIdSet.Builder(maxDoc);
            b.Add(7, 42999);
            b.Add(43000);
            RoaringDocIdSet set = b.Build();
            AssertEquals(maxDoc, expected, set);
            bytesSparseValues = set.RamBytesUsed();
        }

        {
            Lucene.Util.BitSet expected = new Lucene.Util.BitSet(maxDoc);
            expected[7] = 43000;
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
        Lucene.Util.BitSet expected = new Lucene.Util.BitSet(maxDoc);
        expected[65530] = 65545;
        RoaringDocIdSet.Builder b = new RoaringDocIdSet.Builder(maxDoc);
        b.Add(65530, 65545);
        AssertEquals(maxDoc, expected, b.Build());
    }

    public virtual void TestAddRangeAfterSingletonAdd()
    {
        int maxDoc = 1000;
        Lucene.Util.BitSet expected = new Lucene.Util.BitSet(maxDoc);
        expected.Set(5);
        expected[100] = 200;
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
            Lucene.Util.BitSet expected = new Lucene.Util.BitSet(maxDoc);
            expected.Set(0);
            // contiguous-range after the singleton at doc 0
            int docsInRange = blockCardinality - 1;
            // added via the contiguous-range add(min, max)
            int rangeEnd = 2 + docsInRange;
            expected[2] = rangeEnd;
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
        Lucene.Util.BitSet expected = new Lucene.Util.BitSet(maxDoc);
        expected[0] = 100;
        AssertEquals(maxDoc, expected, b.Build());
    }

    public virtual void TestAddRandomRange()
    {
        int maxDoc = Random().NextInt(10, 250000);
        Lucene.Util.BitSet expected = new Lucene.Util.BitSet(maxDoc);
        RoaringDocIdSet.Builder b = new RoaringDocIdSet.Builder(maxDoc);
        int index = 0;
        int iters = 0;
        while (index + 1 < maxDoc && iters++ < 10)
        {
            int end = Random().NextInt(index + 1, maxDoc);
            expected[index] = end;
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
}