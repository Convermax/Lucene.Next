using Lucene.Store;

namespace Lucene.Util.Packed;

/// <summary>
/// A <see cref="DataOutput"/> wrapper to write unaligned, variable-length packed integers.
/// </summary>
/// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
/// <seealso cref="PackedDataInput"/>
public sealed class PackedDataOutput
{
    internal readonly DataOutput @out;
    internal long current;
    internal int remainingBits;
    /// <summary>
    /// Create a new instance that wraps <c>out</c>.
    /// </summary>
    public PackedDataOutput(DataOutput @out)
    {
        this.@out = @out;
        current = 0;
        remainingBits = 8;
    }

    /// <summary>
    /// Write a value using exactly <c>bitsPerValue</c> bits.
    /// </summary>
    public void WriteLong(long value, int bitsPerValue)
    {
        if (Asserts.Enabled && !(bitsPerValue == 64 || (value >= 0 && value <= PackedInts.GetMaxValue(bitsPerValue))))
            throw new InvalidOperationException("bitsPerValue==64||(value>=0&&value<=PackedInts.MaxValue(bitsPerValue))");
        while (bitsPerValue > 0)
        {
            if (remainingBits == 0)
            {
                @out.WriteByte((byte)current);
                current = 0L;
                remainingBits = 8;
            }

            int bits = Math.Min(remainingBits, bitsPerValue);
            current = current | (((value >>> (bitsPerValue - bits)) & ((1L << bits) - 1)) << (remainingBits - bits));
            bitsPerValue -= bits;
            remainingBits -= bits;
        }
    }

    /// <summary>
    /// Flush pending bits to the underlying <see cref="DataOutput"/>.
    /// </summary>
    public void Flush()
    {
        if (remainingBits < 8)
        {
            @out.WriteByte((byte)current);
        }

        remainingBits = 8;
        current = 0L;
    }
}
