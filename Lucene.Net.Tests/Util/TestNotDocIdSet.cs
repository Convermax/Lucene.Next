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
public class TestNotDocIdSet : BaseDocIdSetTestCase<NotDocIdSet>
{
    public override NotDocIdSet CopyOf(Lucene.Util.BitSet bs, int length)
    {
        FixedBitSet set = new FixedBitSet(length);
        for (int doc = bs.NextClearBit(0); doc < length; doc = bs.NextClearBit(doc + 1))
        {
            set.Set(doc);
        }

        return new NotDocIdSet(length, new BitDocIdSet(set));
    }

    public virtual void TestDocIDRunEndContiguousRun()
    {
        int maxDoc = Random().NextInt(2, 1000);
        Lucene.Util.BitSet bs = new Lucene.Util.BitSet();
        int start = Random().NextInt(0, maxDoc - 1);
        int end = Random().NextInt(start + 1, maxDoc);
        for (int d = start; d < end; d++)
        {
            bs.Set(d);
        }

        AssertDocIDRunEndMatches(bs, maxDoc, CopyOf(bs, maxDoc));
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
                continue;
            }

            AssertDocIDRunEndMatches(bs, maxDoc, CopyOf(bs, maxDoc));
        }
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

    private static int ExpectedDocIDRunEnd(Lucene.Util.BitSet bs, int maxDoc, int doc)
    {
        int end = doc + 1;
        while (end < maxDoc && bs[end])
        {
            end++;
        }

        return end;
    }

    private static void AssertDocIDRunEndMatches(Lucene.Util.BitSet bs, int maxDoc, NotDocIdSet set)
    {
        DocIdSetIterator it = set.GetEnumerator();
        AssertNotNull(it);
        for (int doc = it.NextDoc(); doc != DocIdSetIterator.NO_MORE_DOCS; doc = it.NextDoc())
        {
            AssertTrue(bs[doc]);
            AssertEquals(ExpectedDocIDRunEnd(bs, maxDoc, doc), it.DocIDRunEnd());
        }
    }
}