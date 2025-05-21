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
public class TestFixedBitDocIdSet : BaseDocIdSetTestCase<BitDocIdSet>
{
    public override BitDocIdSet CopyOf(Org.Apache.Lucene.Util.BitSet bs, int length)
    {
        FixedBitSet set = new FixedBitSet(length);
        for (int doc = bs.NextSetBit(0); doc != -1; doc = bs.NextSetBit(doc + 1))
        {
            set.Set(doc);
        }

        return new BitDocIdSet(set);
    }
}