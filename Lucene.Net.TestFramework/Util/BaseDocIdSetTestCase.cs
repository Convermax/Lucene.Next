using Org.Apache.Lucene.Tests.Util.BaseBitSetTestCase;
using Org.Apache.Lucene.Search;
using Org.Apache.Lucene.Util;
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

namespace Org.Apache.Lucene.Tests.Util;
public abstract class BaseDocIdSetTestCase<T> : LuceneTestCase
{
    /// <summary>
    /// Create a copy of the given {@link BitSet} which has <code>length</code> bits.
    /// </summary>
    public abstract T CopyOf(Org.Apache.Lucene.Util.BitSet bs, int length);
    /// <summary>
    /// Test length=0.
    /// </summary>
    public virtual void TestNoBit()
    {
        Org.Apache.Lucene.Util.BitSet bs = new Org.Apache.Lucene.Util.BitSet(1);
        T copy = CopyOf(bs, 1);
        AssertEquals(1, bs, copy);
    }

    /// <summary>
    /// Test length=1.
    /// </summary>
    public virtual void Test1Bit()
    {
        Org.Apache.Lucene.Util.BitSet bs = new Org.Apache.Lucene.Util.BitSet(1);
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
        Org.Apache.Lucene.Util.BitSet bs = new Org.Apache.Lucene.Util.BitSet(2);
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
        Random random = Random();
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
            Org.Apache.Lucene.Util.BitSet set = RandomSet(numBits, percentSet);
            T copy = CopyOf(set, numBits);
            AssertEquals(numBits, set, copy);
        }

        // test one doc
        Org.Apache.Lucene.Util.BitSet set = new Org.Apache.Lucene.Util.BitSet(numBits);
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
            set = new Org.Apache.Lucene.Util.BitSet(numBits);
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
            Org.Apache.Lucene.Util.BitSet set = RandomSet(maxDoc, numDocs);
            DocIdSet copy = CopyOf(set, maxDoc);
            long actualBytes = RamBytesUsed(copy, maxDoc);
            long expectedBytes = copy.RamBytesUsed();
            AssertEquals(expectedBytes, actualBytes);
        }
    }

    /// <summary>
    /// Assert that the content of the {@link DocIdSet} is the same as the content of the {@link
    /// BitSet}.
    /// </summary>
    public virtual void AssertEquals(int numBits, Org.Apache.Lucene.Util.BitSet ds1, T ds2)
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

        // bits()
        Bits bits = ds2.Bits();
        if (bits != null)
        {
            // test consistency between bits and iterator
            it2 = ds2.GetEnumerator();
            for (int previousDoc = -1, doc = it2.NextDoc();; previousDoc = doc, doc = it2.NextDoc())
            {
                int max = doc == DocIdSetIterator.NO_MORE_DOCS ? bits.Length() : doc;
                for (int i = previousDoc + 1; i < max; ++i)
                {
                    AssertEquals(false, bits[i]);
                }

                if (doc == DocIdSetIterator.NO_MORE_DOCS)
                {
                    break;
                }

                AssertEquals(true, bits[doc]);
            }
        }
    }

    private class Dummy
    {
        internal object o1, o2;
    }

    // same as RamUsageTester.sizeOf but tries to not take into account resources
    // that might be shared across instances
    private long RamBytesUsed(DocIdSet set, int length)
    {
        Dummy dummy = new Dummy();
        dummy.o1 = CopyOf(new Org.Apache.Lucene.Util.BitSet(length), length);
        dummy.o2 = set;
        long bytes1 = RamUsageTester.RamUsed(dummy);
        dummy.o2 = null;
        long bytes2 = RamUsageTester.RamUsed(dummy);
        return bytes1 - bytes2;
    }
}