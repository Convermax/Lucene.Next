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
public abstract class LongValuesCursor
{
    private readonly int size;
    /// <summary>
    /// Creates a cursor that will produce exactly {@code size} values, one per batch-local doc-id in
    /// {@code [0, size)}. {@code size} is fixed for the cursor's lifetime and must equal the dense
    /// column's {@code numDocs}.
    /// 
    /// <p>Lucene's internal indexing paths will not consume past {@code size} across {@link
    /// #nextLong()}, {@link #fillDocValues}, and the {@code fillPoints} variants. Defensive throws on
    /// overrun are still encouraged to catch misuse from external callers.
    /// </summary>
    protected LongValuesCursor(int size)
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
    /// Returns the next long value. Must not be called more than {@link #size()} times.
    /// </summary>
    public abstract long NextLong();
    /// <summary>
    /// Bulk-fill {@code length} values into {@code dst} starting at {@code offset}, advancing the
    /// cursor by {@code length}. Combined {@link #nextLong()} and {@code fill} calls must not consume
    /// more than {@link #size()} values; implementations must throw if they do.
    /// 
    /// <p>The default implementation calls {@link #nextLong()} in a loop. Override to provide a more
    /// efficient bulk fill (for example a {@link System#arraycopy} from a backing array).
    /// </summary>
    public virtual void FillDocValues(long[] dst, int offset, int length)
    {
        for (int i = 0; i < length; i++)
        {
            dst[offset + i] = NextLong();
        }
    }

    /// <summary>
    /// Bulk-encode {@code length} values as 8-byte big-endian sortable long points (sign-flipped so
    /// negatives sort before positives) into {@code dst} starting at byte {@code offset}, advancing
    /// the cursor by {@code length}. Combined consumption across {@link #nextLong()}, {@link
    /// #fillDocValues}, and the {@code fillPoints} variants must not exceed {@link #size()}.
    /// 
    /// <p>Values are read in doc-values orientation: callers using this for {@link
    /// org.apache.lucene.document.column.LongColumn.NumericKind#DOUBLE DOUBLE} columns are responsible
    /// for ensuring the cursor's longs are already {@link
    /// org.apache.lucene.util.NumericUtils#doubleToSortableLong sortable-long} encoded, which is the
    /// documented {@link LongColumn} contract.
    /// 
    /// <p>The default implementation calls {@link #nextLong()} per value. Override for a tight
    /// indexable loop over a backing array.
    /// </summary>
    public virtual void FillLongPoints(byte[] dst, int offset, int length)
    {
        for (int i = 0; i < length; i++)
        {
            NumericUtils.LongToSortableBytes(NextLong(), dst, offset + (i << 3));
        }
    }

    /// <summary>
    /// Bulk-encode {@code length} values as 4-byte big-endian sortable int points (sign-flipped so
    /// negatives sort before positives) into {@code dst} starting at byte {@code offset}, advancing
    /// the cursor by {@code length}. Each value is narrowed via {@code (int) nextLong()}. Combined
    /// consumption across {@link #nextLong()}, {@link #fillDocValues}, and the {@code fillPoints}
    /// variants must not exceed {@link #size()}.
    /// 
    /// <p>Values are read in doc-values orientation: callers using this for {@link
    /// org.apache.lucene.document.column.LongColumn.NumericKind#FLOAT FLOAT} columns are responsible
    /// for ensuring the cursor's longs are already {@link
    /// org.apache.lucene.util.NumericUtils#floatToSortableInt sortable-int} encoded (in the low 32
    /// bits), which is the documented {@link LongColumn} contract.
    /// 
    /// <p>The default implementation calls {@link #nextLong()} per value. Override for a tight
    /// indexable loop over a backing array.
    /// </summary>
    public virtual void FillIntPoints(byte[] dst, int offset, int length)
    {
        for (int i = 0; i < length; i++)
        {
            NumericUtils.IntToSortableBytes((int)(NextLong()), dst, offset + (i << 2));
        }
    }
}