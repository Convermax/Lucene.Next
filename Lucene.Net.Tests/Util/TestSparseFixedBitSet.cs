using Org.Apache.Lucene.Search;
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
public class TestSparseFixedBitSet : BaseBitSetTestCase<SparseFixedBitSet>
{
    public override SparseFixedBitSet CopyOf(Org.Apache.Lucene.Util.BitSet bs, int length)
    {
        SparseFixedBitSet set = new SparseFixedBitSet(length);
        for (int doc = bs.NextSetBit(0); doc != DocIdSetIterator.NO_MORE_DOCS; doc = doc + 1 >= length ? DocIdSetIterator.NO_MORE_DOCS : bs.NextSetBit(doc + 1))
        {
            set.Set(doc);
        }

        return set;
    }

    protected override void AssertEquals(Org.Apache.Lucene.Util.BitSet set1, SparseFixedBitSet set2, int maxDoc)
    {
        base.AssertEquals(set1, set2, maxDoc);
        // check invariants of the sparse set
        int nonZeroLongCount = 0;
        for (int i = 0; i < set2.indices.Length; ++i)
        {
            int n = Long.BitCount(set2.indices[i]);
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
        Org.Apache.Lucene.Util.BitSet original = new SparseFixedBitSet(size);
        for (int i = 0; i < 3; i++)
        {
            original.Set(Random().NextInt(size));
        }

        AssertTrue(original.RamBytesUsed() > 0);
        // Take union with a random sparse iterator, then check memory usage
        Org.Apache.Lucene.Util.BitSet copy = CopyOf(original, size);
        Org.Apache.Lucene.Util.BitSet otherBitSet = new SparseFixedBitSet(size);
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
        Org.Apache.Lucene.Util.BitSet setCopy = CopyOf(original, size);
        AssertEquals(setCopy.RamBytesUsed(), original.RamBytesUsed());
        Org.Apache.Lucene.Util.BitSet orCopy = new SparseFixedBitSet(size);
        orCopy.Or(new BitSetIterator(original, size));
        AssertTrue(Math.Abs(original.RamBytesUsed() - orCopy.RamBytesUsed()) <= 64L);
    }
}