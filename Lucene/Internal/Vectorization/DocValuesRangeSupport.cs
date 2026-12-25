using Lucene.Util;

namespace Lucene.Internal.Vectorization;

/// <summary>
/// <para>
/// Interface for SIMD-accelerated doc values range operations.
/// </para>
/// <para>
/// Implementations fill a <see cref="FixedBitSet"/> with the doc IDs in a range whose values satisfy a
/// numeric range predicate. The default scalar implementation is used when the Panama Vector API is
/// unavailable; a SIMD-accelerated implementation is used otherwise.
/// </para>
/// </summary>
/// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
public interface IDocValuesRangeSupport
{
    /// <summary>
    /// <para>
    /// Fills <c>bitSet</c> with the doc IDs in <c>[fromDoc, toDoc)</c> whose values (read via <c>values</c>) are in <c>[minValue, maxValue]</c>.
    /// </para>
    /// <para>
    /// Callers must ensure that <c>0 &lt;= fromDoc &lt;= toDoc</c> and that every index in <c>[fromDoc, toDoc)</c> is valid for <c>values</c>. Otherwise, the behavior is undefined and
    /// implementations may throw exceptions.
    /// </para>
    /// </summary>
    /// <param name="values">random-access reader for the doc values</param>
    /// <param name="fromDoc">first doc ID to evaluate (inclusive)</param>
    /// <param name="toDoc">last doc ID to evaluate (exclusive)</param>
    /// <param name="minValue">lower bound of the range (inclusive)</param>
    /// <param name="maxValue">upper bound of the range (inclusive)</param>
    /// <param name="bitSet">the bitset to fill</param>
    /// <param name="offset">subtracted from each doc ID before setting the bit</param>
    void RangeIntoBitSet(LongValues values, int fromDoc, int toDoc, long minValue, long maxValue, FixedBitSet bitSet, int offset);

    /// <summary>
    /// <para>
    /// Fills <c>bitSet</c> with docs in <c>[fromDoc, toDoc)</c> whose sorted numeric values contain
    /// at least one value in <c>[minValue, maxValue]</c>.
    /// </para>
    /// <para>
    /// This method only supports <b>fixed-cardinality</b> fields where every document has exactly
    /// <c>cardinality</c> values stored contiguously starting at index <c>doc * cardinality</c>.
    /// </para>
    /// <para>
    /// Callers must ensure that <c>0 &lt;= fromDoc &lt;= toDoc</c> and that every index in <c>[(long) fromDoc * cardinality, (long) toDoc * cardinality)</c> is valid for <c>values</c>.
    /// Otherwise, the behavior is undefined and implementations may throw exceptions.
    /// </para>
    /// </summary>
    /// <param name="cardinality">number of values per document (must be &gt; 0)</param>
    void SortedNumericRangeIntoBitSet(LongValues values, int fromDoc, int toDoc, int cardinality, long minValue, long maxValue, FixedBitSet bitSet, int offset)
    {
        for (int doc = fromDoc; doc < toDoc; doc++)
        {
            long valueOffset = (long)doc * cardinality;
            for (int i = 0; i < cardinality; i++)
            {
                long value = values[valueOffset + i];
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
