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
public abstract class BinaryDocValues : DocValuesIterator
{
    /// <summary>
    /// Sole constructor. (For invocation by subclass constructors, typically implicit.)
    /// </summary>
    protected BinaryDocValues()
    {
    }

    /// <summary>
    /// Returns the binary value for the current document ID. It is illegal to call this method after
    /// {@link #advanceExact(int)} returned {@code false}.
    /// </summary>
    /// <returns>binary value</returns>
    public abstract BytesRef BinaryValue();

    /// <summary>
    /// Bulk retrieval of binary doc values. This API helps reduce the performance impact of virtual
    /// function calls.
    /// 
    /// <p>This API behaves as if implemented as below, which is the default implementation:
    /// 
    /// <pre><code class="language-java">
    /// public void binaryValues(int size, int[] docs, BytesRef[] values) throws IOException {
    ///   for (int i = 0; i &lt; size; ++i) {
    ///     int doc = docs[i];
    ///     if (advanceExact(doc)) {
    ///       values[i] = BytesRef.deepCopyOf(binaryValue());
    ///     } else {
    ///       values[i] = null;
    ///     }
    ///   }
    /// }
    /// </code></pre>
    /// 
    /// <p><b>NOTE</b>: The {@code docs} array is required to be sorted in ascending order with no
    /// duplicates.
    /// 
    /// <p><b>NOTE</b>: Documents that don't have a value for this field will have their corresponding
    /// entry set to {@code null}. If you need to exclude documents that don't have a value, then you
    /// could apply a {@link FieldExistsQuery} as a {@link Occur#FILTER} clause. Another option is to
    /// fall back to using {@link #advanceExact} and {@link #binaryValue()} on ranges of doc IDs that
    /// may not be dense, e.g.
    /// 
    /// <pre><code class="language-java">
    /// if (size &gt; 0 &amp;&amp; values.advanceExact(docs[0]) &amp;&amp; values.docIDRunEnd() &gt; docs[size - 1]) {
    ///   // use values#binaryValues to retrieve values
    /// } else {
    ///   // some docs may not have a value, use #advanceExact and #binaryValue
    /// }
    /// </code></pre>
    /// 
    /// <p><b>NOTE</b>: Each returned {@link BytesRef} is a deep copy owned by the caller and remains
    /// valid after subsequent calls.
    /// </summary>
    /// <param name = "size">the number of values to retrieve</param>
    /// <param name = "docs">the buffer of doc IDs whose values should be looked up</param>
    /// <param name = "values">the buffer of values to fill; entries are set to {@code null} when a document
    /// doesn't have a value</param>
    /// <remarks>@deprecated This method will be removed in 11.0. Use {@link #advanceExact(int)} and {@link
    /// #binaryValue()} instead.</remarks>
    [Obsolete]
    public virtual void BinaryValues(int size, int[] docs, BytesRef[] values)
    {
        BinaryValues(size, docs, 0, values, 0);
    }

    /// <summary>
    /// Offset-aware variant of {@link #binaryValues(int, int[], BytesRef[])}. Reads {@code size} doc
    /// IDs starting at {@code docs[docsOffset]} and writes the corresponding values starting at {@code
    /// values[valuesOffset]}. This follows the same convention as {@link System#arraycopy}.
    /// </summary>
    /// <param name = "size">the number of values to retrieve</param>
    /// <param name = "docs">the buffer of doc IDs whose values should be looked up</param>
    /// <param name = "docsOffset">first position in {@code docs} to read</param>
    /// <param name = "values">the buffer of values to fill; entries are set to {@code null} when a document
    /// doesn't have a value</param>
    /// <param name = "valuesOffset">first position in {@code values} to write</param>
    /// <remarks>@deprecated This method will be removed in 11.0. Some implementations can cause large
    /// allocations and overflows. Use {@link #advanceExact(int)} and {@link #binaryValue()}
    /// instead.</remarks>
    [Obsolete]
    public virtual void BinaryValues(int size, int[] docs, int docsOffset, BytesRef[] values, int valuesOffset)
    {
        for (int di = docsOffset, vi = valuesOffset, end = docsOffset + size; di < end; di++, vi++)
        {
            if (AdvanceExact(docs[di]))
            {
                values[vi] = BytesRef.DeepCopyOf(BinaryValue());
            }
            else
            {
                values[vi] = null;
            }
        }
    }
}