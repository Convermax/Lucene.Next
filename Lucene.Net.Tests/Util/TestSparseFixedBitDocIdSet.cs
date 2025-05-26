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
public class TestSparseFixedBitDocIdSet : BaseDocIdSetTestCase<BitDocIdSet>
{
    public override BitDocIdSet CopyOf(Org.Apache.Lucene.Util.BitSet bs, int length)
    {
        SparseFixedBitSet set = new SparseFixedBitSet(length);
        // SparseFixedBitSet can be sensitive to the order of insertion so
        // randomize insertion a bit
        IList<int> buffer = new List();
        for (int doc = bs.NextSetBit(0); doc != -1; doc = bs.NextSetBit(doc + 1))
        {
            buffer.Add(doc);
            if (buffer.Count >= 100000)
            {
                Collections.Shuffle(buffer, Random());
                foreach (int i in buffer)
                {
                    set.Set(i);
                }

                buffer.Clear();
            }
        }

        Collections.Shuffle(buffer, Random());
        foreach (int i in buffer)
        {
            set.Set(i);
        }

        return new BitDocIdSet(set, set.ApproximateCardinality());
    }

    public override void AssertEquals(int numBits, Org.Apache.Lucene.Util.BitSet ds1, BitDocIdSet ds2)
    {
        for (int i = 0; i < numBits; ++i)
        {
            AssertEquals(ds1[i], ds2.Bits()[i]);
        }

        AssertEquals(ds1.Cardinality(), ds2.Bits().Cardinality());
        base.AssertEquals(numBits, ds1, ds2);
    }
}