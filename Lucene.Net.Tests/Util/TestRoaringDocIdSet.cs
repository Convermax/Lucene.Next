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
public class TestRoaringDocIdSet : BaseDocIdSetTestCase<RoaringDocIdSet>
{
    public override RoaringDocIdSet CopyOf(Org.Apache.Lucene.Util.BitSet bs, int length)
    {
        RoaringDocIdSet.Builder builder = new RoaringDocIdSet.Builder(length);
        for (int i = bs.NextSetBit(0); i != -1; i = bs.NextSetBit(i + 1))
        {
            builder.Add(i);
        }

        return builder.Build();
    }

    public override void AssertEquals(int numBits, Org.Apache.Lucene.Util.BitSet ds1, RoaringDocIdSet ds2)
    {
        base.AssertEquals(numBits, ds1, ds2);
        AssertEquals(ds1.Cardinality(), ds2.Cardinality());
    }
}