using Lucene.Store;

namespace Lucene.Util.Packed;

/// <summary>
/// <para>
/// Retrieves an instance previously written by <see cref="DirectWriter"/>
/// </para>
/// <para>
/// Example usage:
/// </para>
/// <code>
///   int bitsPerValue = DirectWriter.bitsRequired(100);
///   IndexInput in = dir.openInput("packed", IOContext.DEFAULT);
///   LongValues values = DirectReader.getInstance(in.randomAccessSlice(start, end), bitsPerValue);
///   for (int i = 0; i &lt; numValues; i++) {
///     long value = values.get(i);
///   }
/// </code>
/// </summary>
/// <seealso cref="DirectWriter"/>
public class DirectReader
{
    internal static readonly int MERGE_BUFFER_SHIFT = 7;
    private static readonly int MERGE_BUFFER_SIZE = 1 << MERGE_BUFFER_SHIFT;
    private static readonly int MERGE_BUFFER_MASK = MERGE_BUFFER_SIZE - 1;
    /// <summary>
    /// Retrieves an instance from the specified slice written decoding <c>bitsPerValue</c> for each
    /// value
    /// </summary>
    public static LongValues GetInstance(IRandomAccessInput slice, int bitsPerValue)
    {
        return GetInstance(slice, bitsPerValue, 0);
    }

    /// <summary>
    /// Retrieves an instance from the specified <c>offset</c> of the given slice decoding <c>bitsPerValue</c> for each value
    /// </summary>
    public static LongValues GetInstance(IRandomAccessInput slice, int bitsPerValue, long offset)
    {
        switch (bitsPerValue)
        {
            case 1:
                return new DirectPackedReader1(slice, offset);
            case 2:
                return new DirectPackedReader2(slice, offset);
            case 4:
                return new DirectPackedReader4(slice, offset);
            case 8:
                return new DirectPackedReader8(slice, offset);
            case 12:
                return new DirectPackedReader12(slice, offset);
            case 16:
                return new DirectPackedReader16(slice, offset);
            case 20:
                return new DirectPackedReader20(slice, offset);
            case 24:
                return new DirectPackedReader24(slice, offset);
            case 28:
                return new DirectPackedReader28(slice, offset);
            case 32:
                return new DirectPackedReader32(slice, offset);
            case 40:
                return new DirectPackedReader40(slice, offset);
            case 48:
                return new DirectPackedReader48(slice, offset);
            case 56:
                return new DirectPackedReader56(slice, offset);
            case 64:
                return new DirectPackedReader64(slice, offset);
            default:
                throw new ArgumentException("unsupported bitsPerValue: " + bitsPerValue);
        }
    }

    /// <summary>
    /// Retrieves an instance that is specialized for merges and is typically faster at sequential
    /// access but slower at random access.
    /// </summary>
    public static LongValues GetMergeInstance(IRandomAccessInput slice, int bitsPerValue, long numValues)
    {
        return GetMergeInstance(slice, bitsPerValue, 0L, numValues);
    }

    /// <summary>
    /// Retrieves an instance that is specialized for merges and is typically faster at sequential
    /// access.
    /// </summary>
    public static LongValues GetMergeInstance(IRandomAccessInput slice, int bitsPerValue, long baseOffset, long numValues)
    {
        return new AnonymousLongValues(numValues, slice, bitsPerValue, baseOffset);
    }

    private sealed class AnonymousLongValues : LongValues
    {
        private readonly long[] buffer = new long[MERGE_BUFFER_SIZE];
        private long blockIndex = -1;
        public override long Get(long index)
        {
            if (Asserts.Enabled && !(index < numValues))
                throw new InvalidOperationException("index<numValues");
            long blockIndex = index >>> MERGE_BUFFER_SHIFT;
            if (this.blockIndex != blockIndex)
            {
                try
                {
                    FillBuffer(blockIndex << MERGE_BUFFER_SHIFT);
                }
                catch (IOException e)
                {
                    throw new IOException(nameof(IOException), e);
                }

                this.blockIndex = blockIndex;
            }

            return buffer[(int)(index & MERGE_BUFFER_MASK)];
        }

        private void FillBuffer(long index)
        {
            // NOTE: we're not allowed to read more than 3 bytes past the last value
            if (index >= numValues - MERGE_BUFFER_SIZE)
            {
                // 128 values left or less
                LongValues slowInstance = GetInstance(slice, bitsPerValue, baseOffset);
                int numValuesLastBlock = checked((int)(numValues - index));
                for (int i = 0; i < numValuesLastBlock; ++i)
                {
                    buffer[i] = slowInstance[index + i];
                }
            }
            else if ((bitsPerValue & 0x07) == 0)
            {
                // bitsPerValue is a multiple of 8: 8, 16, 24, 32, 30, 48, 56, 64
                int bytesPerValue = bitsPerValue / (sizeof(byte) * 8);
                long mask = bitsPerValue == 64 ? ~0L : (1L << bitsPerValue) - 1;
                long offset = baseOffset + (index * bitsPerValue) / 8;
                for (int i = 0; i < MERGE_BUFFER_SIZE; ++i)
                {
                    if (bitsPerValue > (sizeof(int) * 8))
                    {
                        buffer[i] = slice.ReadLong(offset) & mask;
                    }
                    else if (bitsPerValue > (sizeof(short) * 8))
                    {
                        buffer[i] = slice.ReadInt(offset) & mask;
                    }
                    else if (bitsPerValue > (sizeof(byte) * 8))
                    {
                        buffer[i] = (long)ShortUtils.ToUnsignedLong(slice.ReadShort(offset));
                    }
                    else
                    {
                        buffer[i] = (long)(ulong)slice.ReadByte(offset);
                    }

                    offset += bytesPerValue;
                }
            }
            else if (bitsPerValue < 8)
            {
                // bitsPerValue is 1, 2 or 4
                int valuesPerLong = (sizeof(long) * 8) / bitsPerValue;
                long mask = (1L << bitsPerValue) - 1;
                long offset = baseOffset + (index * bitsPerValue) / 8;
                int i = 0;
                for (int l = 0; l < 2 * bitsPerValue; ++l)
                {
                    long bits = slice.ReadLong(offset);
                    for (int j = 0; j < valuesPerLong; ++j)
                    {
                        buffer[i++] = (bits >>> (j * bitsPerValue)) & mask;
                    }

                    offset += sizeof(long);
                }
            }
            else
            {
                // bitsPerValue is 12, 20 or 28
                // Read values 2 by 2
                int numBytesFor2Values = bitsPerValue * 2 / (sizeof(byte) * 8);
                long mask = (1L << bitsPerValue) - 1;
                long offset = baseOffset + (index * bitsPerValue) / 8;
                for (int i = 0; i < MERGE_BUFFER_SIZE; i += 2)
                {
                    long l;
                    if (numBytesFor2Values > sizeof(int))
                    {
                        l = slice.ReadLong(offset);
                    }
                    else
                    {
                        l = slice.ReadInt(offset);
                    }

                    buffer[i] = l & mask;
                    buffer[i + 1] = (l >>> bitsPerValue) & mask;
                    offset += numBytesFor2Values;
                }
            }
        }

        private readonly long numValues;
        private readonly IRandomAccessInput slice;
        private readonly int bitsPerValue;
        private readonly long baseOffset;
        public AnonymousLongValues(long numValues, IRandomAccessInput slice, int bitsPerValue, long baseOffset)
        {
            this.numValues = numValues;
            this.slice = slice;
            this.bitsPerValue = bitsPerValue;
            this.baseOffset = baseOffset;
        }
    }

    internal sealed class DirectPackedReader1 : LongValues
    {
        internal readonly IRandomAccessInput @in;
        internal readonly long offset;
        internal DirectPackedReader1(IRandomAccessInput @in, long offset)
        {
            this.@in = @in;
            this.offset = offset;
        }

        public override long Get(long index)
        {
            try
            {
                int shift = (int)(index & 7);
                return (@in.ReadByte(offset + (index >>> 3)) >>> shift) & 0x1;
            }
            catch (IOException e)
            {
                throw new Exception(nameof(IOException), e);
            }
        }
    }

    internal sealed class DirectPackedReader2 : LongValues
    {
        internal readonly IRandomAccessInput @in;
        internal readonly long offset;
        internal DirectPackedReader2(IRandomAccessInput @in, long offset)
        {
            this.@in = @in;
            this.offset = offset;
        }

        public override long Get(long index)
        {
            try
            {
                int shift = ((int)(index & 3)) << 1;
                return (@in.ReadByte(offset + (index >>> 2)) >>> shift) & 0x3;
            }
            catch (IOException e)
            {
                throw new Exception(nameof(IOException), e);
            }
        }
    }

    internal sealed class DirectPackedReader4 : LongValues
    {
        internal readonly IRandomAccessInput @in;
        internal readonly long offset;
        internal DirectPackedReader4(IRandomAccessInput @in, long offset)
        {
            this.@in = @in;
            this.offset = offset;
        }

        public override long Get(long index)
        {
            try
            {
                int shift = (int)(index & 1) << 2;
                return (@in.ReadByte(offset + (index >>> 1)) >>> shift) & 0xF;
            }
            catch (IOException e)
            {
                throw new Exception(nameof(IOException), e);
            }
        }
    }

    internal sealed class DirectPackedReader8 : LongValues
    {
        internal readonly IRandomAccessInput @in;
        internal readonly long offset;
        internal DirectPackedReader8(IRandomAccessInput @in, long offset)
        {
            this.@in = @in;
            this.offset = offset;
        }

        public override long Get(long index)
        {
            try
            {
                return @in.ReadByte(offset + index) & 0xFF;
            }
            catch (IOException e)
            {
                throw new Exception(nameof(IOException), e);
            }
        }
    }

    internal sealed class DirectPackedReader12 : LongValues
    {
        internal readonly IRandomAccessInput @in;
        internal readonly long offset;
        internal DirectPackedReader12(IRandomAccessInput @in, long offset)
        {
            this.@in = @in;
            this.offset = offset;
        }

        public override long Get(long index)
        {
            try
            {
                long offset = (index * 12) >>> 3;
                int shift = (int)(index & 1) << 2;
                return (@in.ReadShort(this.offset + offset) >>> shift) & 0xFFF;
            }
            catch (IOException e)
            {
                throw new Exception(nameof(IOException), e);
            }
        }
    }

    internal sealed class DirectPackedReader16 : LongValues
    {
        internal readonly IRandomAccessInput @in;
        internal readonly long offset;
        internal DirectPackedReader16(IRandomAccessInput @in, long offset)
        {
            this.@in = @in;
            this.offset = offset;
        }

        public override long Get(long index)
        {
            try
            {
                return @in.ReadShort(offset + (index << 1)) & 0xFFFF;
            }
            catch (IOException e)
            {
                throw new Exception(nameof(IOException), e);
            }
        }
    }

    internal sealed class DirectPackedReader20 : LongValues
    {
        internal readonly IRandomAccessInput @in;
        internal readonly long offset;
        internal DirectPackedReader20(IRandomAccessInput @in, long offset)
        {
            this.@in = @in;
            this.offset = offset;
        }

        public override long Get(long index)
        {
            try
            {
                long offset = (index * 20) >>> 3;
                int shift = (int)(index & 1) << 2;
                return (@in.ReadInt(this.offset + offset) >>> shift) & 0xFFFFF;
            }
            catch (IOException e)
            {
                throw new Exception(nameof(IOException), e);
            }
        }
    }

    internal sealed class DirectPackedReader24 : LongValues
    {
        internal readonly IRandomAccessInput @in;
        internal readonly long offset;
        internal DirectPackedReader24(IRandomAccessInput @in, long offset)
        {
            this.@in = @in;
            this.offset = offset;
        }

        public override long Get(long index)
        {
            try
            {
                return @in.ReadInt(this.offset + index * 3) & 0xFFFFFF;
            }
            catch (IOException e)
            {
                throw new Exception(nameof(IOException), e);
            }
        }
    }

    internal sealed class DirectPackedReader28 : LongValues
    {
        internal readonly IRandomAccessInput @in;
        internal readonly long offset;
        internal DirectPackedReader28(IRandomAccessInput @in, long offset)
        {
            this.@in = @in;
            this.offset = offset;
        }

        public override long Get(long index)
        {
            try
            {
                long offset = (index * 28) >>> 3;
                int shift = (int)(index & 1) << 2;
                return (@in.ReadInt(this.offset + offset) >>> shift) & 0xFFFFFFF;
            }
            catch (IOException e)
            {
                throw new Exception(nameof(IOException), e);
            }
        }
    }

    internal sealed class DirectPackedReader32 : LongValues
    {
        internal readonly IRandomAccessInput @in;
        internal readonly long offset;
        internal DirectPackedReader32(IRandomAccessInput @in, long offset)
        {
            this.@in = @in;
            this.offset = offset;
        }

        public override long Get(long index)
        {
            try
            {
                return @in.ReadInt(this.offset + (index << 2)) & 0xFFFFFFFFL;
            }
            catch (IOException e)
            {
                throw new Exception(nameof(IOException), e);
            }
        }
    }

    internal sealed class DirectPackedReader40 : LongValues
    {
        internal readonly IRandomAccessInput @in;
        internal readonly long offset;
        internal DirectPackedReader40(IRandomAccessInput @in, long offset)
        {
            this.@in = @in;
            this.offset = offset;
        }

        public override long Get(long index)
        {
            try
            {
                return @in.ReadLong(this.offset + index * 5) & 0xFFFFFFFFFFL;
            }
            catch (IOException e)
            {
                throw new Exception(nameof(IOException), e);
            }
        }
    }

    internal sealed class DirectPackedReader48 : LongValues
    {
        internal readonly IRandomAccessInput @in;
        internal readonly long offset;
        internal DirectPackedReader48(IRandomAccessInput @in, long offset)
        {
            this.@in = @in;
            this.offset = offset;
        }

        public override long Get(long index)
        {
            try
            {
                return @in.ReadLong(this.offset + index * 6) & 0xFFFFFFFFFFFFL;
            }
            catch (IOException e)
            {
                throw new Exception(nameof(IOException), e);
            }
        }
    }

    internal sealed class DirectPackedReader56 : LongValues
    {
        internal readonly IRandomAccessInput @in;
        internal readonly long offset;
        internal DirectPackedReader56(IRandomAccessInput @in, long offset)
        {
            this.@in = @in;
            this.offset = offset;
        }

        public override long Get(long index)
        {
            try
            {
                return @in.ReadLong(this.offset + index * 7) & 0xFFFFFFFFFFFFFFL;
            }
            catch (IOException e)
            {
                throw new Exception(nameof(IOException), e);
            }
        }
    }

    internal sealed class DirectPackedReader64 : LongValues
    {
        internal readonly IRandomAccessInput @in;
        internal readonly long offset;
        internal DirectPackedReader64(IRandomAccessInput @in, long offset)
        {
            this.@in = @in;
            this.offset = offset;
        }

        public override long Get(long index)
        {
            try
            {
                return @in.ReadLong(offset + (index << 3));
            }
            catch (IOException e)
            {
                throw new Exception(nameof(IOException), e);
            }
        }
    }
}
