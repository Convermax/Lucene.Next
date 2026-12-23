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
public class TestRangeDocIdStream : LuceneTestCase
{
    public virtual void TestForEach()
    {
        RangeDocIdStream stream = new RangeDocIdStream(42, 100);
        int[] expected = new int[]
        {
            42
        };
        stream.ForEach(((doc) =>
        {
            AssertEquals(expected[0]++, doc);
        }));
        AssertEquals(100, expected[0]);
    }

    public virtual void TestCount()
    {
        RangeDocIdStream stream = new RangeDocIdStream(42, 100);
        AssertEquals(100 - 42, stream.Count());
    }

    public virtual void TestIntoArray()
    {
        RangeDocIdStream stream = new RangeDocIdStream(42, 100);
        int[] array = new int[16];
        int o = array.Length;
        int count = array.Length;
        for (int i = 42; i < 100; ++i)
        {
            if (o == count)
            {
                count = stream.IntoArray(array);
                o = 0;
                if (100 - i >= array.Length)
                {
                    AssertEquals(array.Length, count);
                }
            }

            AssertEquals(i, array[o++]);
        }

        AssertEquals(count, o);
    }

    public virtual void TestIntoBitSet()
    {
        RangeDocIdStream stream = new RangeDocIdStream(42, 100);
        FixedBitSet bitSet = new FixedBitSet(58);

        stream.IntoBitSet(DocIdSetIterator.NO_MORE_DOCS, bitSet, 42);

        AssertEquals(58, bitSet.Cardinality());
        AssertFalse(stream.MayHaveRemaining());
    }

    public virtual void TestForEachUpTo()
    {
        RangeDocIdStream stream = new RangeDocIdStream(42, 100);
        int[] expected = new int[]
        {
            42
        };
        AssertTrue(stream.MayHaveRemaining());
        stream.ForEach(20, ((_) => Fail()));
        AssertTrue(stream.MayHaveRemaining());
        stream.ForEach(65, ((doc) =>
        {
            AssertEquals(expected[0]++, doc);
        }));
        AssertEquals(65, expected[0]);
        AssertTrue(stream.MayHaveRemaining());
        stream.ForEach(120, ((doc) =>
        {
            AssertEquals(expected[0]++, doc);
        }));
        AssertEquals(100, expected[0]);
        AssertFalse(stream.MayHaveRemaining());
    }

    public virtual void TestCountUpTo()
    {
        RangeDocIdStream stream = new RangeDocIdStream(42, 100);
        AssertTrue(stream.MayHaveRemaining());
        AssertEquals(0, stream.Count(20));
        AssertTrue(stream.MayHaveRemaining());
        AssertEquals(65 - 42, stream.Count(65));
        AssertTrue(stream.MayHaveRemaining());
        AssertEquals(100 - 65, stream.Count(120));
        AssertFalse(stream.MayHaveRemaining());
    }

    public virtual void TestIntoArrayUpTo()
    {
        RangeDocIdStream stream = new RangeDocIdStream(42, 100);
        int[] array = new int[16];
        int o = array.Length;
        int count = array.Length;
        for (int upTo = 42; upTo < 100;)
        {
            int newUpTo = Math.Min(upTo + Random().NextInt(40), 100);
            for (int i = upTo; i < newUpTo; ++i)
            {
                if (o == count)
                {
                    count = stream.IntoArray(newUpTo, array);
                    o = 0;
                    if (newUpTo - i >= array.Length)
                    {
                        AssertEquals(array.Length, count);
                    }
                }

                AssertEquals(i, array[o++]);
            }

            AssertEquals(count, o);
            upTo = newUpTo;
        }
    }

    public virtual void TestMixForEachCountUpTo()
    {
        RangeDocIdStream stream = new RangeDocIdStream(42, 100);
        int[] expected = new int[]
        {
            42
        };
        AssertTrue(stream.MayHaveRemaining());
        stream.ForEach(65, ((doc) =>
        {
            AssertEquals(expected[0]++, doc);
        }));
        AssertEquals(65, expected[0]);
        AssertTrue(stream.MayHaveRemaining());
        AssertEquals(80 - 65, stream.Count(80));
        expected[0] = 80;
        AssertTrue(stream.MayHaveRemaining());
        stream.ForEach(90, ((doc) =>
        {
            AssertEquals(expected[0]++, doc);
        }));
        AssertEquals(90, expected[0]);
        AssertTrue(stream.MayHaveRemaining());
        AssertEquals(100 - 90, stream.Count(120));
        AssertFalse(stream.MayHaveRemaining());
    }
}