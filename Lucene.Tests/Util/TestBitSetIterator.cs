using static Lucene.Search.DocIdSetIterator;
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
public class TestBitSetIterator : LuceneTestCase
{
    public virtual void TestDocIDRunEndContiguous()
    {
        int totalDocs = Random().NextInt(1000, 10000);
        int minDoc = Random().NextInt(totalDocs - 2);
        int maxDoc = Random().NextInt(minDoc + 1, totalDocs);
        Lucene.Util.BitSet fbs = Random().NextBoolean() ? new FixedBitSet(totalDocs) : new SparseFixedBitSet(totalDocs);
        for (int d = minDoc; d < maxDoc; d++)
        {
            fbs.Set(d);
        }

        BitSetIterator it = new BitSetIterator(fbs, fbs.Cardinality());
        AssertEquals(minDoc, it.Advance(0));
        AssertEquals(maxDoc, it.DocIDRunEnd());
        AssertEquals(NO_MORE_DOCS, it.Advance(maxDoc));
    }

    public virtual void TestDocIDRunEndFullFixedBitSet()
    {
        int n = 500;
        FixedBitSet fbs = new FixedBitSet(n);
        fbs.Set(0, n);
        BitSetIterator it = new BitSetIterator(fbs, n);
        AssertEquals(0, it.NextDoc());
        AssertEquals(n, it.DocIDRunEnd());
        AssertEquals(42, it.Advance(42));
        AssertEquals(n, it.DocIDRunEnd());
    }

    public virtual void TestDocIDRunEndFullSparseBitSet()
    {
        int n = 500;
        SparseFixedBitSet bs = new SparseFixedBitSet(n);
        for (int i = 0; i < n; i++)
        {
            bs.Set(i);
        }

        BitSetIterator it = new BitSetIterator(bs, n);
        AssertEquals(0, it.NextDoc());
        AssertEquals(n, it.DocIDRunEnd());
        AssertEquals(42, it.Advance(42));
        AssertEquals(n, it.DocIDRunEnd());
    }

    public virtual void TestDocIDRunEndAdvanceFixedBitSet()
    {
        FixedBitSet fbs = new FixedBitSet(2000);
        for (int d = 100; d < 800; d++)
        {
            fbs.Set(d);
        }

        BitSetIterator it = new BitSetIterator(fbs, fbs.Cardinality());
        AssertEquals(100, it.Advance(50));
        AssertEquals(ExpectedDocIDRunEnd(fbs, 100), it.DocIDRunEnd());
        AssertEquals(400, it.Advance(400));
        AssertEquals(ExpectedDocIDRunEnd(fbs, 400), it.DocIDRunEnd());
        AssertEquals(799, it.Advance(799));
        AssertEquals(ExpectedDocIDRunEnd(fbs, 799), it.DocIDRunEnd());
    }

    public virtual void TestDocIDRunEndSparseFixedBitSet()
    {
        int n = 30000;
        SparseFixedBitSet sbs = new SparseFixedBitSet(n);
        for (int d = 12000; d < 12100; d++)
        {
            sbs.Set(d);
        }

        for (int d = 20000; d < 20003; d++)
        {
            sbs.Set(d);
        }

        BitSetIterator it = new BitSetIterator(sbs, sbs.Cardinality());
        AssertDocIDRunEndMatchesIterator(it, sbs);
    }

    public virtual void TestRandomDocIDRunEndFixedBitSet()
    {
        Random r = Random();
        int iters = TEST_NIGHTLY ? 200 : 40;
        for (int iter = 0; iter < iters; iter++)
        {
            int n = TestUtil.NextInt(r, 1, 40000);
            FixedBitSet fbs = new FixedBitSet(n);
            int numSets = TestUtil.NextInt(r, 0, Math.Min(n, 8000));
            for (int s = 0; s < numSets; s++)
            {
                fbs.Set(r.NextInt(n));
            }

            if (fbs.Cardinality() == 0)
            {
                AssertEquals(NO_MORE_DOCS, new BitSetIterator(fbs, 0).NextDoc());
                continue;
            }

            AssertDocIDRunEndMatchesIterator(new BitSetIterator(fbs, fbs.Cardinality()), fbs);
        }
    }

    public virtual void TestRandomDocIDRunEndSparseFixedBitSet()
    {
        Random r = Random();
        int iters = TEST_NIGHTLY ? 200 : 40;
        for (int iter = 0; iter < iters; iter++)
        {
            int n = TestUtil.NextInt(r, 1, 40000);
            SparseFixedBitSet sbs = new SparseFixedBitSet(n);
            int numSets = TestUtil.NextInt(r, 0, Math.Min(n, 8000));
            for (int s = 0; s < numSets; s++)
            {
                sbs.Set(r.NextInt(n));
            }

            if (sbs.Cardinality() == 0)
            {
                AssertEquals(NO_MORE_DOCS, new BitSetIterator(sbs, 0).NextDoc());
                continue;
            }

            AssertDocIDRunEndMatchesIterator(new BitSetIterator(sbs, sbs.Cardinality()), sbs);
        }
    }

    public virtual void TestDocIDRunEndScanIsBounded()
    {
        int max = BitSetIterator.MAX_RUN_END_SCAN;
        int n = 2 * max + 5;
        FixedBitSet fbs = new FixedBitSet(n);
        fbs.Set(0, n);
        BitSetIterator it = new BitSetIterator(fbs, n);
        AssertEquals(0, it.NextDoc());
        AssertEquals(max, it.DocIDRunEnd());
        AssertEquals(10, it.Advance(10));
        AssertEquals(10 + max, it.DocIDRunEnd());
        AssertEquals(2 * max, it.Advance(2 * max));
        AssertEquals(n, it.DocIDRunEnd());
    }

    public virtual void TestDocIDRunEndAfterMovingBackwards()
    {
        FixedBitSet fbs = new FixedBitSet(1_000);
        fbs.Set(0, 100);
        fbs.Set(101, 300);
        BitSetIterator it = new BitSetIterator(fbs, fbs.Cardinality());
        AssertEquals(150, it.Advance(150));
        AssertEquals(300, it.DocIDRunEnd());
        it.SetDocId(50);
        AssertEquals(100, it.DocIDRunEnd());
    }

    public virtual void TestDocIDRunEndAfterSetDocIdOnModifiedBitSet()
    {
        FixedBitSet fbs = new FixedBitSet(1_000);
        fbs.Set(0, 300);
        BitSetIterator it = new BitSetIterator(fbs, fbs.Cardinality());
        AssertEquals(50, it.Advance(50));
        AssertEquals(300, it.DocIDRunEnd());
        fbs.Clear(100);
        it.SetDocId(it.DocID());
        AssertEquals(100, it.DocIDRunEnd());
    }

    public virtual void TestRandomDocIDRunEndLongRuns()
    {
        Random r = Random();
        int iters = TEST_NIGHTLY ? 50 : 10;
        for (int iter = 0; iter < iters; iter++)
        {
            int n = TestUtil.NextInt(r, 1, 4 * BitSetIterator.MAX_RUN_END_SCAN);
            Lucene.Util.BitSet bits = r.NextBoolean() ? new FixedBitSet(n) : new SparseFixedBitSet(n);
            int numRuns = TestUtil.NextInt(r, 1, 10);
            for (int run = 0; run < numRuns; run++)
            {
                int start = r.NextInt(n);
                int end = TestUtil.NextInt(r, start, n);
                for (int d = start; d < end; d++)
                {
                    bits.Set(d);
                }
            }

            BitSetIterator it = new BitSetIterator(bits, n);
            for (int d = it.NextDoc(); d != NO_MORE_DOCS; d = it.Advance(d + 1 + r.NextInt(5_000)))
            {
                AssertTrue(bits.Get(d));
                AssertEquals(ExpectedDocIDRunEnd(bits, d), it.DocIDRunEnd());
            }
        }
    }

    private static int ExpectedDocIDRunEnd(Lucene.Util.BitSet bits, int doc)
    {
        int end = doc + 1;
        int len = doc + Math.Min(bits.Length() - doc, BitSetIterator.MAX_RUN_END_SCAN);
        while (end < len && bits[end])
        {
            end++;
        }

        return end;
    }

    private static void AssertDocIDRunEndMatchesIterator(BitSetIterator it, Lucene.Util.BitSet bits)
    {
        for (int d = it.NextDoc(); d != NO_MORE_DOCS; d = it.NextDoc())
        {
            AssertTrue(bits[d]);
            AssertEquals(ExpectedDocIDRunEnd(bits, d), it.DocIDRunEnd());
        }
    }
}