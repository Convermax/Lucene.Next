using Lucene.Search;

namespace Lucene.Util;

/// <summary>
/// Interface for Bitset-like structures.
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public interface IBits
{
    /// <summary>
    /// Returns the value of the bit with the specified <c>index</c>.
    /// </summary>
    /// <param name="index">index, should be non-negative and &lt; <c>Length()</c>. The result of passing
    ///     negative or out of bounds values is undefined by this interface, <b>just don't do it!</b></param>
    /// <returns><c>true</c> if the bit is set, <c>false</c> otherwise.</returns>
    bool Get(int index);
    /// <summary>
    /// Returns the number of bits in this set
    /// </summary>
    int Length();
    /// <summary>
    /// <para>
    /// Apply this <c>Bits</c> instance to the given <see cref="FixedBitSet"/>, which starts at the given
    /// <c>offset</c>.
    /// </para>
    /// <para>
    /// <c>offset</c> must be non-negative. For each index <c>i</c> into <c>bitSet</c>, if <c>bitSet.get(i)</c> is set then <c>offset + i</c> must be less than <c>Length()</c>: bits of
    /// <c>bitSet</c> whose corresponding index into this instance is out of range are not covered.
    /// Implementations that can detect such a bit cheaply -- <see cref="FixedBitSet.ApplyMask"/> and the
    /// <see cref="ILiveDocs"/> implementations do -- throw <see cref="ArgumentException"/>; the default
    /// implementation below reads <c>Get(int)</c> out of bounds instead, which is undefined per
    /// <c>Get</c>.
    /// </para>
    /// <para>
    /// Apart from that, this should behave the same way as the default implementation, which does
    /// the following:
    /// </para>
    /// <code>
    /// for (int i = bitSet.nextSetBit(0);
    ///     i != DocIdSetIterator.NO_MORE_DOCS;
    ///     i = i + 1 &gt;= bitSet.length() ? DocIdSetIterator.NO_MORE_DOCS : bitSet.nextSetBit(i + 1)) {
    ///   if (get(offset + i) == false) {
    ///     bitSet.clear(i);
    ///   }
    /// }
    /// </code>
    /// </summary>
    void ApplyMask(FixedBitSet bitSet, int offset)
    {
        for (int i = bitSet.NextSetBit(0); i != DocIdSetIterator.NO_MORE_DOCS; i = i + 1 >= bitSet.Length() ? DocIdSetIterator.NO_MORE_DOCS : bitSet.NextSetBit(i + 1))
        {
            if (Get(offset + i) == false)
            {
                bitSet.Clear(i);
            }
        }
    }

    internal static IBits[] EMPTY_ARRAY = new IBits[0];
    /// <summary>
    /// Bits impl of the specified length with all bits set.
    /// </summary>
    internal class MatchAllBits : IBits
    {
        internal readonly int len;
        public MatchAllBits(int len)
        {
            this.len = len;
        }

        public virtual bool Get(int index)
        {
            return true;
        }

        public virtual int Length()
        {
            return len;
        }
    }

    /// <summary>
    /// Bits impl of the specified length with no bits set.
    /// </summary>
    public class MatchNoBits : IBits
    {
        internal readonly int len;
        public MatchNoBits(int len)
        {
            this.len = len;
        }

        public virtual bool Get(int index)
        {
            return false;
        }

        public virtual int Length()
        {
            return len;
        }
    }

    bool this[int index]
    {
        get
        {
            return Get(index);
        }
    }
}
