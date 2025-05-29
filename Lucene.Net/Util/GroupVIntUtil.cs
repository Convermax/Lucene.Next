using Org.Apache.Lucene.Store;
using J2N;
using J2N.IO;
using J2N.Collections;
using J2N.Numerics;
using J2N.Text;
using J2N.Threading.Atomic;
using J2N.Threading;
using System;
using System.Collections.Generic;
using System.Numerics;
using System.Net;
using System.Collections.ObjectModel;
using System.Collections.Concurrent;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Diagnostics;
using Xunit;
using Xunit.Abstractions;

namespace Org.Apache.Lucene.Util;
public sealed class GroupVIntUtil
{
    // the maximum length of a single group-varint is 4 integers + 1 byte flag.
    public static readonly int MAX_LENGTH_PER_GROUP = 17;
    // we use long array instead of int array to make negative integer to be read as positive long.
    private static readonly long[] MASKS = new long[]
    {
        0xFFL,
        0xFFFFL,
        0xFFFFFFL,
        0xFFFFFFFFL
    };
    /// <summary>
    /// Read all the group varints, including the tail vints. we need a long[] because this is what
    /// postings are using, all longs are actually required to be integers.
    /// </summary>
    /// <param name = "dst">the array to read ints into.</param>
    /// <param name = "limit">the number of int values to read.</param>
    /// <remarks>@lucene.experimental</remarks>
    public static void ReadGroupVInts(Org.Apache.Lucene.Store.DataInput @in, long[] dst, int limit)
    {
        int i;
        for (i = 0; i <= limit - 4; i += 4)
        {
            @in.ReadGroupVInt(dst, i);
        }

        for (; i < limit; ++i)
        {
            dst[i] = @in.ReadVInt() & 0xFFFFFFFFL;
        }
    }

    /// <summary>
    /// Default implementation of read single group, for optimal performance, you should use {@link
    /// GroupVIntUtil#readGroupVInts(DataInput, long[], int)} instead.
    /// </summary>
    /// <param name = "in">the input to use to read data.</param>
    /// <param name = "dst">the array to read ints into.</param>
    /// <param name = "offset">the offset in the array to start storing ints.</param>
    public static void ReadGroupVInt(Org.Apache.Lucene.Store.DataInput @in, long[] dst, int offset)
    {
        int flag = @in.ReadByte() & 0xFF;
        int n1Minus1 = flag >> 6;
        int n2Minus1 = (flag >> 4) & 0x03;
        int n3Minus1 = (flag >> 2) & 0x03;
        int n4Minus1 = flag & 0x03;
        dst[offset] = ReadLongInGroup(@in, n1Minus1);
        dst[offset + 1] = ReadLongInGroup(@in, n2Minus1);
        dst[offset + 2] = ReadLongInGroup(@in, n3Minus1);
        dst[offset + 3] = ReadLongInGroup(@in, n4Minus1);
    }

    private static long ReadLongInGroup(Org.Apache.Lucene.Store.DataInput @in, int numBytesMinus1)
    {
        switch (numBytesMinus1)
        {
            case 0:
                return @in.ReadByte() & 0xFFL;
            case 1:
                return @in.ReadShort() & 0xFFFFL;
            case 2:
                return (@in.ReadShort() & 0xFFFFL) | ((@in.ReadByte() & 0xFFL) << 16);
            default:
                return @in.ReadInt() & 0xFFFFFFFFL;
                break;
        }
    }

    /// <summary>
    /// Provides an abstraction for read int values, so that decoding logic can be reused in different
    /// DataInput.
    /// </summary>
    public interface IntReader
    {
        int Read(long v);
    }

    /// <summary>
    /// Faster implementation of read single group, It read values from the buffer that would not cross
    /// boundaries.
    /// </summary>
    /// <param name = "in">the input to use to read data.</param>
    /// <param name = "remaining">the number of remaining bytes allowed to read for current block/segment.</param>
    /// <param name = "reader">the supplier of read int.</param>
    /// <param name = "pos">the start pos to read from the reader.</param>
    /// <param name = "dst">the array to read ints into.</param>
    /// <param name = "offset">the offset in the array to start storing ints.</param>
    /// <returns>the number of bytes read excluding the flag. this indicates the number of positions
    ///     should to be increased for caller, it is 0 or positive number and less than {@link
    ///     #MAX_LENGTH_PER_GROUP}</returns>
    public static int ReadGroupVInt(Org.Apache.Lucene.Store.DataInput @in, long remaining, IntReader reader, long pos, long[] dst, int offset)
    {
        if (remaining < MAX_LENGTH_PER_GROUP)
        {
            ReadGroupVInt(@in, dst, offset);
            return 0;
        }

        int flag = @in.ReadByte() & 0xFF;
        // exclude the flag bytes, the position has updated via readByte().
        long posStart = ++pos;
        int n1Minus1 = flag >> 6;
        int n2Minus1 = (flag >> 4) & 0x03;
        int n3Minus1 = (flag >> 2) & 0x03;
        int n4Minus1 = flag & 0x03;
        // This code path has fewer conditionals and tends to be significantly faster in benchmarks
        dst[offset] = reader.Read(pos) & MASKS[n1Minus1];
        pos += 1 + n1Minus1;
        dst[offset + 1] = reader.Read(pos) & MASKS[n2Minus1];
        pos += 1 + n2Minus1;
        dst[offset + 2] = reader.Read(pos) & MASKS[n3Minus1];
        pos += 1 + n3Minus1;
        dst[offset + 3] = reader.Read(pos) & MASKS[n4Minus1];
        pos += 1 + n4Minus1;
        return (int)((pos - posStart));
    }

    private static int NumBytes(int v)
    {
        // | 1 to return 1 when v = 0
        return sizeof(int) - (Integer.NumberOfLeadingZeros(v | 1) >> 3);
    }

    private static int ToInt(long value)
    {
        if ((Long.CompareUnsigned(value, 0xFFFFFFFFL) > 0))
        {
            throw new ArithmeticException("integer overflow");
        }

        return (int)(value);
    }

    /// <summary>
    /// The implementation for group-varint encoding, It uses a maximum of {@link
    /// #MAX_LENGTH_PER_GROUP} bytes scratch buffer.
    /// </summary>
    public static void WriteGroupVInts(Org.Apache.Lucene.Store.DataOutput @out, byte[] scratch, long[] values, int limit)
    {
        int readPos = 0;
        // encode each group
        while ((limit - readPos) >= 4)
        {
            int writePos = 0;
            int n1Minus1 = NumBytes(ToInt(values[readPos])) - 1;
            int n2Minus1 = NumBytes(ToInt(values[readPos + 1])) - 1;
            int n3Minus1 = NumBytes(ToInt(values[readPos + 2])) - 1;
            int n4Minus1 = NumBytes(ToInt(values[readPos + 3])) - 1;
            int flag = (n1Minus1 << 6) | (n2Minus1 << 4) | (n3Minus1 << 2) | (n4Minus1);
            scratch[writePos++] = (byte)(flag);
            BitUtil.VH_LE_INT.Set(scratch, writePos, (int)((values[readPos++])));
            writePos += n1Minus1 + 1;
            BitUtil.VH_LE_INT.Set(scratch, writePos, (int)((values[readPos++])));
            writePos += n2Minus1 + 1;
            BitUtil.VH_LE_INT.Set(scratch, writePos, (int)((values[readPos++])));
            writePos += n3Minus1 + 1;
            BitUtil.VH_LE_INT.Set(scratch, writePos, (int)((values[readPos++])));
            writePos += n4Minus1 + 1;
            @out.WriteBytes(scratch, writePos);
        }

        // tail vints
        for (; readPos < limit; readPos++)
        {
            @out.WriteVInt(ToInt(values[readPos]));
        }
    }
}