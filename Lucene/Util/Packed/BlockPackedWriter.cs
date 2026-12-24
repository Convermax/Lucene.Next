using Lucene.Store;
using static Lucene.Util.BitUtil;

namespace Lucene.Util.Packed;

/// <summary>
/// <para>
/// A writer for large sequences of longs.
/// </para>
/// <para>
/// The sequence is divided into fixed-size blocks and for each block, the difference between each
/// value and the minimum value of the block is encoded using as few bits as possible. Memory usage
/// of this class is proportional to the block size. Each block has an overhead between 1 and 10
/// bytes to store the minimum value and the number of bits per value of the block.
/// </para>
/// <para>
/// Format:
/// </para>
/// <list type="bullet">
/// <item><description>&lt;BLock&gt;^BlockCount</description></item>
/// <item><description>BlockCount: ⌈ ValueCount / BlockSize ⌉</description></item>
/// <item><description>Block: &lt;Header, (Ints)&gt;</description></item>
/// <item><description>Header: &lt;Token, (MinValue)&gt;</description></item>
/// <item><description>Token: a byte, first 7 bits are the number of bits per
///       value (<c>bitsPerValue</c>). If the 8th bit is 1, then MinValue (see next) is <c>0</c>, otherwise MinValue and needs to be decoded</description></item>
/// <item><description>MinValue: a <see href="https://developers.google.com/protocol-buffers/docs/encoding#types">zigzag-encoded</see>
///       variable-length long whose value should be added to
///       every int from the block to restore the original values</description></item>
/// <item><description>Ints: If the number of bits per value is <c>0</c>, then there is nothing to decode
///       and all ints are equal to MinValue. Otherwise: BlockSize <see cref="PackedInts">packed ints</see>
///       encoded on exactly <c>bitsPerValue</c> bits per value. They are the subtraction of
///       the original values and MinValue</description></item>
/// </list>
/// </summary>
/// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
/// <seealso cref="BlockPackedReaderIterator"/>
public sealed class BlockPackedWriter : AbstractBlockPackedWriter
{
    /// <summary>
    /// Sole constructor.
    /// </summary>
    /// <param name = "blockSize">the number of values of a single block, must be a power of 2</param>
    public BlockPackedWriter(DataOutput @out, int blockSize) : base(@out, blockSize)
    {
    }

    protected override void Flush()
    {
        if (Asserts.Enabled && !(off > 0))
            throw new InvalidOperationException("off>0");
        long min = long.MaxValue, max = long.MinValue;
        for (int i = 0; i < off; ++i)
        {
            min = Math.Min(values[i], min);
            max = Math.Max(values[i], max);
        }

        long delta = max - min;
        int bitsRequired = delta == 0 ? 0 : PackedInts.UnsignedBitsRequired(delta);
        if (bitsRequired == 64)
        {
            // no need to delta-encode
            min = 0L;
        }
        else if (min > 0L)
        {
            // make min as small as possible so that writeVLong requires fewer bytes
            min = Math.Max(0L, max - PackedInts.MaxValue(bitsRequired));
        }

        int token = (bitsRequired << BPV_SHIFT) | (min == 0 ? MIN_VALUE_EQUALS_0 : 0);
        @out.WriteByte((byte)token);
        if (min != 0)
        {
            WriteVLong(@out, ZigZagEncode(min) - 1);
        }

        if (bitsRequired > 0)
        {
            if (min != 0)
            {
                for (int i = 0; i < off; ++i)
                {
                    values[i] -= min;
                }
            }

            WriteValues(bitsRequired);
        }

        off = 0;
    }
}
