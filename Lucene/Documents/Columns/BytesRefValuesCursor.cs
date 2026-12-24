using Lucene.Util;

namespace Lucene.Documents.Columns;

/// <summary>
/// <para>
/// A values cursor over a dense <see cref="BinaryColumn"/>. The cursor produces exactly <c>Size()</c>
/// values for consecutive batch-local doc-ids starting at 0, one per call to <c>NextValue()</c>.
/// </para>
/// <para>
/// Implementations must throw an exception if <c>NextValue()</c> is called more than <c>Size()</c> times. The returned <see cref="BytesRef"/> is valid only until the next call to <c>NextValue()</c>.
/// </para>
/// <para>
/// Combined consumption across <c>NextValue()</c> and <c>FillPackedPoints</c> must not exceed
/// <c>Size()</c>.
/// </para>
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public abstract class BytesRefValuesCursor
{
    private readonly int size;
    /// <summary>
    /// <para>
    /// Creates a cursor that will produce exactly <c>size</c> values, one per batch-local doc-id in
    /// <c>[0, size)</c>. <c>size</c> is fixed for the cursor's lifetime and must equal the dense
    /// column's <c>numDocs</c>.
    /// </para>
    /// <para>
    /// Lucene's internal indexing paths will not consume past <c>size</c> across <see cref="NextValue()"/> and <see cref="FillPackedPoints"/>. Defensive throws on overrun are still encouraged
    /// to catch misuse from external callers.
    /// </para>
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
    /// Returns the next <see cref="BytesRef"/> value. Must not be called more than <see cref="Size()"/> times.
    /// </summary>
    public abstract BytesRef NextValue();
    /// <summary>
    /// <para>
    /// Bulk-fill <c>length</c> fixed-width packed point records into <c>dst</c> starting at byte
    /// <c>offset</c>, advancing the cursor by <c>length</c>. Each value must be exactly <c>width</c> bytes and is passed through unchanged (no sortable encoding). Combined consumption
    /// across <see cref="NextValue()"/> and this method must not exceed <see cref="Size()"/>.
    /// </para>
    /// <para>
    /// The default implementation calls <see cref="NextValue()"/> per value and validates each length.
    /// Override when the backing data is optimizable (e.g. a contiguous packed array); such overrides
    /// take responsibility for the width contract.
    /// </para>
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
