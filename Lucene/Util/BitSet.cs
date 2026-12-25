using Lucene.Search;

namespace Lucene.Util;

/// <summary>
/// Base implementation for a bit set.
/// </summary>
/// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
public abstract class BitSet : IBits, IAccountable
{
    /// <summary>
    /// Build a <see cref="BitSet"/> from the content of the provided <see cref="DocIdSetIterator"/>. NOTE: this
    /// will fully consume the <see cref="DocIdSetIterator"/>.
    /// </summary>
    public static BitSet Of(DocIdSetIterator it, int maxDoc)
    {
        long cost = it.Cost();
        int threshold = maxDoc >>> 7;
        BitSet set;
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
    /// <para>
    /// Clear all the bits of the set.
    /// </para>
    /// <para>
    /// Depending on the implementation, this may be significantly faster than clear(0, length).
    /// </para>
    /// </summary>
    public virtual void Clear()
    {
        // default implementation for compatibility
        Clear(0, Length());
    }

    /// <summary>
    /// Set the bit at <c>i</c>.
    /// </summary>
    public abstract void Set(int i);
    /// <summary>
    /// Set the bit at <c>i</c>, returning <c>true</c> if it was previously set.
    /// </summary>
    public abstract bool GetAndSet(int i);
    /// <summary>
    /// Clear the bit at <c>i</c>.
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
    /// over all the data. The default implementation returns <see cref="Cardinality()"/>.
    /// </summary>
    public abstract int ApproximateCardinality();
    /// <summary>
    /// Returns the index of the last set bit before or on the index specified. -1 is returned if there
    /// are no more set bits.
    /// </summary>
    public abstract int PrevSetBit(int index);
    /// <summary>
    /// Returns the index of the first set bit starting at the index specified. <c>DocIdSetIterator.NO_MORE_DOCS</c> is returned if there are no more set bits.
    /// </summary>
    public virtual int NextSetBit(int index)
    {
        // Default implementation. Subclasses may be able to override with a more performant
        // implementation.
        return NextSetBit(index, Length());
    }

    /// <summary>
    /// Returns the index of the first set bit from start (inclusive) until end (exclusive). <c>DocIdSetIterator.NO_MORE_DOCS</c> is returned if there are no more set bits.
    /// </summary>
    public abstract int NextSetBit(int start, int end);
    /// <summary>
    /// Returns the index of the first unset (clear) bit at or after <c>index</c>, or <c>DocIdSetIterator.NO_MORE_DOCS</c> if every bit in <c>[index, length())</c> is set.
    /// </summary>
    public virtual int NextClearBit(int index)
    {
        return NextClearBit(index, Length());
    }

    /// <summary>
    /// Returns the first unset bit in <c>[start, upperBound)</c>, or <c>DocIdSetIterator.NO_MORE_DOCS</c> if none.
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
