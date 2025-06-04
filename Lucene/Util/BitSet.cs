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
public abstract class BitSet : Bits, Accountable
{
    /// <summary>
    /// Build a {@link BitSet} from the content of the provided {@link DocIdSetIterator}. NOTE: this
    /// will fully consume the {@link DocIdSetIterator}.
    /// </summary>
    public static Lucene.Util.BitSet Of(DocIdSetIterator it, int maxDoc)
    {
        long cost = it.Cost();
        int threshold = maxDoc >>> 7;
        Lucene.Util.BitSet set;
        if (cost < threshold)
        {
            set = new SparseFixedBitSet(maxDoc);
        }
        else
        {
            set = new FixedBitSet(maxDoc);
        }

        set.Or(it);
        return set;
    }

    /// <summary>
    /// Clear all the bits of the set.
    /// 
    /// <p>Depending on the implementation, this may be significantly faster than clear(0, length).
    /// </summary>
    public virtual void Clear()
    {
        // default implementation for compatibility
        Clear(0, Length());
    }

    /// <summary>
    /// Set the bit at <code>i</code>.
    /// </summary>
    public abstract void Set(int i);
    /// <summary>
    /// Set the bit at <code>i</code>, returning <code>true</code> if it was previously set.
    /// </summary>
    public abstract bool GetAndSet(int i);
    /// <summary>
    /// Clear the bit at <code>i</code>.
    /// </summary>
    public abstract void Clear(int i);
    /// <summary>
    /// Clears a range of bits.
    /// </summary>
    /// <param name = "startIndex">lower index</param>
    /// <param name = "endIndex">one-past the last bit to clear</param>
    public abstract void Clear(int startIndex, int endIndex);
    /// <summary>
    /// Return the number of bits that are set. NOTE: this method is likely to run in linear time
    /// </summary>
    public abstract int Cardinality();
    /// <summary>
    /// Return an approximation of the cardinality of this set. Some implementations may trade accuracy
    /// for speed if they have the ability to estimate the cardinality of the set without iterating
    /// over all the data. The default implementation returns {@link #cardinality()}.
    /// </summary>
    public abstract int ApproximateCardinality();
    /// <summary>
    /// Returns the index of the last set bit before or on the index specified. -1 is returned if there
    /// are no more set bits.
    /// </summary>
    public abstract int PrevSetBit(int index);
    /// <summary>
    /// Returns the index of the first set bit starting at the index specified. {@link
    /// DocIdSetIterator#NO_MORE_DOCS} is returned if there are no more set bits.
    /// </summary>
    public virtual int NextSetBit(int index)
    {
        // Default implementation. Subclasses may be able to override with a more performant
        // implementation.
        return NextSetBit(index, Length());
    }

    /// <summary>
    /// Returns the index of the first set bit from start (inclusive) until end (exclusive). {@link
    /// DocIdSetIterator#NO_MORE_DOCS} is returned if there are no more set bits.
    /// </summary>
    public abstract int NextSetBit(int start, int end);
    /// <summary>
    /// Returns the index of the first unset (clear) bit at or after {@code index}, or {@link
    /// DocIdSetIterator#NO_MORE_DOCS} if every bit in {@code [index, length())} is set.
    /// </summary>
    public virtual int NextClearBit(int index)
    {
        return NextClearBit(index, Length());
    }

    /// <summary>
    /// Returns the first unset bit in {@code [start, upperBound)}, or {@link
    /// DocIdSetIterator#NO_MORE_DOCS} if none.
    /// </summary>
    public abstract int NextClearBit(int start, int upperBound);
    /// <summary>
    /// Assert that the current doc is -1.
    /// </summary>
    protected void CheckUnpositioned(DocIdSetIterator iter)
    {
        if (iter.DocID() != -1)
        {
            throw new InvalidOperationException("This operation only works with an unpositioned iterator, got current position = " + iter.DocID());
        }
    }

    /// <summary>
    /// Does in-place OR of the bits provided by the iterator. The state of the iterator after this
    /// operation terminates is undefined.
    /// </summary>
    public virtual void Or(DocIdSetIterator iter)
    {
        CheckUnpositioned(iter);
        for (int doc = iter.NextDoc(); doc != DocIdSetIterator.NO_MORE_DOCS; doc = iter.NextDoc())
        {
            Set(doc);
        }
    }

    public abstract long RamBytesUsed();
    public abstract bool Get(int index);
    public abstract int Length();
    public bool this[int index]
    {
        get
        {
            return Get(index);
        }
    }
}