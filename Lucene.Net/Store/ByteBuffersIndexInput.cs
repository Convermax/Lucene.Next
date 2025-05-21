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
public sealed class ByteBuffersIndexInput : IndexInput, RandomAccessInput
{
    private ByteBuffersDataInput @in;
    public ByteBuffersIndexInput(ByteBuffersDataInput @in, string resourceDescription) : base(resourceDescription)
    {
        this.@in = @in;
    }

    public override void Dispose()
    {
        @in = null;
    }

    public override long GetFilePointer()
    {
        EnsureOpen();
        return @in.Position();
    }

    public override void Seek(long pos)
    {
        EnsureOpen();
        @in.Seek(pos);
    }

    public override long Length()
    {
        EnsureOpen();
        return @in.Length();
    }

    public override ByteBuffersIndexInput Slice(string sliceDescription, long offset, long length)
    {
        EnsureOpen();
        return new ByteBuffersIndexInput(@in.Slice(offset, length), "(sliced) offset=" + offset + ", length=" + length + " " + ToString() + " [slice=" + sliceDescription + "]");
    }

    public override byte ReadByte()
    {
        EnsureOpen();
        return @in.ReadByte();
    }

    public override void ReadBytes(byte[] b, int offset, int len)
    {
        EnsureOpen();
        @in.ReadBytes(b, offset, len);
    }

    public override RandomAccessInput RandomAccessSlice(long offset, long length)
    {
        EnsureOpen();
        return Slice("", offset, length);
    }

    public override void ReadBytes(byte[] b, int offset, int len, bool useBuffer)
    {
        EnsureOpen();
        @in.ReadBytes(b, offset, len, useBuffer);
    }

    public override short ReadShort()
    {
        EnsureOpen();
        return @in.ReadShort();
    }

    public override int ReadInt()
    {
        EnsureOpen();
        return @in.ReadInt();
    }

    public override int ReadVInt()
    {
        EnsureOpen();
        return @in.ReadVInt();
    }

    public override int ReadZInt()
    {
        EnsureOpen();
        return @in.ReadZInt();
    }

    public override long ReadLong()
    {
        EnsureOpen();
        return @in.ReadLong();
    }

    public override long ReadVLong()
    {
        EnsureOpen();
        return @in.ReadVLong();
    }

    public override long ReadZLong()
    {
        EnsureOpen();
        return @in.ReadZLong();
    }

    public override string ReadString()
    {
        EnsureOpen();
        return @in.ReadString();
    }

    public override Dictionary<string, string> ReadMapOfStrings()
    {
        EnsureOpen();
        return @in.ReadMapOfStrings();
    }

    public override HashSet<string> ReadSetOfStrings()
    {
        EnsureOpen();
        return @in.ReadSetOfStrings();
    }

    public override void SkipBytes(long numBytes)
    {
        EnsureOpen();
        base.SkipBytes(numBytes);
    }

    public byte ReadByte(long pos)
    {
        EnsureOpen();
        return @in.ReadByte(pos);
    }

    public void ReadBytes(long pos, byte[] bytes, int offset, int length)
    {
        EnsureOpen();
        @in.ReadBytes(pos, bytes, offset, length);
    }

    public short ReadShort(long pos)
    {
        EnsureOpen();
        return @in.ReadShort(pos);
    }

    public int ReadInt(long pos)
    {
        EnsureOpen();
        return @in.ReadInt(pos);
    }

    public long ReadLong(long pos)
    {
        EnsureOpen();
        return @in.ReadLong(pos);
    }

    public override void ReadFloats(float[] floats, int offset, int len)
    {
        EnsureOpen();
        @in.ReadFloats(floats, offset, len);
    }

    public override void ReadLongs(long[] dst, int offset, int length)
    {
        EnsureOpen();
        @in.ReadLongs(dst, offset, length);
    }

    public override void ReadGroupVInt(long[] dst, int offset)
    {
        EnsureOpen();
        @in.ReadGroupVInt(dst, offset);
    }

    public override IndexInput Clone()
    {
        EnsureOpen();
        ByteBuffersIndexInput cloned = new ByteBuffersIndexInput(@in.Slice(0, @in.Length()), "(clone of) " + ToString());
        try
        {
            cloned.Seek(GetFilePointer());
        }
        catch (System.IO.IOException e)
        {
            throw new System.IO.IOException(e);
        }

        return cloned;
    }

    private void EnsureOpen()
    {
        if (@in == null)
        {
            throw new ObjectDisposedException("Already closed.");
        }
    }
}