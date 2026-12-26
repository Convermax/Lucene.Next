using Lucene.Store;
using Lucene.Internal.Vectorization;
using Lucene.Util.Packed;

namespace Lucene.Codecs.Lucene104;

/// <summary>
/// Utility class to encode sequences of 256 small positive integers.
/// </summary>
internal sealed class PForUtil
{
    private static readonly int MaxExceptions = 7;
    internal static bool AllEqual(int[] l)
    {
        for (int i = 1; i < ForUtil.BlockSize; ++i)
        {
            if (l[i] != l[0])
            {
                return false;
            }
        }

        return true;
    }

    static PForUtil()
    {
        if (Asserts.Enabled && !(ForUtil.BlockSize <= 256))
            throw new InvalidOperationException("blocksize must fit in one byte. got " + ForUtil.BlockSize);
    }

    private readonly ForUtil forUtil;
    internal PForUtil(ForUtil forUtil)
    {
        this.forUtil = forUtil;
    }

    /// <summary>
    /// Encode 256 integers from <c>ints</c> into <c>out</c>.
    /// </summary>
    internal void Encode(int[] ints, DataOutput @out)
    {
        // histogram of bit widths
        int[] histogram = new int[32];
        int maxBitsRequired = 0;
        for (int i = 0; i < ForUtil.BlockSize; ++i)
        {
            int v = ints[i];
            int bits = PackedInts.BitsRequired(v);
            histogram[bits]++;
            maxBitsRequired = Math.Max(maxBitsRequired, bits);
        }

        // We store patch on a byte, so we can't decrease bits by more than 8
        int minBits = Math.Max(0, maxBitsRequired - 8);
        int cumulativeExceptions = 0;
        int patchedBitsRequired = maxBitsRequired;
        int numExceptions = 0;
        for (int b = maxBitsRequired; b >= minBits; --b)
        {
            if (cumulativeExceptions > MaxExceptions)
            {
                break;
            }

            patchedBitsRequired = b;
            numExceptions = cumulativeExceptions;
            cumulativeExceptions += histogram[b];
        }

        int maxUnpatchedValue = (1 << patchedBitsRequired) - 1;
        byte[] exceptions = new byte[numExceptions * 2];
        if (numExceptions > 0)
        {
            int exceptionCount = 0;
            for (int i = 0; i < ForUtil.BlockSize; ++i)
            {
                if (ints[i] > maxUnpatchedValue)
                {
                    exceptions[exceptionCount * 2] = (byte)i;
                    exceptions[exceptionCount * 2 + 1] = (byte)(ints[i] >>> patchedBitsRequired);
                    ints[i] &= maxUnpatchedValue;
                    exceptionCount++;
                }
            }

            if (Asserts.Enabled && !(exceptionCount == numExceptions))
                throw new InvalidOperationException(exceptionCount + " " + numExceptions);
        }

        if (AllEqual(ints) && maxBitsRequired <= 8)
        {
            for (int i = 0; i < numExceptions; ++i)
            {
                exceptions[2 * i + 1] = (byte)((uint)exceptions[2 * i + 1] << patchedBitsRequired);
            }

            @out.WriteByte((byte)(numExceptions << 5));
            @out.WriteVInt(ints[0]);
        }
        else
        {
            int token = (numExceptions << 5) | patchedBitsRequired;
            @out.WriteByte((byte)token);
            forUtil.Encode(ints, patchedBitsRequired, @out);
        }

        @out.WriteBytes(exceptions, exceptions.Length);
    }

    /// <summary>
    /// Decode 256 integers into <c>ints</c>.
    /// </summary>
    internal void Decode(PostingDecodingUtil pdu, int[] ints)
    {
        if (pdu.In is MemorySegmentIndexInput.SingleSegmentImpl { curSegment: { } segment } mapped)
        {
            using MemorySegment.Access memory = segment.Open();
            var bytes = new MappedPostings(memory, mapped.curPosition);
            Decode(ref bytes, ints);
            mapped.curPosition = bytes.Position;
        }
        else
        {
            var bytes = new StreamedPostings(pdu);
            Decode(ref bytes, ints);
        }
    }

    private void Decode<T>(ref T @in, int[] ints)
        where T : IPostingsBytes, allows ref struct
    {
        int token = @in.ReadByte();
        int bitsPerValue = token & 0x1f;
        if (bitsPerValue == 0)
        {
            Arrays.Fill(ints, 0, ForUtil.BlockSize, @in.ReadVInt());
        }
        else
        {
            forUtil.Decode(bitsPerValue, ref @in, ints);
        }

        int numExceptions = token >>> 5;
        for (int i = 0; i < numExceptions; ++i)
        {
            ints[(uint)@in.ReadByte()] |= unchecked((int)(uint)@in.ReadByte() << bitsPerValue);
        }
    }

    /// <summary>
    /// Skip 256 integers.
    /// </summary>
    internal static void Skip(DataInput @in)
    {
        int token = (int)(uint)@in.ReadByte();
        int bitsPerValue = token & 0x1f;
        int numExceptions = token >>> 5;
        if (bitsPerValue == 0)
        {
            @in.ReadVLong();
            @in.SkipBytes(numExceptions << 1);
        }
        else
        {
            @in.SkipBytes(ForUtil.NumBytes(bitsPerValue) + (numExceptions << 1));
        }
    }

    internal static void Skip<T>(ref T @in)
        where T : IPostingsBytes, allows ref struct
    {
        int token = @in.ReadByte();
        int bitsPerValue = token & 0x1f;
        if (bitsPerValue == 0)
        {
            @in.ReadVLong();
        }

        @in.Position += ForUtil.NumBytes(bitsPerValue) + (token >>> 5 << 1);
    }
}
