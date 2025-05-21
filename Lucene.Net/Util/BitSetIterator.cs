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
public class BitSetIterator : DocIdSetIterator
{
    private static T GetBitSet<T>(DocIdSetIterator iterator, Type clazz)
        where T : Org.Apache.Lucene.Util.BitSet
    {
        if (iterator is BitSetIterator)
        {
            Org.Apache.Lucene.Util.BitSet bits = ((BitSetIterator)(iterator)).bits;
            if (!(bits != null))
                Debug.Fail("bits!=null");
            if (clazz.IsInstance(bits))
            {
                return clazz.Cast(bits);
            }
        }

        return null;
    }

    /// <summary>
    /// If the provided iterator wraps a {@link FixedBitSet}, returns it, otherwise returns null.
    /// </summary>
    public static FixedBitSet GetFixedBitSetOrNull(DocIdSetIterator iterator)
    {
        return GetBitSet(iterator, typeof(FixedBitSet));
    }

    /// <summary>
    /// If the provided iterator wraps a {@link SparseFixedBitSet}, returns it, otherwise returns null.
    /// </summary>
    public static SparseFixedBitSet GetSparseFixedBitSetOrNull(DocIdSetIterator iterator)
    {
        return GetBitSet(iterator, typeof(SparseFixedBitSet));
    }

    private readonly Org.Apache.Lucene.Util.BitSet bits;
    private readonly int length;
    private readonly long cost;
    private int doc = -1;
    /// <summary>
    /// Sole constructor.
    /// </summary>
    public BitSetIterator(Org.Apache.Lucene.Util.BitSet bits, long cost)
    {
        if (cost < 0)
        {
            throw new ArgumentException("cost must be >= 0, got " + cost);
        }

        this.bits = bits;
        this.length = bits.length();
        this.cost = cost;
    }

    /// <summary>
    /// Return the wrapped {@link BitSet}.
    /// </summary>
    public virtual Org.Apache.Lucene.Util.BitSet GetBitSet()
    {
        return bits;
    }

    public override int DocID()
    {
        return doc;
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
}