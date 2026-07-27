using Lucene.Util;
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

namespace Lucene.Store;
public class BufferedChecksum : Checksum
{
    private readonly Checksum @in;
    private readonly byte[] buffer;
    private int upto;
    /// <summary>
    /// Default buffer size: 1024
    /// </summary>
    public static readonly int DEFAULT_BUFFERSIZE = 1024;
    /// <summary>
    /// Create a new BufferedChecksum with {@link #DEFAULT_BUFFERSIZE}
    /// </summary>
    public BufferedChecksum(Checksum @in) : this(@in, DEFAULT_BUFFERSIZE)
    {
    }

    /// <summary>
    /// Create a new BufferedChecksum with the specified bufferSize
    /// </summary>
    public BufferedChecksum(Checksum @in, int bufferSize)
    {
        this.@in = @in;
        this.buffer = new byte[bufferSize];
    }

    public override void Update(int b)
    {
        if (upto == buffer.Length)
        {
            Flush();
        }

        buffer[upto++] = (byte)(b);
    }

    public override void Update(byte[] b, int off, int len)
    {
        if (len >= buffer.Length)
        {
            Flush();
            @in.Update(b, off, len);
        }
        else
        {
            if (upto + len > buffer.Length)
            {
                Flush();
            }

            Array.Copy(b, off, buffer, upto, len);
            upto += len;
        }
    }

    internal virtual void UpdateShort(short val)
    {
        if (upto + sizeof(short) > buffer.Length)
            Flush();
        BitUtil.VH_LE_SHORT.Set(buffer, upto, val);
        upto += sizeof(short);
    }

    internal virtual void UpdateInt(int val)
    {
        if (upto + sizeof(int) > buffer.Length)
            Flush();
        BitUtil.VH_LE_INT.Set(buffer, upto, val);
        upto += sizeof(int);
    }

    internal virtual void UpdateLong(long val)
    {
        if (upto + sizeof(long)  > buffer.Length)
            Flush();
        BitUtil.VH_LE_LONG.Set(buffer, upto, val);
        upto += sizeof(long) ;
    }

    internal virtual void UpdateLongs(long[] vals, int offset, int len)
    {
        if (upto > 0)
        {
            int remainingCapacityInLong = Math.Min((buffer.Length - upto) / sizeof(long) , len);
            for (int i = 0; i < remainingCapacityInLong; i++, offset++, len--)
            {
                UpdateLong(vals[offset]);
            }

            if (0 == len)
                return;
        }

        Special.LongBuffer b = Special.ByteBuffer.Wrap(buffer).Order(ByteOrder.LittleEndian).AsLongBuffer();
        int capacityInLong = buffer.Length / sizeof(long) ;
        while (len > 0)
        {
            Flush();
            int l = Math.Min(capacityInLong, len);
            b.Put(0, vals, offset, l);
            upto += l * sizeof(long) ;
            offset += l;
            len -= l;
        }
    }

    public override long GetValue()
    {
        Flush();
        return @in.GetValue();
    }

    public override void Reset()
    {
        upto = 0;
        @in.Reset();
    }

    private void Flush()
    {
        if (upto > 0)
        {
            @in.Update(buffer, 0, upto);
        }

        upto = 0;
    }
}