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

namespace Org.Apache.Lucene.Util.Fst;
internal sealed class ReverseRandomAccessReader : FST.BytesReader
{
    private readonly RandomAccessInput @in;
    private long pos;
    public ReverseRandomAccessReader(RandomAccessInput @in)
    {
        this.@in = @in;
    }

    public override byte ReadByte()
    {
        return @in.ReadByte(pos--);
    }

    public override void ReadBytes(byte[] b, int offset, int len)
    {
        int i = offset, end = offset + len;
        while (i < end)
        {
            b[i++] = @in.ReadByte(pos--);
        }
    }

    public override void SkipBytes(long count)
    {
        pos -= count;
    }

    public override long GetPosition()
    {
        return pos;
    }

    public override void SetPosition(long pos)
    {
        this.pos = pos;
    }
}