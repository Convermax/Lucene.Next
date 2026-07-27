using Lucene.Store;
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

namespace Lucene.Util;
public sealed class GroupVIntUtil
{
    // the maximum length of a single group-varint is 1 byte flag and 4 integers.
    public static readonly int MAX_LENGTH_PER_GROUP = sizeof(byte) + 4 * sizeof(int);
    private static readonly int[] INT_MASKS = new int[]
    {
        0xFF,
        0xFFFF,
        0xFFFFFF,
        ~0
    };
    /// <summary>
    /// Read all the group varints, including the tail vints.
    /// </summary>
    /// <param name = "dst">the array to read ints into.</param>
    /// <param name = "limit">the number of int values to read.</param>
    /// <remarks>@lucene.experimental</remarks>
    public static void ReadGroupVInts(Lucene.Store.DataInput @in, int[] dst, int limit)
    {
        int i;
        for (i = 0; i <= limit - 4; i += 4)
        {
            ReadGroupVInt(@in, dst, i);
        }

        for (; i < limit; ++i)
        {
            dst[i] = @in.ReadVInt();
        }
    }

    /// <summary>
    /// Default implementation of read single group, for optimal performance, you should use {@link
    /// GroupVIntUtil#readGroupVInts(DataInput, int[], int)} instead.
    /// </summary>
    /// <param name = "in">the input to use to read data.</param>
    /// <param name = "dst">the array to read ints into.</param>
    /// <param name = "offset">the offset in the array to start storing ints.</param>
    private static void ReadGroupVInt(Lucene.Store.DataInput @in, int[] dst, int offset)
    {
        int flag = @in.ReadByte() & 0xFF;
        int n1Minus1 = flag >> 6;
        int n2Minus1 = (flag >> 4) & 0x03;
        int n3Minus1 = (flag >> 2) & 0x03;
        int n4Minus1 = flag & 0x03;
        // if our DataInput implements RandomAccessInput for absolute access and IndexInput for seeking,
        // we use a branch-less implementation:
        if (@in is RandomAccessInput rin && @in is IndexInput iin)
        {
            long pos = iin.GetFilePointer();
            if (iin.Length() - pos >= 4 * sizeof(int))
            {
                dst[offset] = rin.ReadInt(pos) & INT_MASKS[n1Minus1];
                pos += 1 + n1Minus1;
                dst[offset + 1] = rin.ReadInt(pos) & INT_MASKS[n2Minus1];
                pos += 1 + n2Minus1;
                dst[offset + 2] = rin.ReadInt(pos) & INT_MASKS[n3Minus1];
                pos += 1 + n3Minus1;
                dst[offset + 3] = rin.ReadInt(pos) & INT_MASKS[n4Minus1];
                pos += 1 + n4Minus1;
                iin.Seek(pos);
                return;
            }
        }

        // fall-through: default impl
        dst[offset] = ReadIntInGroup(@in, n1Minus1);
        dst[offset + 1] = ReadIntInGroup(@in, n2Minus1);
        dst[offset + 2] = ReadIntInGroup(@in, n3Minus1);
        dst[offset + 3] = ReadIntInGroup(@in, n4Minus1);
    }

    /// <summary>
    /// DO not use! Only visible for benchmarking purposes!
    /// </summary>
    //public static void ReadGroupVInts $Baseline(Lucene.Store.DataInput @in, int[] dst, int limit)
    //{
    //    int i;
    //    for (i = 0; i <= limit - 4; i += 4)
    //    {
    //        ReadGroupVInt $
    //        Baseline(@in, dst, i);
    //    }

    //    for (; i < limit; ++i)
    //    {
    //        dst[i] = @in.ReadVInt();
    //    }
    //}

    //private static void ReadGroupVInt $Baseline(Lucene.Store.DataInput @in, int[] dst, int offset)
    //{
    //    int flag = @in.ReadByte() & 0xFF;
    //    int n1Minus1 = flag >> 6;
    //    int n2Minus1 = (flag >> 4) & 0x03;
    //    int n3Minus1 = (flag >> 2) & 0x03;
    //    int n4Minus1 = flag & 0x03;
    //    dst[offset] = ReadIntInGroup(@in, n1Minus1);
    //    dst[offset + 1] = ReadIntInGroup(@in, n2Minus1);
    //    dst[offset + 2] = ReadIntInGroup(@in, n3Minus1);
    //    dst[offset + 3] = ReadIntInGroup(@in, n4Minus1);
    //}

    private static int ReadIntInGroup(Lucene.Store.DataInput @in, int numBytesMinus1)
    {
        switch (numBytesMinus1)
        {
            case 0:
                return @in.ReadByte() & 0xFF;
            case 1:
                return @in.ReadShort() & 0xFFFF;
            case 2:
                return (@in.ReadShort() & 0xFFFF) | ((@in.ReadByte() & 0xFF) << 16);
            default:
                return @in.ReadInt();
                break;
        }
    }

    private static int NumBytes(int v)
    {
        // | 1 to return 1 when v = 0
        return sizeof(int) - (Integer.NumberOfLeadingZeros(v | 1) >> 3);
    }

    private static int ToInt(long value)
    {
        if ((LongUtils.CompareUnsigned(value, 0xFFFFFFFFL) > 0))
        {
            throw new OverflowException("integer overflow");
        }

        return (int)(value);
    }

    /// <summary>
    /// The implementation for group-varint encoding, It uses a maximum of {@link
    /// #MAX_LENGTH_PER_GROUP} bytes scratch buffer.
    /// </summary>
    public static void WriteGroupVInts(Lucene.Store.DataOutput @out, byte[] scratch, int[] values, int limit)
    {
        int readPos = 0;
        // encode each group
        while ((limit - readPos) >= 4)
        {
            int writePos = 0;
            int n1Minus1 = NumBytes(values[readPos]) - 1;
            int n2Minus1 = NumBytes(values[readPos + 1]) - 1;
            int n3Minus1 = NumBytes(values[readPos + 2]) - 1;
            int n4Minus1 = NumBytes(values[readPos + 3]) - 1;
            int flag = (n1Minus1 << 6) | (n2Minus1 << 4) | (n3Minus1 << 2) | (n4Minus1);
            scratch[writePos++] = (byte)(flag);
            BitUtil.VH_LE_INT.Set(scratch, writePos, values[readPos++]);
            writePos += n1Minus1 + 1;
            BitUtil.VH_LE_INT.Set(scratch, writePos, values[readPos++]);
            writePos += n2Minus1 + 1;
            BitUtil.VH_LE_INT.Set(scratch, writePos, values[readPos++]);
            writePos += n3Minus1 + 1;
            BitUtil.VH_LE_INT.Set(scratch, writePos, values[readPos++]);
            writePos += n4Minus1 + 1;
            @out.WriteBytes(scratch, writePos);
        }

        // tail vints
        for (; readPos < limit; readPos++)
        {
            @out.WriteVInt(values[readPos]);
        }
    }

    /// <summary>
    /// Read all the group varints, including the tail vints to a long[].
    /// </summary>
    /// <param name = "dst">the array to read ints into.</param>
    /// <param name = "limit">the number of int values to read.</param>
    /// <remarks>
    /// @lucene.experimental
    /// @deprecatedOnly for backwards codecs
    /// </remarks>
    [Obsolete("Obsolete")]
    public static void ReadGroupVInts(Lucene.Store.DataInput @in, long[] dst, int limit)
    {
        int i;
        for (i = 0; i <= limit - 4; i += 4)
        {
            ReadGroupVInt(@in, dst, i);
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
    /// <remarks>@deprecatedOnly for backwards codecs</remarks>
    [Obsolete("Obsolete")]
    public static void ReadGroupVInt(Lucene.Store.DataInput @in, long[] dst, int offset)
    {
        int flag = @in.ReadByte() & 0xFF;
        int n1Minus1 = flag >> 6;
        int n2Minus1 = (flag >> 4) & 0x03;
        int n3Minus1 = (flag >> 2) & 0x03;
        int n4Minus1 = flag & 0x03;
        dst[offset] = ReadIntInGroup(@in, n1Minus1) & 0xFFFFFFFFL;
        dst[offset + 1] = ReadIntInGroup(@in, n2Minus1) & 0xFFFFFFFFL;
        dst[offset + 2] = ReadIntInGroup(@in, n3Minus1) & 0xFFFFFFFFL;
        dst[offset + 3] = ReadIntInGroup(@in, n4Minus1) & 0xFFFFFFFFL;
    }

    /// <summary>
    /// The implementation for group-varint encoding, It uses a maximum of {@link
    /// #MAX_LENGTH_PER_GROUP} bytes scratch buffer.
    /// </summary>
    [Obsolete("Obsolete")]
    public static void WriteGroupVInts(Lucene.Store.DataOutput @out, byte[] scratch, long[] values, int limit)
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