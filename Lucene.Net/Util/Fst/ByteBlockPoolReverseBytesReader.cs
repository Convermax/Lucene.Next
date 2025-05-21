using Org.Apache.Lucene.Util;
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
internal sealed class ByteBlockPoolReverseBytesReader : FST.BytesReader
{
    private readonly ByteBlockPool buf;
    // the difference between the FST node address and the hash table copied node address
    private long posDelta;
    private long pos;
    public ByteBlockPoolReverseBytesReader(ByteBlockPool buf)
    {
        this.buf = buf;
    }

    public override byte ReadByte()
    {
        return buf.ReadByte(pos--);
    }

    public override void ReadBytes(byte[] b, int offset, int len)
    {
        for (int i = 0; i < len; i++)
        {
            b[offset + i] = buf.ReadByte(pos--);
        }
    }

    public override void SkipBytes(long numBytes)
    {
        pos -= numBytes;
    }

    public override long GetPosition()
    {
        return pos + posDelta;
    }

    public override void SetPosition(long pos)
    {
        this.pos = pos - posDelta;
    }

    public void SetPosDelta(long posDelta)
    {
        this.posDelta = posDelta;
    }
}