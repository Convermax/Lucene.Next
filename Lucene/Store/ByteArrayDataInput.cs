using System.Text;
using Lucene.Util;

namespace Lucene.Store;

/// <summary>
/// DataInput backed by a byte array. <b>WARNING:</b> This class omits all low-level checks.
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public sealed class ByteArrayDataInput : DataInput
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
            return (short)BitUtil.VH_LE_SHORT.Get(bytes, pos);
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
            return (int)BitUtil.VH_LE_INT.Get(bytes, pos);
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
            return (long)BitUtil.VH_LE_LONG.Get(bytes, pos);
        }
        finally
        {
            pos += sizeof(long);
        }
    }

    // Java's DataInput reads variable-length numbers through ReadByte, and HotSpot makes one piece of it. The JIT does not
    public override int ReadVInt()
    {
        int i = 0;
        for (int shift = 0; shift < 32; shift += 7)
        {
            byte b = bytes[pos++];
            i |= (b & 0x7F) << shift;
            if ((b & 0x80) == 0)
            {
                break;
            }
        }

        return i;
    }

    public override long ReadVLong()
    {
        long i = 0;
        for (int shift = 0; shift < 64; shift += 7)
        {
            byte b = bytes[pos++];
            i |= (long)(b & 0x7F) << shift;
            if ((b & 0x80) == 0)
            {
                break;
            }
        }

        return i;
    }

    // Java copies the bytes first. Here they are at hand, and a page of products reads thousands of stored texts
    public override string ReadString()
    {
        int length = ReadVInt();
        ReadOnlySpan<byte> utf8 = bytes.AsSpan(pos, length);
        pos += length;
        return TextUtils.PlainText(utf8) ?? Encoding.UTF8.GetString(utf8);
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
