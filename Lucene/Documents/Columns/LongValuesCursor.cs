using Lucene.Util;

namespace Lucene.Documents.Columns;

/// <summary>
/// <para>
/// A values cursor over a dense <see cref="LongColumn"/>. The cursor produces exactly <c>Size()</c>
/// values for consecutive batch-local doc-ids starting at 0, one per call to <c>NextLong()</c>.
/// </para>
/// <para>
/// Implementations must throw an exception if <c>NextLong()</c> is called more than <c>Size()</c> times.
/// </para>
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public abstract class LongValuesCursor
{
    private readonly int size;
    /// <summary>
    /// <para>
    /// Creates a cursor that will produce exactly <c>size</c> values, one per batch-local doc-id in
    /// <c>[0, size)</c>. <c>size</c> is fixed for the cursor's lifetime and must equal the dense
    /// column's <c>numDocs</c>.
    /// </para>
    /// <para>
    /// Lucene's internal indexing paths will not consume past <c>size</c> across <see cref="NextLong()"/>, <see cref="FillDocValues"/>, and the <c>fillPoints</c> variants. Defensive throws on
    /// overrun are still encouraged to catch misuse from external callers.
    /// </para>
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
    /// Returns the next long value. Must not be called more than <see cref="Size()"/> times.
    /// </summary>
    public abstract long NextLong();
    /// <summary>
    /// <para>
    /// Bulk-fill <c>length</c> values into <c>dst</c> starting at <c>offset</c>, advancing the
    /// cursor by <c>length</c>. Combined <see cref="NextLong()"/> and <c>fill</c> calls must not consume
    /// more than <see cref="Size()"/> values; implementations must throw if they do.
    /// </para>
    /// <para>
    /// The default implementation calls <see cref="NextLong()"/> in a loop. Override to provide a more
    /// efficient bulk fill (for example a <c>System.Arraycopy</c> from a backing array).
    /// </para>
    /// </summary>
    public virtual void FillDocValues(long[] dst, int offset, int length)
    {
        for (int i = 0; i < length; i++)
        {
            dst[offset + i] = NextLong();
        }
    }

    /// <summary>
    /// <para>
    /// Bulk-encode <c>length</c> values as 8-byte big-endian sortable long points (sign-flipped so
    /// negatives sort before positives) into <c>dst</c> starting at byte <c>offset</c>, advancing
    /// the cursor by <c>length</c>. Combined consumption across <see cref="NextLong()"/>, <see cref="FillDocValues"/>, and the <c>fillPoints</c> variants must not exceed <see cref="Size()"/>.
    /// </para>
    /// <para>
    /// Values are read in doc-values orientation: callers using this for DOUBLE columns are responsible
    /// for ensuring the cursor's longs are already sortable-long encoded, which is the
    /// documented <see cref="LongColumn"/> contract.
    /// </para>
    /// <para>
    /// The default implementation calls <see cref="NextLong()"/> per value. Override for a tight
    /// indexable loop over a backing array.
    /// </para>
    /// </summary>
    public virtual void FillLongPoints(byte[] dst, int offset, int length)
    {
        for (int i = 0; i < length; i++)
        {
            NumericUtils.LongToSortableBytes(NextLong(), dst, offset + (i << 3));
        }
    }

    /// <summary>
    /// <para>
    /// Bulk-encode <c>length</c> values as 4-byte big-endian sortable int points (sign-flipped so
    /// negatives sort before positives) into <c>dst</c> starting at byte <c>offset</c>, advancing
    /// the cursor by <c>length</c>. Each value is narrowed via <c>(int) nextLong()</c>. Combined
    /// consumption across <see cref="NextLong()"/>, <see cref="FillDocValues"/>, and the <c>fillPoints</c>
    /// variants must not exceed <see cref="Size()"/>.
    /// </para>
    /// <para>
    /// Values are read in doc-values orientation: callers using this for FLOAT columns are responsible
    /// for ensuring the cursor's longs are already sortable-int encoded (in the low 32
    /// bits), which is the documented <see cref="LongColumn"/> contract.
    /// </para>
    /// <para>
    /// The default implementation calls <see cref="NextLong()"/> per value. Override for a tight
    /// indexable loop over a backing array.
    /// </para>
    /// </summary>
    public virtual void FillIntPoints(byte[] dst, int offset, int length)
    {
        for (int i = 0; i < length; i++)
        {
            NumericUtils.IntToSortableBytes((int)NextLong(), dst, offset + (i << 2));
        }
    }
}
