using static Lucene.Search.BooleanClause;
using Lucene.Search;
using Lucene.Util;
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

namespace Lucene.Index;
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
    /// {@link #advanceExact(int)} returned {@code false}.
    /// </summary>
    /// <returns>numeric value</returns>
    public abstract long LongValue();
    /// <summary>
    /// Bulk retrieval of numeric doc values. This API helps reduce the performance impact of virtual
    /// function calls.
    /// 
    /// <p>This API behaves as if implemented as below, which is the default implementation:
    /// 
    /// <pre><code class="language-java">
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
    /// </code></pre>
    /// 
    /// <p><b>NOTE</b>: The {@code docs} array is required to be sorted in ascending order with no
    /// duplicates.
    /// 
    /// <p><b>NOTE</b>: This API doesn't allow callers to know which doc IDs have a value or not. If
    /// you need to exclude documents that don't have a value for this field, then you could apply a
    /// {@link FieldExistsQuery} as a {@link Occur#FILTER} clause. Another option is to fall back to
    /// using {@link #advanceExact} and {@link #longValue()} on ranges of doc IDs that may not be
    /// dense, e.g.
    /// 
    /// <pre><code class="language-java">
    /// if (size > 0 &amp; &amp; values.advannceExact(docs[0]) &amp; &amp; values.docIDRunEnd() &gt; docs[size - 1]) {
    ///   // use values#longValues to retrieve values
    /// } else {
    ///   // some docs may not have a value, use #advanceExact and #longValue
    /// }
    /// </code></pre>
    /// </summary>
    /// <param name = "size">the number of values to retrieve</param>
    /// <param name = "docs">the buffer of doc IDs whose values should be looked up</param>
    /// <param name = "values">the buffer of values to fill</param>
    /// <param name = "defaultValue">the value to put in the buffer when a document doesn't have a value</param>
    public virtual void LongValues(int size, int[] docs, long[] values, long defaultValue)
    {
        LongValues(size, docs, 0, values, 0, defaultValue);
    }

    /// <summary>
    /// Offset-aware variant of {@link #longValues(int, int[], long[], long)}. Reads {@code size} doc
    /// IDs starting at {@code docs[docsOffset]} and writes the corresponding values starting at {@code
    /// values[valuesOffset]}. This follows the same convention as {@link System#arraycopy}.
    /// </summary>
    /// <param name = "size">the number of values to retrieve</param>
    /// <param name = "docs">the buffer of doc IDs whose values should be looked up</param>
    /// <param name = "docsOffset">first position in {@code docs} to read</param>
    /// <param name = "values">the buffer of values to fill</param>
    /// <param name = "valuesOffset">first position in {@code values} to write</param>
    /// <param name = "defaultValue">the value to put in the buffer when a document doesn't have a value</param>
    public virtual void LongValues(int size, int[] docs, int docsOffset, long[] values, int valuesOffset, long defaultValue)
    {
        for (int di = docsOffset, vi = valuesOffset, end = docsOffset + size; di < end; di++, vi++)
        {
            long value;
            if (AdvanceExact(docs[di]))
            {
                value = LongValue();
            }
            else
            {
                value = defaultValue;
            }

            values[vi] = value;
        }
    }

    /// <summary>
    /// Fills a {@link org.apache.lucene.util.FixedBitSet} with the doc IDs in {@code [fromDoc, toDoc)}
    /// whose values are in {@code [minValue, maxValue]}. This is a bulk operation that avoids per-doc
    /// virtual dispatch overhead.
    /// 
    /// <p>The default implementation falls back to per-doc evaluation via {@link #advanceExact} and
    /// {@link #longValue}. Subclasses with random-access storage (e.g., dense fixed-bitsPerValue
    /// fields) can override this for significantly better performance.
    /// </summary>
    /// <param name = "fromDoc">first doc ID to evaluate (inclusive)</param>
    /// <param name = "toDoc">last doc ID to evaluate (exclusive)</param>
    /// <param name = "minValue">lower bound of the range (inclusive)</param>
    /// <param name = "maxValue">upper bound of the range (inclusive)</param>
    /// <param name = "bitSet">the bitset to fill</param>
    /// <param name = "offset">subtracted from each doc ID before setting the bit</param>
    public virtual void RangeIntoBitSet(int fromDoc, int toDoc, long minValue, long maxValue, FixedBitSet bitSet, int offset)
    {
        for (int d = fromDoc; d < toDoc; d++)
        {
            if (AdvanceExact(d))
            {
                long v = LongValue();
                if (v >= minValue && v <= maxValue)
                {
                    bitSet.Set(d - offset);
                }
            }
        }
    }
}