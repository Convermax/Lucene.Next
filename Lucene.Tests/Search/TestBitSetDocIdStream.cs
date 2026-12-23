using Lucene.Tests.Util;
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

namespace Lucene.Search;
public class TestBitSetDocIdStream : LuceneTestCase
{
    private static FixedBitSet RandomBitSet()
    {
        FixedBitSet set = new FixedBitSet(100);
        for (int i = TestUtil.NextInt(Random(), 0, 5); i < set.Length(); i += TestUtil.NextInt(Random(), 1, 5))
        {
            set.Set(i);
        }

        return set;
    }

    public virtual void TestForEach()
    {
        FixedBitSet bitSet = RandomBitSet();
        int @base = 42;
        BitSetDocIdStream stream = new BitSetDocIdStream(bitSet, @base);
        BitSetIterator iterator = new BitSetIterator(bitSet, bitSet.ApproximateCardinality());
        stream.ForEach(((doc) =>
        {
            AssertEquals(@base + iterator.NextDoc(), doc);
        }));
        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, iterator.NextDoc());
    }

    public virtual void TestCount()
    {
        FixedBitSet bitSet = RandomBitSet();
        int @base = 42;
        BitSetDocIdStream stream = new BitSetDocIdStream(bitSet, @base);
        AssertEquals(bitSet.Cardinality(), stream.Count());
    }

    public virtual void TestIntoArray()
    {
        FixedBitSet bitSet = RandomBitSet();
        BitSetIterator bitSetIterator = new BitSetIterator(bitSet, 0L);
        int @base = 42;
        BitSetDocIdStream stream = new BitSetDocIdStream(bitSet, @base);
        int[] array = new int[16];
        int o = array.Length;
        int count = array.Length;
        for (int expected = bitSetIterator.NextDoc(); expected != DocIdSetIterator.NO_MORE_DOCS; expected = bitSetIterator.NextDoc())
        {
            if (o == count)
            {
                count = stream.IntoArray(array);
                o = 0;
            }

            AssertEquals(expected + @base, array[o++]);
        }

        AssertEquals(count, o);
        AssertEquals(0, stream.IntoArray(array));
    }

    public virtual void TestIntoBitSet()
    {
        FixedBitSet bitSet = RandomBitSet();
        int @base = 42;
        BitSetDocIdStream stream = new BitSetDocIdStream(bitSet, @base);
        FixedBitSet dest = new FixedBitSet(bitSet.Length());

        stream.IntoBitSet(DocIdSetIterator.NO_MORE_DOCS, dest, @base);

        AssertEquals(bitSet, dest);
        AssertFalse(stream.MayHaveRemaining());
    }

    public virtual void TestForEachUpTo()
    {
        FixedBitSet bitSet = RandomBitSet();
        int @base = 42;
        BitSetDocIdStream stream = new BitSetDocIdStream(bitSet, @base);
        BitSetIterator iterator = new BitSetIterator(bitSet, bitSet.ApproximateCardinality());
        AssertTrue(stream.MayHaveRemaining());
        stream.ForEach(20, ((_) => Fail()));
        AssertTrue(stream.MayHaveRemaining());
        stream.ForEach(100, ((doc) =>
        {
            AssertEquals(@base + iterator.NextDoc(), doc);
        }));
        AssertEquals(bitSet.PrevSetBit(99 - @base), iterator.DocID());
        AssertTrue(stream.MayHaveRemaining());
        stream.ForEach(200, ((doc) =>
        {
            AssertEquals(@base + iterator.NextDoc(), doc);
        }));
        AssertEquals(bitSet.PrevSetBit(bitSet.Length() - 1), iterator.DocID());
        AssertFalse(stream.MayHaveRemaining());
    }

    public virtual void TestCountUpTo()
    {
        FixedBitSet bitSet = RandomBitSet();
        int @base = 42;
        BitSetDocIdStream stream = new BitSetDocIdStream(bitSet, @base);
        AssertTrue(stream.MayHaveRemaining());
        AssertEquals(0, stream.Count(20));
        AssertTrue(stream.MayHaveRemaining());
        AssertEquals(bitSet.Cardinality(0, 100 - 42), stream.Count(100));
        AssertTrue(stream.MayHaveRemaining());
        AssertEquals(bitSet.Cardinality(100 - 42, bitSet.Length()), stream.Count(200));
        AssertFalse(stream.MayHaveRemaining());
    }

    public virtual void TestIntoArrayUpTo()
    {
        FixedBitSet bitSet = RandomBitSet();
        BitSetIterator bitSetIterator = new BitSetIterator(bitSet, 0L);
        bitSetIterator.NextDoc();
        int @base = 42;
        BitSetDocIdStream stream = new BitSetDocIdStream(bitSet, @base);
        int[] array = new int[16];
        int o = array.Length;
        int count = array.Length;
        for (int upTo = 0; upTo < bitSet.Length();)
        {
            int newUpTo = Math.Min(upTo + Random().NextInt(40), 100);
            for (int expected = bitSetIterator.DocID(); expected < newUpTo; expected = bitSetIterator.NextDoc())
            {
                if (o == count)
                {
                    count = stream.IntoArray(@base + newUpTo, array);
                    o = 0;
                }

                AssertEquals(expected + @base, array[o++]);
            }

            AssertEquals(count, o);
            AssertEquals(0, stream.IntoArray(@base + newUpTo, array));
            upTo = newUpTo;
        }
    }

    public virtual void TestMixForEachCountUpTo()
    {
        FixedBitSet bitSet = RandomBitSet();
        int @base = 42;
        BitSetDocIdStream stream = new BitSetDocIdStream(bitSet, @base);
        BitSetIterator iterator = new BitSetIterator(bitSet, bitSet.ApproximateCardinality());
        AssertTrue(stream.MayHaveRemaining());
        stream.ForEach(20, ((_) => Fail()));
        AssertTrue(stream.MayHaveRemaining());
        AssertEquals(0, stream.Count(30));
        AssertTrue(stream.MayHaveRemaining());
        stream.ForEach(100, ((doc) =>
        {
            AssertEquals(@base + iterator.NextDoc(), doc);
        }));
        AssertEquals(bitSet.PrevSetBit(99 - @base), iterator.DocID());
        AssertTrue(stream.MayHaveRemaining());
        AssertEquals(bitSet.Cardinality(100 - 42, 120 - 42), stream.Count(120));
        AssertTrue(stream.MayHaveRemaining());
        iterator.Advance(bitSet.PrevSetBit(120 - 1 - 42));
        stream.ForEach(200, ((doc) =>
        {
            AssertEquals(@base + iterator.NextDoc(), doc);
        }));
        AssertEquals(bitSet.PrevSetBit(bitSet.Length() - 1), iterator.DocID());
        AssertFalse(stream.MayHaveRemaining());
    }
}