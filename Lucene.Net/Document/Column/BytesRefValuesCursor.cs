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

namespace Lucene.Document.Column;
public abstract class BytesRefValuesCursor
{
    private readonly int size;
    /// <summary>
    /// Creates a cursor that will produce exactly {@code size} values, one per batch-local doc-id in
    /// {@code [0, size)}. {@code size} is fixed for the cursor's lifetime and must equal the dense
    /// column's {@code numDocs}.
    /// 
    /// <p>Lucene's internal indexing paths will not consume past {@code size} across {@link
    /// #nextValue()} and {@link #fillPackedPoints}. Defensive throws on overrun are still encouraged
    /// to catch misuse from external callers.
    /// </summary>
    protected BytesRefValuesCursor(int size)
    {
        this.size = size;
    }

    /// <summary>
    /// Total number of values this cursor will produce.
    /// </summary>
    public int Size()
    {
        return size;
    }

    /// <summary>
    /// Returns the next {@link BytesRef} value. Must not be called more than {@link #size()} times.
    /// </summary>
    public abstract BytesRef NextValue();
    /// <summary>
    /// Bulk-fill {@code length} fixed-width packed point records into {@code dst} starting at byte
    /// {@code offset}, advancing the cursor by {@code length}. Each value must be exactly {@code
    /// width} bytes and is passed through unchanged (no sortable encoding). Combined consumption
    /// across {@link #nextValue()} and this method must not exceed {@link #size()}.
    /// 
    /// <p>The default implementation calls {@link #nextValue()} per value and validates each length.
    /// Override when the backing data is optimizable (e.g. a contiguous packed array); such overrides
    /// take responsibility for the width contract.
    /// </summary>
    public virtual void FillPackedPoints(byte[] dst, int offset, int length, int width)
    {
        for (int i = 0; i < length; i++)
        {
            BytesRef v = NextValue();
            if (v.length != width)
            {
                throw new ArgumentException("dense point value has length=" + v.length + " but should be " + width);
            }

            Array.Copy(v.bytes, v.offset, dst, offset + i * width, width);
        }
    }
}