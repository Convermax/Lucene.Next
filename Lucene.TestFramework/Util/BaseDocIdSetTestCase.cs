using Lucene.Search;
using Lucene.Util;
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

namespace Lucene.Tests.Util;
public abstract class BaseDocIdSetTestCase<T> : LuceneTestCase
    where T: DocIdSet
{
    /// <summary>
    /// Create a copy of the given {@link BitSet} which has <code>length</code> bits.
    /// </summary>
    public abstract T CopyOf(System.BitSet bs, int length);
    /// <summary>
    /// Test length=0.
    /// </summary>
    public virtual void TestNoBit()
    {
        System.BitSet bs = new System.BitSet(1);
        T copy = CopyOf(bs, 1);
        AssertEquals(1, bs, copy);
    }

    /// <summary>
    /// Test length=1.
    /// </summary>
    public virtual void Test1Bit()
    {
        System.BitSet bs = new System.BitSet(1);
        if (Random().NextBoolean())
        {
            bs.Set(0);
        }

        T copy = CopyOf(bs, 1);
        AssertEquals(1, bs, copy);
    }

    /// <summary>
    /// Test length=2.
    /// </summary>
    public virtual void Test2Bits()
    {
        System.BitSet bs = new System.BitSet(2);
        if (Random().NextBoolean())
        {
            bs.Set(0);
        }

        if (Random().NextBoolean())
        {
            bs.Set(1);
        }

        T copy = CopyOf(bs, 2);
        AssertEquals(2, bs, copy);
    }

    /// <summary>
    /// Compare the content of the set against a {@link BitSet}.
    /// </summary>
    public virtual void TestAgainstBitSet()
    {
        Random random = NonAssertingRandom(Random());
        int numBits = TestUtil.NextInt(random, 100, 1 << 20);
        // test various random sets with various load factors
        foreach (float percentSet in new float[]
        {
            0F,
            0.0001F,
            random.NextFloat(),
            0.9F,
            1F
        }

        )
        {
            System.BitSet scopedset = BaseBitSetTestCase<Lucene.Util.BitSet>.RandomSet(numBits, percentSet);
            T scopedcopy = CopyOf(scopedset, numBits);
            AssertEquals(numBits, scopedset, scopedcopy);
        }

        // test one doc
        System.BitSet set = new System.BitSet(numBits);
        // 0 first
        set.Set(0);
        T copy = CopyOf(set, numBits);
        AssertEquals(numBits, set, copy);
        set.Clear(0);
        set.Set(random.NextInt(numBits));
        // then random index
        copy = CopyOf(set, numBits);
        AssertEquals(numBits, set, copy);
        // test regular increments
        int maxIterations = TEST_NIGHTLY ? int.MaxValue : 10;
        int iterations = 0;
        for (int inc = 2; inc < 1000; inc += TestUtil.NextInt(random, 1, 100))
        {
            // don't let this test run too many times, even if it gets unlucky with "inc"
            if (iterations >= maxIterations)
            {
                break;
            }

            iterations++;
            set = new System.BitSet(numBits);
            for (int d = random.NextInt(10); d < numBits; d += inc)
            {
                set.Set(d);
            }

            copy = CopyOf(set, numBits);
            AssertEquals(numBits, set, copy);
        }
    }

    /// <summary>
    /// Test ram usage estimation.
    /// </summary>
    public virtual void TestRamBytesUsed()
    {
        Random random = Random();
        int iters = 100;
        for (int i = 0; i < iters; ++i)
        {
            int pow = random.NextInt(20);
            int maxDoc = TestUtil.NextInt(random, 1, 1 << pow);
            int numDocs = TestUtil.NextInt(random, 0, Math.Min(maxDoc, 1 << TestUtil.NextInt(random, 0, pow)));
            System.BitSet set = BaseBitSetTestCase<Lucene.Util.BitSet>.RandomSet(maxDoc, numDocs);
            AssertRamBytesUsed(set, maxDoc);
        }
    }

    /// <summary>
    /// Assert that {@link DocIdSet#ramBytesUsed()} of a copy of the given {@link BitSet} matches its
    /// measured heap usage.
    /// </summary>
    protected virtual void AssertRamBytesUsed(System.BitSet set, int length)
    {
        DocIdSet copy = CopyOf(set, length);
        long actualBytes = RamBytesUsed(copy, length);
        long expectedBytes = copy.RamBytesUsed();
        AssertEquals(expectedBytes, actualBytes);
    }

    /// <summary>
    /// Assert that the content of the {@link DocIdSet} is the same as the content of the {@link
    /// BitSet}.
    /// </summary>
    public virtual void AssertEquals(int numBits, System.BitSet ds1, T ds2)
    {
        Random random = Random();
        // nextDoc
        DocIdSetIterator it2 = ds2.GetEnumerator();
        if (it2 == null)
        {
            AssertEquals(-1, ds1.NextSetBit(0));
        }
        else
        {
            AssertEquals(-1, it2.DocID());
            for (int doc = ds1.NextSetBit(0); doc != -1; doc = ds1.NextSetBit(doc + 1))
            {
                AssertEquals(doc, it2.NextDoc());
                AssertEquals(doc, it2.DocID());
            }

            AssertEquals(DocIdSetIterator.NO_MORE_DOCS, it2.NextDoc());
            AssertEquals(DocIdSetIterator.NO_MORE_DOCS, it2.DocID());
        }

        // nextDoc / advance
        it2 = ds2.GetEnumerator();
        if (it2 == null)
        {
            AssertEquals(-1, ds1.NextSetBit(0));
        }
        else
        {
            for (int doc = -1; doc != DocIdSetIterator.NO_MORE_DOCS;)
            {
                if (random.NextBoolean())
                {
                    doc = ds1.NextSetBit(doc + 1);
                    if (doc == -1)
                    {
                        doc = DocIdSetIterator.NO_MORE_DOCS;
                    }

                    AssertEquals(doc, it2.NextDoc());
                    AssertEquals(doc, it2.DocID());
                }
                else
                {
                    int target = doc + 1 + random.NextInt(random.NextBoolean() ? 64 : Math.Max(numBits / 8, 1));
                    doc = ds1.NextSetBit(target);
                    if (doc == -1)
                    {
                        doc = DocIdSetIterator.NO_MORE_DOCS;
                    }

                    AssertEquals(doc, it2.Advance(target));
                    AssertEquals(doc, it2.DocID());
                }
            }
        }
    }

    private class Dummy
    {
        internal object o1, o2, o3;
    }

    // same as RamUsageTester.sizeOf but tries to not take into account resources
    // that might be shared across instances
    private long RamBytesUsed(DocIdSet set, int length)
    {
        Dummy dummy = new Dummy();
        dummy.o1 = CopyOf(new System.BitSet(length), length);
        System.BitSet full = new System.BitSet(length);
        full.Set(0, length);
        dummy.o2 = CopyOf(full, length);
        dummy.o3 = set;
        long bytes1 = RamUsageTester.RamUsed(dummy);
        dummy.o3 = null;
        long bytes2 = RamUsageTester.RamUsed(dummy);
        return bytes1 - bytes2;
    }

    public virtual void TestIntoBitSet()
    {
        Random random = NonAssertingRandom(Random());
        int numBits = TestUtil.NextInt(random, 100, 1 << 20);
        // test various random sets with various load factors
        foreach (float percentSet in new float[]
        {
            0F,
            0.0001F,
            random.NextFloat(),
            0.9F,
            1F
        }

        )
        {
            System.BitSet set = BaseBitSetTestCase<Lucene.Util.BitSet>.RandomSet(numBits, percentSet);
            T copy = CopyOf(set, numBits);
            int from = TestUtil.NextInt(Random(), 0, numBits - 1);
            int to = TestUtil.NextInt(Random(), from, numBits + 5);
            FixedBitSet actual = new FixedBitSet(to - from);
            DocIdSetIterator it1 = copy.GetEnumerator();
            if (it1 == null)
            {
                continue;
            }

            int fromDoc = it1.Advance(from);
            // No docs to set
            it1.IntoBitSet(from, actual, from);
            AssertTrue(actual.ScanIsEmpty());
            AssertEquals(fromDoc, it1.DocID());
            // Now actually set some bits
            it1.IntoBitSet(to, actual, from);
            FixedBitSet expected = new FixedBitSet(to - from);
            DocIdSetIterator it2 = copy.GetEnumerator();
            for (int doc = it2.Advance(from); doc < to; doc = it2.NextDoc())
            {
                expected.Set(doc - from);
            }

            AssertEquals(expected, actual);
            // Check if docID() / nextDoc() return the same value after #intoBitSet has been called.
            AssertEquals(it2.DocID(), it1.DocID());
            if (it2.DocID() != DocIdSetIterator.NO_MORE_DOCS)
            {
                AssertEquals(it2.NextDoc(), it1.NextDoc());
            }
        }
    }

    public virtual void TestIntoBitSetBoundChecks()
    {
        System.BitSet set = new System.BitSet();
        set.Set(20);
        set.Set(42);
        T copy = CopyOf(set, 256);
        int from = TestUtil.NextInt(Random(), 0, 20);
        int to = TestUtil.NextInt(Random(), 43, 256);
        int offset = TestUtil.NextInt(Random(), 0, from);
        FixedBitSet dest1 = new FixedBitSet(42 - offset + 1);
        DocIdSetIterator it1 = copy.GetEnumerator();
        it1.Advance(from);
        // This call is legal, since all "set" bits are in the range
        it1.IntoBitSet(to, dest1, offset);
        for (int i = 0; i < dest1.Length(); ++i)
        {
            AssertEquals(offset + i == 20 || offset + i == 42, dest1[i]);
        }

        FixedBitSet dest2 = new FixedBitSet(42 - offset);
        DocIdSetIterator it2 = copy.GetEnumerator();
        it2.Advance(from);
        // This call is not legal, since there is one bit that is set beyond the end of the target bit
        // set
        if (TEST_ASSERTS_ENABLED)
        {
            ExpectThrows(typeof(Exception), (() => it2.IntoBitSet(to, dest2, offset)));
        }

        FixedBitSet dest3 = new FixedBitSet(42 - offset + 1);
        DocIdSetIterator it3 = copy.GetEnumerator();
        it3.Advance(from);
        // This call is not legal, since offset is greater than the current doc
        if (TEST_ASSERTS_ENABLED)
        {
            ExpectThrows(typeof(Exception), (() => it3.IntoBitSet(to, dest3, 21)));
        }
    }
}