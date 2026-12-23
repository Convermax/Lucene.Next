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
public class InputStreamDataInput : Lucene.Store.DataInput, IDisposable
{
    private readonly System.IO.Stream @is;
    public InputStreamDataInput(System.IO.Stream @is)
    {
        this.@is = @is;
    }

    public override byte ReadByte()
    {
        int v = @is.Read();
        if (v == -1)
            throw new System.IO.EndOfStreamException();
        return (byte)(v);
    }

    public override void ReadBytes(byte[] b, int offset, int len)
    {
        while (len > 0)
        {
            int cnt = @is.Read(b, offset, len);
            if (cnt < 0)
            {
                // Partially read the input, but no more data available in the stream.
                throw new System.IO.EndOfStreamException();
            }

            len -= cnt;
            offset += cnt;
        }
    }

    public virtual void Dispose()
    {
        @is.Dispose();
    }

    public override void SkipBytes(long numBytes)
    {
        if (numBytes < 0)
        {
            throw new ArgumentException("numBytes must be >= 0, got " + numBytes);
        }

        long skipped = @is.Skip(numBytes);
        if (Asserts.Enabled && !(skipped <= numBytes))
            throw new InvalidOperationException("skipped<=numBytes");
        if (skipped < numBytes)
        {
            throw new System.IO.EndOfStreamException();
        }
    }
}