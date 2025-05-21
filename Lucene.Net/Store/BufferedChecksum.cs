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

namespace Org.Apache.Lucene.Store;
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

    public virtual void Update(int b)
    {
        if (upto == buffer.Length)
        {
            Flush();
        }

        buffer[upto++] = (byte)(b);
    }

    public virtual void Update(byte[] b, int off, int len)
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

    public virtual long GetValue()
    {
        Flush();
        return @in.GetValue();
    }

    public virtual void Reset()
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