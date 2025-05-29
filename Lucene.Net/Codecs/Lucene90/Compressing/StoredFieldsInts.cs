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

namespace Org.Apache.Lucene.Codecs.Lucene90.Compressing;
internal class StoredFieldsInts
{
    private static readonly int BLOCK_SIZE = 128;
    private static readonly int BLOCK_SIZE_MINUS_ONE = BLOCK_SIZE - 1;
    private StoredFieldsInts()
    {
    }

    internal static void WriteInts(int[] values, int start, int count, Org.Apache.Lucene.Store.DataOutput @out)
    {
        bool allEqual = true;
        for (int i = 1; i < count; ++i)
        {
            if (values[start + i] != values[start])
            {
                allEqual = false;
                break;
            }
        }

        if (allEqual)
        {
            @out.WriteByte((byte)(0));
            @out.WriteVInt(values[0]);
        }
        else
        {
            long max = 0;
            for (int i = 0; i < count; ++i)
            {
                max |= Integer.ToUnsignedLong(values[start + i]);
            }

            if (max <= 0xff)
            {
                @out.WriteByte((byte)(8));
                WriteInts8(@out, count, values, start);
            }
            else if (max <= 0xffff)
            {
                @out.WriteByte((byte)(16));
                WriteInts16(@out, count, values, start);
            }
            else
            {
                @out.WriteByte((byte)(32));
                WriteInts32(@out, count, values, start);
            }
        }
    }

    private static void WriteInts8(Org.Apache.Lucene.Store.DataOutput @out, int count, int[] values, int offset)
    {
        int k = 0;
        for (; k < count - BLOCK_SIZE_MINUS_ONE; k += BLOCK_SIZE)
        {
            int step = offset + k;
            for (int i = 0; i < 16; ++i)
            {
                long l = ((long)(values[step + i]) << 56) | ((long)(values[step + 16 + i]) << 48) | ((long)(values[step + 32 + i]) << 40) | ((long)(values[step + 48 + i]) << 32) | ((long)(values[step + 64 + i]) << 24) | ((long)(values[step + 80 + i]) << 16) | ((long)(values[step + 96 + i]) << 8) | (long)(values[step + 112 + i]);
                @out.WriteLong(l);
            }
        }

        for (; k < count; k++)
        {
            @out.WriteByte((byte)(values[offset + k]));
        }
    }

    private static void WriteInts16(Org.Apache.Lucene.Store.DataOutput @out, int count, int[] values, int offset)
    {
        int k = 0;
        for (; k < count - BLOCK_SIZE_MINUS_ONE; k += BLOCK_SIZE)
        {
            int step = offset + k;
            for (int i = 0; i < 32; ++i)
            {
                long l = ((long)(values[step + i]) << 48) | ((long)(values[step + 32 + i]) << 32) | ((long)(values[step + 64 + i]) << 16) | (long)(values[step + 96 + i]);
                @out.WriteLong(l);
            }
        }

        for (; k < count; k++)
        {
            @out.WriteShort((short)(values[offset + k]));
        }
    }

    private static void WriteInts32(Org.Apache.Lucene.Store.DataOutput @out, int count, int[] values, int offset)
    {
        int k = 0;
        for (; k < count - BLOCK_SIZE_MINUS_ONE; k += BLOCK_SIZE)
        {
            int step = offset + k;
            for (int i = 0; i < 64; ++i)
            {
                long l = ((long)(values[step + i]) << 32) | (long)(values[step + 64 + i]);
                @out.WriteLong(l);
            }
        }

        for (; k < count; k++)
        {
            @out.WriteInt(values[offset + k]);
        }
    }

    /// <summary>
    /// Read {@code count} integers into {@code values}.
    /// </summary>
    internal static void ReadInts(IndexInput @in, int count, long[] values, int offset)
    {
        int bpv = @in.ReadByte();
        switch (bpv)
        {
            case 0:
                DummyArrays.Fill(values, offset, offset + count, @in.ReadVInt());
                break;
            case 8:
                ReadInts8(@in, count, values, offset);
                break;
            case 16:
                ReadInts16(@in, count, values, offset);
                break;
            case 32:
                ReadInts32(@in, count, values, offset);
                break;
            default:
                throw new System.IO.IOException("Unsupported number of bits per value: " + bpv);
                break;
        }
    }

    private static void ReadInts8(IndexInput @in, int count, long[] values, int offset)
    {
        int k = 0;
        for (; k < count - BLOCK_SIZE_MINUS_ONE; k += BLOCK_SIZE)
        {
            int step = offset + k;
            @in.ReadLongs(values, step, 16);
            for (int i = 0; i < 16; ++i)
            {
                long l = values[step + i];
                values[step + i] = (l >>> 56) & 0xFFL;
                values[step + 16 + i] = (l >>> 48) & 0xFFL;
                values[step + 32 + i] = (l >>> 40) & 0xFFL;
                values[step + 48 + i] = (l >>> 32) & 0xFFL;
                values[step + 64 + i] = (l >>> 24) & 0xFFL;
                values[step + 80 + i] = (l >>> 16) & 0xFFL;
                values[step + 96 + i] = (l >>> 8) & 0xFFL;
                values[step + 112 + i] = l & 0xFFL;
            }
        }

        for (; k < count; k++)
        {
            values[offset + k] = (uint)(@in.ReadByte());
        }
    }

    private static void ReadInts16(IndexInput @in, int count, long[] values, int offset)
    {
        int k = 0;
        for (; k < count - BLOCK_SIZE_MINUS_ONE; k += BLOCK_SIZE)
        {
            int step = offset + k;
            @in.ReadLongs(values, step, 32);
            for (int i = 0; i < 32; ++i)
            {
                long l = values[step + i];
                values[step + i] = (l >>> 48) & 0xFFFFL;
                values[step + 32 + i] = (l >>> 32) & 0xFFFFL;
                values[step + 64 + i] = (l >>> 16) & 0xFFFFL;
                values[step + 96 + i] = l & 0xFFFFL;
            }
        }

        for (; k < count; k++)
        {
            values[offset + k] = Short.ToUnsignedInt(@in.ReadShort());
        }
    }

    private static void ReadInts32(IndexInput @in, int count, long[] values, int offset)
    {
        int k = 0;
        for (; k < count - BLOCK_SIZE_MINUS_ONE; k += BLOCK_SIZE)
        {
            int step = offset + k;
            @in.ReadLongs(values, step, 64);
            for (int i = 0; i < 64; ++i)
            {
                long l = values[step + i];
                values[step + i] = l >>> 32;
                values[step + 64 + i] = l & 0xFFFFFFFFL;
            }
        }

        for (; k < count; k++)
        {
            values[offset + k] = @in.ReadInt();
        }
    }
}