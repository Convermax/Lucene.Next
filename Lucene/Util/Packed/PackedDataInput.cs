using Lucene.Store;
using System.Globalization;

namespace Lucene.Util.Packed;

/// <summary>
/// A <see cref="DataInput"/> wrapper to read unaligned, variable-length packed integers. This API is much
/// slower than the <see cref="PackedInts"/> fixed-length API but can be convenient to save space.
/// </summary>
/// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
/// <seealso cref="PackedDataOutput"/>
public sealed class PackedDataInput
{
    internal readonly DataInput @in;
    internal long current;
    internal int remainingBits;
    /// <summary>
    /// Create a new instance that wraps <c>in</c>.
    /// </summary>
    public PackedDataInput(DataInput @in)
    {
        this.@in = @in;
        SkipToNextByte();
    }

    /// <summary>
    /// Read the next long using exactly <c>bitsPerValue</c> bits.
    /// </summary>
    public long ReadLong(int bitsPerValue)
    {
        if (Asserts.Enabled && !(bitsPerValue > 0 && bitsPerValue <= 64))
            throw new InvalidOperationException(Convert.ToString(bitsPerValue, CultureInfo.InvariantCulture));
        long r = 0;
        while (bitsPerValue > 0)
        {
            if (remainingBits == 0)
            {
                current = @in.ReadByte() & 0xFF;
                remainingBits = 8;
            }

            int bits = Math.Min(bitsPerValue, remainingBits);
            r = (r << bits) | ((current >>> (remainingBits - bits)) & ((1L << bits) - 1));
            bitsPerValue -= bits;
            remainingBits -= bits;
        }

        return r;
    }

    /// <summary>
    /// If there are pending bits (at most 7), they will be ignored and the next value will be read
    /// starting at the next byte.
    /// </summary>
    public void SkipToNextByte()
    {
        remainingBits = 0;
    }
}
