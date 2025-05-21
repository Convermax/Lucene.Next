using Org.Apache.Lucene.Search;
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
public class BitDocIdSet : DocIdSet
{
    private static readonly long BASE_RAM_BYTES_USED = RamUsageEstimator.ShallowSizeOfInstance(typeof(BitDocIdSet));
    private readonly Org.Apache.Lucene.Util.BitSet set;
    private readonly long cost;
    /// <summary>
    /// Wrap the given {@link BitSet} as a {@link DocIdSet}. The provided {@link BitSet} must not be
    /// modified afterwards.
    /// </summary>
    public BitDocIdSet(Org.Apache.Lucene.Util.BitSet set, long cost)
    {
        if (cost < 0)
        {
            throw new ArgumentException("cost must be >= 0, got " + cost);
        }

        this.set = set;
        this.cost = cost;
    }

    /// <summary>
    /// Same as {@link #BitDocIdSet(BitSet, long)} but uses the set's {@link
    /// BitSet#approximateCardinality() approximate cardinality} as a cost.
    /// </summary>
    public BitDocIdSet(Org.Apache.Lucene.Util.BitSet set) : this(set, set.ApproximateCardinality())
    {
    }

    public override DocIdSetIterator GetEnumerator()
    {
        return new BitSetIterator(set, cost);
    }

    public override Org.Apache.Lucene.Util.BitSet Bits()
    {
        return set;
    }

    public override long RamBytesUsed()
    {
        return BASE_RAM_BYTES_USED + set.RamBytesUsed();
    }

    public override string ToString()
    {
        return GetType().GetSimpleName() + "(set=" + set + ",cost=" + cost + ")";
    }
}