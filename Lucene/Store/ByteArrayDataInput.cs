using Lucene.Util;

namespace Lucene.Store;

public sealed class ByteArrayDataInput : Lucene.Store.DataInput
{
    private byte[] bytes;
    private int pos;
    private int limit;
    public ByteArrayDataInput(byte[] bytes)
    {
        Reset(bytes);
    }

    public ByteArrayDataInput(byte[] bytes, int offset, int len)
    {
        Reset(bytes, offset, len);
    }

    public ByteArrayDataInput()
    {
        Reset(BytesRef.EMPTY_BYTES);
    }

    public void Reset(byte[] bytes)
    {
        Reset(bytes, 0, bytes.Length);
    }

    // NOTE: sets pos to 0, which is not right if you had
    // called reset w/ non-zero offset!!
    public void Rewind()
    {
        pos = 0;
    }

    public int GetPosition()
    {
        return pos;
    }

    public void SetPosition(int pos)
    {
        this.pos = pos;
    }

    public void Reset(byte[] bytes, int offset, int len)
    {
        this.bytes = bytes;
        pos = offset;
        limit = offset + len;
    }

    public int Length()
    {
        return limit;
    }

    public bool Eof()
    {
        return pos == limit;
    }

    public override void SkipBytes(long count)
    {
        pos += (int)count;
    }

    public override short ReadShort()
    {
        try
        {
            return (short)(BitUtil.VH_LE_SHORT.Get(bytes, pos));
        }
        finally
        {
            pos += sizeof(short);
        }
    }

    public override int ReadInt()
    {
        try
        {
            return (int)(BitUtil.VH_LE_INT.Get(bytes, pos));
        }
        finally
        {
            pos += sizeof(int);
        }
    }

    public override long ReadLong()
    {
        try
        {
            return (long)(BitUtil.VH_LE_LONG.Get(bytes, pos));
        }
        finally
        {
            pos += sizeof(long);
        }
    }

    public override int ReadVInt()
    {
        try
        {
            return base.ReadVInt();
        }
        catch (System.IO.IOException _)
        {
            throw new InvalidOperationException("ByteArrayDataInput#readByte should not throw IOException");
        }
    }

    public override long ReadVLong()
    {
        try
        {
            return base.ReadVLong();
        }
        catch (System.IO.IOException _)
        {
            throw new InvalidOperationException("ByteArrayDataInput#readByte should not throw IOException");
        }
    }

    // NOTE: AIOOBE not EOF if you read too much
    public override byte ReadByte()
    {
        return bytes[pos++];
    }

    // NOTE: AIOOBE not EOF if you read too much
    public override void ReadBytes(byte[] b, int offset, int len)
    {
        Array.Copy(bytes, pos, b, offset, len);
        pos += len;
    }
}
