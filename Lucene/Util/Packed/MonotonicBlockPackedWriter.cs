using Lucene.Store;
using static Lucene.Util.Packed.MonotonicBlockPackedReader;

namespace Lucene.Util.Packed;

/// <summary>
/// <para>
/// A writer for large monotonically increasing sequences of positive longs.
/// </para>
/// <para>
/// The sequence is divided into fixed-size blocks and for each block, values are modeled after a
/// linear function f: x → A × x + B. The block encodes deltas from the expected values
/// computed from this function using as few bits as possible.
/// </para>
/// <para>
/// Format:
/// </para>
/// <list type="bullet">
/// <item><description>&lt;BLock&gt;^BlockCount</description></item>
/// <item><description>BlockCount: ⌈ ValueCount / BlockSize ⌉</description></item>
/// <item><description>Block: &lt;Header, (Ints)&gt;</description></item>
/// <item><description>Header: &lt;B, A, BitsPerValue&gt;</description></item>
/// <item><description>B: the B from f: x → A × x + B using a <see cref="Lucene.Util.BitUtil.ZigZagEncode(long)">zig-zag encoded</see> vLong</description></item>
/// <item><description>A: the A from f: x → A × x + B encoded using <c>float.FloatToIntBits(float)</c>
///       on 4 bytes</description></item>
/// <item><description>BitsPerValue: a variable-length int</description></item>
/// <item><description>Ints: if BitsPerValue is <c>0</c>, then there is nothing to read and all values
///       perfectly match the result of the function. Otherwise, these are the <see cref="PackedInts">packed</see> deltas from the expected value (computed from the function) using exactly
///       BitsPerValue bits per value.</description></item>
/// </list>
/// </summary>
/// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
/// <seealso cref="MonotonicBlockPackedReader"/>
public sealed class MonotonicBlockPackedWriter : AbstractBlockPackedWriter
{
    /// <summary>
    /// Sole constructor.
    /// </summary>
    /// <param name = "blockSize">the number of values of a single block, must be a power of 2</param>
    public MonotonicBlockPackedWriter(DataOutput @out, int blockSize) : base(@out, blockSize)
    {
    }

    public override void Add(long l)
    {
        if (Asserts.Enabled && !(l >= 0))
            throw new InvalidOperationException("l>=0");
        base.Add(l);
    }

    protected override void Flush()
    {
        if (Asserts.Enabled && !(off > 0))
            throw new InvalidOperationException("off>0");
        float avg = off == 1 ? 0F : (float)(values[off - 1] - values[0]) / (off - 1);
        long min = values[0];
        // adjust min so that all deltas will be positive
        for (int i = 1; i < off; ++i)
        {
            long actual = values[i];
            long expected = Expected(min, avg, i);
            if (expected > actual)
            {
                min -= (expected - actual);
            }
        }

        long maxDelta = 0;
        for (int i = 0; i < off; ++i)
        {
            values[i] = values[i] - Expected(min, avg, i);
            maxDelta = Math.Max(maxDelta, values[i]);
        }

        @out.WriteZLong(min);
        @out.WriteInt(FloatUtils.FloatToIntBits(avg));
        if (maxDelta == 0)
        {
            @out.WriteVInt(0);
        }
        else
        {
            int bitsRequired = PackedInts.BitsRequired(maxDelta);
            @out.WriteVInt(bitsRequired);
            WriteValues(bitsRequired);
        }

        off = 0;
    }
}
