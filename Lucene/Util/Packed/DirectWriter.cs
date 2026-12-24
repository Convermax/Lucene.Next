using System.Globalization;
using Lucene.Store;

namespace Lucene.Util.Packed;

/// <summary>
/// <para>
/// Class for writing packed integers to be directly read from Directory. Integers can be read
/// on-the-fly via <see cref="DirectReader"/>.
/// </para>
/// <para>
/// Unlike PackedInts, it optimizes for read i/o operations and supports &gt; 2B values. Example
/// usage:
/// </para>
/// <code>
///   int bitsPerValue = DirectWriter.bitsRequired(100); // values up to and including 100
///   IndexOutput output = dir.createOutput("packed", IOContext.DEFAULT);
///   DirectWriter writer = DirectWriter.getInstance(output, numberOfValues, bitsPerValue);
///   for (int i = 0; i &lt; numberOfValues; i++) {
///     writer.add(value);
///   }
///   writer.finish();
///   output.close();
/// </code>
/// </summary>
/// <seealso cref="DirectReader"/>
public sealed class DirectWriter
{
    internal readonly int bitsPerValue;
    internal readonly long numValues;
    internal readonly DataOutput output;
    internal long count;
    internal bool finished;
    // for now, just use the existing writer under the hood
    internal int off;
    internal readonly byte[] nextBlocks;
    internal readonly long[] nextValues;
    internal DirectWriter(DataOutput output, long numValues, int bitsPerValue)
    {
        this.output = output;
        this.numValues = numValues;
        this.bitsPerValue = bitsPerValue;
        int memoryBudgetInBits = ((sizeof(byte) * 8) * PackedInts.DEFAULT_BUFFER_SIZE);
        // For every value we need 64 bits for the value and bitsPerValue for the encoded value
        int bufferSize = memoryBudgetInBits / ((sizeof(long) * 8) + bitsPerValue);
        if (Asserts.Enabled && !(bufferSize > 0))
            throw new InvalidOperationException("bufferSize>0");
        // Round to the next multiple of 64
        bufferSize = checked((int)(bufferSize + 63)) & unchecked((int)0xFFFFFFC0);
        nextValues = new long[bufferSize];
        // add 7 bytes in the end so that any value could be written as a long
        nextBlocks = new byte[bufferSize * bitsPerValue / (sizeof(byte) * 8) + sizeof(long) - 1];
    }

    /// <summary>
    /// Adds a value to this writer
    /// </summary>
    public void Add(long l)
    {
        if (Asserts.Enabled && !(bitsPerValue == 64 || (l >= 0 && l <= PackedInts.MaxValue(bitsPerValue))))
            throw new InvalidOperationException(Convert.ToString(bitsPerValue, CultureInfo.InvariantCulture));
        if (Asserts.Enabled && !(!finished))
            throw new InvalidOperationException("!finished");
        if (count >= numValues)
        {
            throw new EndOfStreamException("Writing past end of stream");
        }

        nextValues[off++] = l;
        if (off == nextValues.Length)
        {
            Flush();
        }

        count++;
    }

    private void Flush()
    {
        if (off == 0)
        {
            return;
        }

        // Avoid writing bits from values that are outside of the range we need to encode
        Arrays.Fill(nextValues, off, nextValues.Length, 0L);
        Encode(nextValues, off, nextBlocks, bitsPerValue);
        int blockCount = (int)PackedInts.Format.PACKED.ByteCount(PackedInts.VERSION_CURRENT, off, bitsPerValue);
        output.WriteBytes(nextBlocks, blockCount);
        off = 0;
    }

    private static void Encode(long[] nextValues, int upTo, byte[] nextBlocks, int bitsPerValue)
    {
        if ((bitsPerValue & 7) == 0)
        {
            // bitsPerValue is a multiple of 8: 8, 16, 24, 32, 30, 48, 56, 64
            int bytesPerValue = bitsPerValue / (sizeof(byte) * 8);
            for (int i = 0, o = 0; i < upTo; ++i, o += bytesPerValue)
            {
                long l = nextValues[i];
                if (bitsPerValue > (sizeof(int) * 8))
                {
                    BitUtil.VH_LE_LONG.Set(nextBlocks, o, l);
                }
                else if (bitsPerValue > (sizeof(short) * 8))
                {
                    BitUtil.VH_LE_INT.Set(nextBlocks, o, (int)l);
                }
                else if (bitsPerValue > (sizeof(byte) * 8))
                {
                    BitUtil.VH_LE_SHORT.Set(nextBlocks, o, (short)l);
                }
                else
                {
                    nextBlocks[o] = (byte)l;
                }
            }
        }
        else if (bitsPerValue < 8)
        {
            // bitsPerValue is 1, 2 or 4
            int valuesPerLong = (sizeof(long) * 8) / bitsPerValue;
            for (int i = 0, o = 0; i < upTo; i += valuesPerLong, o += sizeof(long))
            {
                long v = 0;
                for (int j = 0; j < valuesPerLong; ++j)
                {
                    v |= nextValues[i + j] << (bitsPerValue * j);
                }

                BitUtil.VH_LE_LONG.Set(nextBlocks, o, v);
            }
        }
        else
        {
            // bitsPerValue is 12, 20 or 28
            // Write values 2 by 2
            int numBytesFor2Values = bitsPerValue * 2 / (sizeof(byte) * 8);
            for (int i = 0, o = 0; i < upTo; i += 2, o += numBytesFor2Values)
            {
                long l1 = nextValues[i];
                long l2 = nextValues[i + 1];
                long merged = l1 | (l2 << bitsPerValue);
                if (bitsPerValue <= (sizeof(int) * 8) / 2)
                {
                    BitUtil.VH_LE_INT.Set(nextBlocks, o, (int)merged);
                }
                else
                {
                    BitUtil.VH_LE_LONG.Set(nextBlocks, o, merged);
                }
            }
        }
    }

    /// <summary>
    /// finishes writing
    /// </summary>
    public void Finish()
    {
        if (count != numValues)
        {
            throw new InvalidOperationException("Wrong number of values added, expected: " + numValues + ", got: " + count);
        }

        if (Asserts.Enabled && !(!finished))
            throw new InvalidOperationException("!finished");
        Flush();
        // add padding bytes for fast io
        int paddingBytesNeeded = PaddingBytesNeeded(bitsPerValue);
        for (int i = 0; i < paddingBytesNeeded; i++)
        {
            output.WriteByte((byte)0);
        }

        finished = true;
    }

    private static int PaddingBytesNeeded(int bitsPerValue)
    {
        // for every number of bits per value, we want to be able to read the entire value in a single
        // read e.g. for 20 bits per value, we want to be able to read values using ints so we need
        // 32 - 20 = 12 bits of padding
        int paddingBitsNeeded;
        if (bitsPerValue > (sizeof(int) * 8))
        {
            paddingBitsNeeded = (sizeof(long) * 8) - bitsPerValue;
        }
        else if (bitsPerValue > (sizeof(short) * 8))
        {
            paddingBitsNeeded = (sizeof(int) * 8) - bitsPerValue;
        }
        else if (bitsPerValue > (sizeof(byte) * 8))
        {
            paddingBitsNeeded = (sizeof(short) * 8) - bitsPerValue;
        }
        else
        {
            paddingBitsNeeded = 0;
        }

        if (Asserts.Enabled && !(paddingBitsNeeded >= 0))
            throw new InvalidOperationException("paddingBitsNeeded>=0");
        int paddingBytesNeeded = (paddingBitsNeeded + (sizeof(byte) * 8) - 1) / (sizeof(byte) * 8);
        if (Asserts.Enabled && !(paddingBytesNeeded <= 3))
            throw new InvalidOperationException("paddingBytesNeeded<=3");
        return paddingBytesNeeded;
    }

    /// <summary>
    /// Returns an instance suitable for encoding <c>numValues</c> using <c>bitsPerValue</c>
    /// </summary>
    public static DirectWriter GetInstance(DataOutput output, long numValues, int bitsPerValue)
    {
        CheckBitsPerValue(bitsPerValue);
        return new DirectWriter(output, numValues, bitsPerValue);
    }

    private static void CheckBitsPerValue(int bitsPerValue)
    {
        if (Arrays.BinarySearch(SUPPORTED_BITS_PER_VALUE, bitsPerValue) < 0)
        {
            throw new ArgumentException("Unsupported bitsPerValue " + bitsPerValue + ". Did you use bitsRequired?");
        }
    }

    /// <summary>
    /// Round a number of bits per value to the next amount of bits per value that is supported by this
    /// writer.
    /// </summary>
    /// <param name = "bitsRequired">the amount of bits required</param>
    /// <returns>the next number of bits per value that is gte the provided value and supported by this
    ///     writer</returns>
    private static int RoundBits(int bitsRequired)
    {
        int index = Arrays.BinarySearch(SUPPORTED_BITS_PER_VALUE, bitsRequired);
        if (index < 0)
        {
            return SUPPORTED_BITS_PER_VALUE[-index - 1];
        }
        else
        {
            return bitsRequired;
        }
    }

    /// <summary>
    /// Returns how many bits are required to hold values up to and including maxValue
    /// </summary>
    /// <param name="maxValue">the maximum value that should be representable.</param>
    /// <returns>the amount of bits needed to represent values from 0 to maxValue.</returns>
    /// <seealso cref="PackedInts.BitsRequired(long)"/>
    public static int BitsRequired(long maxValue)
    {
        return RoundBits(PackedInts.BitsRequired(maxValue));
    }

    /// <summary>
    /// Returns how many bits are required to hold values up to and including maxValue, interpreted as
    /// an unsigned value.
    /// </summary>
    /// <param name="maxValue">the maximum value that should be representable.</param>
    /// <returns>the amount of bits needed to represent values from 0 to maxValue.</returns>
    /// <seealso cref="PackedInts.UnsignedBitsRequired(long)"/>
    public static int UnsignedBitsRequired(long maxValue)
    {
        return RoundBits(PackedInts.UnsignedBitsRequired(maxValue));
    }

    internal static readonly int[] SUPPORTED_BITS_PER_VALUE = new int[]
    {
        1,
        2,
        4,
        8,
        12,
        16,
        20,
        24,
        28,
        32,
        40,
        48,
        56,
        64
    };
    /// <summary>
    /// Returns how many bytes are written for encoding <c>numValues</c> using <c>bitsPerValue</c>.
    /// </summary>
    /// <param name="numValues">total number of values</param>
    /// <param name="bitsPerValue">the number of bits required per value</param>
    /// <returns>The amount of bytes written</returns>
    public static long BytesRequired(long numValues, int bitsPerValue)
    {
        CheckBitsPerValue(bitsPerValue);
        long bytes = (numValues * bitsPerValue + (sizeof(byte) * 8) - 1) / 8;
        return bytes + PaddingBytesNeeded(bitsPerValue);
    }
}
