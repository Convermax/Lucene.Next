using Lucene.Search;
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
public class DocBaseBitSetIterator : AbstractDocIdSetIterator
{
    private readonly FixedBitSet bits;
    private readonly int length;
    private readonly long cost;
    private readonly int docBase;
    public DocBaseBitSetIterator(FixedBitSet bits, long cost, int docBase)
    {
        if (cost < 0)
        {
            throw new ArgumentException("cost must be >= 0, got " + cost);
        }

        if ((docBase & 63) != 0)
        {
            throw new ArgumentException("docBase need to be a multiple of 64, got " + docBase);
        }

        this.bits = bits;
        this.length = bits.Length() + docBase;
        this.cost = cost;
        this.docBase = docBase;
    }

    /// <summary>
    /// Get the {@link FixedBitSet}. A docId will exist in this {@link DocIdSetIterator} if the bitset
    /// contains the (docId - {@link #getDocBase})
    /// </summary>
    /// <returns>the offset docId bitset</returns>
    public virtual FixedBitSet GetBitSet()
    {
        return bits;
    }

    /// <summary>
    /// Get the docBase. It is guaranteed that docBase is a multiple of 64.
    /// </summary>
    /// <returns>the docBase</returns>
    public virtual int GetDocBase()
    {
        return docBase;
    }

    public override int NextDoc()
    {
        return Advance(doc + 1);
    }

    public override int Advance(int target)
    {
        if (target >= length)
        {
            return doc = NO_MORE_DOCS;
        }

        int next = bits.NextSetBit(Math.Max(0, target - docBase));
        if (next == NO_MORE_DOCS)
        {
            return doc = NO_MORE_DOCS;
        }
        else
        {
            return doc = next + docBase;
        }
    }

    public override long Cost()
    {
        return cost;
    }

    public override void IntoBitSet(int upTo, FixedBitSet bitSet, int offset)
    {
        int actualUpto = Math.Min(upTo, length);
        // The destination bit set may be shorter than this bit set. This is only legal if all bits
        // beyond offset + bitSet.length() are clear. If not, the below call to `super.intoBitSet` will
        // throw an exception.
        actualUpto = MathUtil.UnsignedMin(actualUpto, offset + bitSet.Length());
        if (actualUpto > doc)
        {
            FixedBitSet.OrRange(bits, doc - docBase, bitSet, doc - offset, actualUpto - doc);
            // set the current doc
            Advance(actualUpto);
        }

        base.IntoBitSet(upTo, bitSet, offset);
    }
}