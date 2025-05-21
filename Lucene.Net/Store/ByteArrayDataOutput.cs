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

namespace Org.Apache.Lucene.Store;
public class ByteArrayDataOutput : Org.Apache.Lucene.Store.DataOutput
{
    private byte[] bytes;
    private int pos;
    private int limit;
    public ByteArrayDataOutput(byte[] bytes)
    {
        Reset(bytes);
    }

    public ByteArrayDataOutput(byte[] bytes, int offset, int len)
    {
        Reset(bytes, offset, len);
    }

    public ByteArrayDataOutput()
    {
        Reset(BytesRef.EMPTY_BYTES);
    }

    public virtual void Reset(byte[] bytes)
    {
        Reset(bytes, 0, bytes.Length);
    }

    public virtual void Reset(byte[] bytes, int offset, int len)
    {
        this.bytes = bytes;
        pos = offset;
        limit = offset + len;
    }

    public virtual int GetPosition()
    {
        return pos;
    }

    public override void WriteByte(byte b)
    {
        if (!(pos < limit))
            Debug.Fail("pos<limit");
        bytes[pos++] = b;
    }

    public override void WriteBytes(byte[] b, int offset, int length)
    {
        if (!(pos + length <= limit))
            Debug.Fail("pos+length<=limit");
        Array.Copy(b, offset, bytes, pos, length);
        pos += length;
    }

    public override void WriteShort(short i)
    {
        if (!(pos + sizeof(short) <= limit))
            Debug.Fail("pos+sizeof(short)<=limit");
        BitUtil.VH_LE_SHORT.Set(bytes, pos, i);
        pos += sizeof(short);
    }

    public override void WriteInt(int i)
    {
        if (!(pos + sizeof(int) <= limit))
            Debug.Fail("pos+sizeof(int)<=limit");
        BitUtil.VH_LE_INT.Set(bytes, pos, i);
        pos += sizeof(int);
    }

    public override void WriteLong(long i)
    {
        if (!(pos + sizeof(long)  <= limit))
            Debug.Fail("pos+sizeof(long) <=limit");
        BitUtil.VH_LE_LONG.Set(bytes, pos, i);
        pos += sizeof(long) ;
    }
}