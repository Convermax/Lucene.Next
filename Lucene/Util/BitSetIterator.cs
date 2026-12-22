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
public class BitSetIterator : AbstractDocIdSetIterator
{
    private static T GetBitSet<T>(DocIdSetIterator iterator, Type clazz)
        where T : Lucene.Util.BitSet
    {
        if (iterator is BitSetIterator bsi)
        {
            Lucene.Util.BitSet bits = bsi.bits;
            if (!(bits != null))
                throw new InvalidOperationException("bits!=null");
            if (clazz.IsInstance(bits))
            {
                return clazz.Cast<T>(bits);
            }
        }

        return null;
    }

    /// <summary>
    /// If the provided iterator wraps a {@link FixedBitSet}, returns it, otherwise returns null.
    /// </summary>
    public static FixedBitSet GetFixedBitSetOrNull(DocIdSetIterator iterator)
    {
        return GetBitSet<FixedBitSet>(iterator, typeof(FixedBitSet));
    }

    /// <summary>
    /// If the provided iterator wraps a {@link SparseFixedBitSet}, returns it, otherwise returns null.
    /// </summary>
    public static SparseFixedBitSet GetSparseFixedBitSetOrNull(DocIdSetIterator iterator)
    {
        return GetBitSet<SparseFixedBitSet>(iterator, typeof(SparseFixedBitSet));
    }

    private readonly Lucene.Util.BitSet bits;
    private readonly int length;
    private readonly long cost;
    /// <summary>
    /// Sole constructor.
    /// </summary>
    public BitSetIterator(Lucene.Util.BitSet bits, long cost)
    {
        if (cost < 0)
        {
            throw new ArgumentException("cost must be >= 0, got " + cost);
        }

        this.bits = bits;
        this.length = bits.Length();
        this.cost = cost;
    }

    /// <summary>
    /// Return the wrapped {@link BitSet}.
    /// </summary>
    public virtual Lucene.Util.BitSet GetBitSet()
    {
        return bits;
    }

    /// <summary>
    /// Set the current doc id that this iterator is on.
    /// </summary>
    public virtual void SetDocId(int docId)
    {
        this.doc = docId;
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

        return doc = bits.NextSetBit(target);
    }

    public override long Cost()
    {
        return cost;
    }

    public override int DocIDRunEnd()
    {
        if (!(doc != NO_MORE_DOCS))
            throw new InvalidOperationException("doc!=NO_MORE_DOCS");
        int next = doc + 1;
        if (next >= length)
        {
            return length;
        }

        int end = bits.NextClearBit(next);
        return end == NO_MORE_DOCS ? length : end;
    }

    public override void IntoBitSet(int upTo, FixedBitSet bitSet, int offset)
    {
        if (upTo > doc && bits is FixedBitSet fixedBits)
        {
            int actualUpto = Math.Min(upTo, length);
            // The destination bit set may be shorter than this bit set. This is only legal if all bits
            // beyond offset + bitSet.length() are clear. If not, the below call to `super.intoBitSet`
            // will throw an exception.
            actualUpto = MathUtil.UnsignedMin(actualUpto, offset + bitSet.Length());
            FixedBitSet.OrRange(fixedBits, doc, bitSet, doc - offset, actualUpto - doc);
            // set the current doc
            Advance(actualUpto);
        }

        base.IntoBitSet(upTo, bitSet, offset);
    }
}