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
public class TestNotDocIdSet : BaseDocIdSetTestCase<NotDocIdSet>
{
    public override NotDocIdSet CopyOf(Org.Apache.Lucene.Util.BitSet bs, int length)
    {
        FixedBitSet set = new FixedBitSet(length);
        for (int doc = bs.NextClearBit(0); doc < length; doc = bs.NextClearBit(doc + 1))
        {
            set.Set(doc);
        }

        return new NotDocIdSet(length, new BitDocIdSet(set));
    }

    public override void AssertEquals(int numBits, Org.Apache.Lucene.Util.BitSet ds1, NotDocIdSet ds2)
    {
        base.AssertEquals(numBits, ds1, ds2);
        Bits bits2 = ds2.Bits();
        // since we wrapped a FixedBitSet
        AssertNotNull(bits2);
        AssertEquals(numBits, bits2.Length());
        for (int i = 0; i < numBits; ++i)
        {
            AssertEquals(ds1[i], bits2[i]);
        }
    }

    public virtual void TestBits()
    {
        AssertNull(new NotDocIdSet(3, DocIdSet.EMPTY).Bits());
        AssertNotNull(new NotDocIdSet(3, new BitDocIdSet(new FixedBitSet(3))).Bits());
    }
}