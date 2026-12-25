namespace Lucene.Store;

/// <summary>
/// An <see cref="IndexInput"/> implementing <see cref="IRandomAccessInput"/> and backed by a <see cref="ByteBuffersDataInput"/>.
/// </summary>
public sealed class ByteBuffersIndexInput : IndexInput, IRandomAccessInput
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

    public override long FilePointer
    {
        get
        {
            EnsureOpen();
            return @in.Position;
        }
    }

    public override void Seek(long pos)
    {
        EnsureOpen();
        @in.Seek(pos);
    }

    public override long Length
    {
        get
        {
            EnsureOpen();
            return @in.Length;
        }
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

    public override IRandomAccessInput GetRandomAccessSlice(long offset, long length)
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

    public override IDictionary<string, string> ReadMapOfStrings()
    {
        EnsureOpen();
        return @in.ReadMapOfStrings();
    }

    public override ISet<string> ReadSetOfStrings()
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

    public override IndexInput Clone()
    {
        EnsureOpen();
        ByteBuffersIndexInput cloned = new ByteBuffersIndexInput(@in.Slice(0, @in.Length), "(clone of) " + ToString());
        try
        {
            cloned.Seek(FilePointer);
        }
        catch (IOException e)
        {
            throw new IOException(nameof(IOException), e);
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
