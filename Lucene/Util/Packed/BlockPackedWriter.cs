using J2N;
using static Lucene.Util.BitUtil;

namespace Lucene.Util.Packed;

public sealed class BlockPackedWriter : AbstractBlockPackedWriter
{
    /// <summary>
    /// Sole constructor.
    /// </summary>
    /// <param name = "blockSize">the number of values of a single block, must be a power of 2</param>
    public BlockPackedWriter(Lucene.Store.DataOutput @out, int blockSize) : base(@out, blockSize)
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
        @out.WriteByte((byte)(token));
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
