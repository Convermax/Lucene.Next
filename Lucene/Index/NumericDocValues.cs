using Lucene.Util;

namespace Lucene.Index;

/// <summary>
/// A per-document numeric value.
/// </summary>
public abstract class NumericDocValues : DocValuesIterator
{
    /// <summary>
    /// Sole constructor. (For invocation by subclass constructors, typically implicit.)
    /// </summary>
    protected NumericDocValues()
    {
    }

    /// <summary>
    /// Returns the numeric value for the current document ID. It is illegal to call this method after
    /// <c>AdvanceExact(int)</c> returned <c>false</c>.
    /// </summary>
    /// <returns>numeric value</returns>
    public abstract long LongValue { get; }

    /// <summary>
    /// A way to the same values without a call for each, if they are norms of one byte, else null. It moves this iterator along.
    /// </summary>
    internal virtual NormsAhead GetNormsAhead()
    {
        return null;
    }

    /// <summary>
    /// <para>
    /// Bulk retrieval of numeric doc values. This API helps reduce the performance impact of virtual
    /// function calls.
    /// </para>
    /// <para>
    /// This API behaves as if implemented as below, which is the default implementation:
    /// </para>
    /// <code>
    /// public void longValues(int size, int[] docs, long[] values, long defaultValue) throws IOException {
    ///   for (int i = 0; i &lt; size; ++i) {
    ///     int doc = docs[i];
    ///     long value;
    ///     if (advanceExact(doc)) {
    ///       value = longValue();
    ///     } else {
    ///       value = defaultValue;
    ///     }
    ///     values[i] = value;
    ///   }
    /// }
    /// </code>
    /// <para>
    /// <b>NOTE</b>: The <c>docs</c> array is required to be sorted in ascending order with no
    /// duplicates.
    /// </para>
    /// <para>
    /// <b>NOTE</b>: This API doesn't allow callers to know which doc IDs have a value or not. If
    /// you need to exclude documents that don't have a value for this field, then you could apply a
    /// <see cref="Lucene.Search.FieldExistsQuery"/> as a <see cref="Lucene.Search.Occur.Filter"/> clause. Another option is to fall back to
    /// using <c>AdvanceExact</c> and <see cref="LongValue"/> on ranges of doc IDs that may not be
    /// dense, e.g.
    /// </para>
    /// <code>
    /// if (size &gt; 0 &amp; &amp; values.advannceExact(docs[0]) &amp; &amp; values.DocIDRunEnd &gt; docs[size - 1]) {
    ///   // use values#longValues to retrieve values
    /// } else {
    ///   // some docs may not have a value, use #advanceExact and #longValue
    /// }
    /// </code>
    /// </summary>
    /// <param name="size">the number of values to retrieve</param>
    /// <param name="docs">the buffer of doc IDs whose values should be looked up</param>
    /// <param name="values">the buffer of values to fill</param>
    /// <param name="defaultValue">the value to put in the buffer when a document doesn't have a value</param>
    public virtual void LongValues(int size, int[] docs, long[] values, long defaultValue)
    {
        LongValues(size, docs, 0, values, 0, defaultValue);
    }

    /// <summary>
    /// Offset-aware variant of <see cref="LongValues(int, int[], long[], long)"/>. Reads <c>size</c> doc
    /// IDs starting at <c>docs[docsOffset]</c> and writes the corresponding values starting at <c>values[valuesOffset]</c>. This follows the same convention as <c>System.Arraycopy</c>.
    /// </summary>
    /// <param name="size">the number of values to retrieve</param>
    /// <param name="docs">the buffer of doc IDs whose values should be looked up</param>
    /// <param name="docsOffset">first position in <c>docs</c> to read</param>
    /// <param name="values">the buffer of values to fill</param>
    /// <param name="valuesOffset">first position in <c>values</c> to write</param>
    /// <param name="defaultValue">the value to put in the buffer when a document doesn't have a value</param>
    public virtual void LongValues(int size, int[] docs, int docsOffset, long[] values, int valuesOffset, long defaultValue)
    {
        for (int di = docsOffset, vi = valuesOffset, end = docsOffset + size; di < end; di++, vi++)
        {
            long value;
            if (AdvanceExact(docs[di]))
            {
                value = LongValue;
            }
            else
            {
                value = defaultValue;
            }

            values[vi] = value;
        }
    }

    /// <summary>
    /// <para>
    /// Fills a <c>Lucene.util.FixedBitSet</c> with the doc IDs in <c>[fromDoc, toDoc)</c>
    /// whose values are in <c>[minValue, maxValue]</c>. This is a bulk operation that avoids per-doc
    /// virtual dispatch overhead.
    /// </para>
    /// <para>
    /// The default implementation falls back to per-doc evaluation via <c>AdvanceExact</c> and
    /// <see cref="LongValue"/>. Subclasses with random-access storage (e.g., dense fixed-bitsPerValue
    /// fields) can override this for significantly better performance.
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
        for (int d = fromDoc; d < toDoc; d++)
        {
            if (AdvanceExact(d))
            {
                long v = LongValue;
                if (v >= minValue && v <= maxValue)
                {
                    bitSet.Set(d - offset);
                }
            }
        }
    }

    /// <summary>
    /// Whether every document has a value and <see cref="RangeIntoBitSet"/> compares many of them at once, so that it costs less than a look at every
    /// thirtieth value.
    /// </summary>
    internal virtual bool HasBulkRange => false;
}
