using Lucene.Util;

namespace Lucene.Index;

/// <summary>
/// A list of per-document numeric values, sorted according to <c>long.Compare(long, long)</c>.
/// </summary>
public abstract class SortedNumericDocValues : DocValuesIterator
{
    /// <summary>
    /// Sole constructor. (For invocation by subclass constructors, typically implicit.)
    /// </summary>
    protected SortedNumericDocValues()
    {
    }

    /// <summary>
    /// Iterates to the next value in the current document. Do not call this more than <see cref="DocValueCount"/> times for the document.
    /// </summary>
    public abstract long NextValue();
    /// <summary>
    /// The values of many documents as ordinals, those of one document after those of the other. For whoever only counts them: Java has no such method, there
    /// each value is asked for. Nothing moves.
    /// </summary>
    /// <param name="docs">documents in order</param>
    /// <returns>how many ordinals there are, or -1 where this way does not exist, because not every document has a value</returns>
    internal virtual int AllOrdinals(ReadOnlySpan<int> docs, ref int[] ordinals)
    {
        return -1;
    }

    /// <summary>
    /// Retrieves the number of values for the current document. This must always be greater than zero.
    /// It is illegal to call this method after <c>AdvanceExact(int)</c> returned <c>false</c>.
    /// </summary>
    public abstract int DocValueCount { get; }
    /// <summary>
    /// <para>
    /// Fills a <see cref="FixedBitSet"/> with the doc IDs in <c>[fromDoc, toDoc)</c> whose sorted numeric
    /// values contain at least one value in <c>[minValue, maxValue]</c>.
    /// </para>
    /// <para>
    /// The default implementation falls back to per-doc evaluation via <c>AdvanceExact(int)</c>,
    /// <see cref="DocValueCount"/>, and <see cref="NextValue()"/>. Subclasses with random-access storage can
    /// override this to avoid per-doc virtual dispatch.
    /// </para>
    /// <para>
    /// Callers should not rely on the final iterator position after this method returns.
    /// Implementations may advance through some or all of the requested range.
    /// </para>
    /// </summary>
    /// <param name="fromDoc">first doc ID to evaluate (inclusive)</param>
    /// <param name="toDoc">last doc ID to evaluate (exclusive)</param>
    /// <param name="minValue">lower bound of the range (inclusive)</param>
    /// <param name="maxValue">upper bound of the range (inclusive)</param>
    /// <param name="bitSet">the bitset to fill</param>
    /// <param name="offset">subtracted from each doc ID before setting the bit</param>
    public virtual void RangeIntoBitSet(int fromDoc, int toDoc, long minValue, long maxValue, FixedBitSet bitSet, int offset)
    {
        for (int doc = fromDoc; doc < toDoc; doc++)
        {
            if (AdvanceExact(doc))
            {
                for (int i = 0, count = DocValueCount; i < count; i++)
                {
                    long value = NextValue();
                    if (value >= minValue)
                    {
                        if (value <= maxValue)
                        {
                            bitSet.Set(doc - offset);
                        }

                        break;
                    }
                }
            }
        }
    }
}
