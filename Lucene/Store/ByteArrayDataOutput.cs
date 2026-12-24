using Lucene.Util;

namespace Lucene.Store;

/// <summary>
/// DataOutput backed by a byte array. <b>WARNING:</b> This class omits most low-level checks, so be
/// sure to test heavily with assertions enabled.
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public class ByteArrayDataOutput : DataOutput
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
        if (Asserts.Enabled && !(pos < limit))
            throw new InvalidOperationException("pos<limit");
        bytes[pos++] = b;
    }

    public override void WriteBytes(byte[] b, int offset, int length)
    {
        if (Asserts.Enabled && !(pos + length <= limit))
            throw new InvalidOperationException("pos+length<=limit");
        Array.Copy(b, offset, bytes, pos, length);
        pos += length;
    }

    public override void WriteShort(short i)
    {
        if (Asserts.Enabled && !(pos + sizeof(short) <= limit))
            throw new InvalidOperationException("pos+sizeof(short)<=limit");
        BitUtil.VH_LE_SHORT.Set(bytes, pos, i);
        pos += sizeof(short);
    }

    public override void WriteInt(int i)
    {
        if (Asserts.Enabled && !(pos + sizeof(int) <= limit))
            throw new InvalidOperationException("pos+sizeof(int)<=limit");
        BitUtil.VH_LE_INT.Set(bytes, pos, i);
        pos += sizeof(int);
    }

    public override void WriteLong(long i)
    {
        if (Asserts.Enabled && !(pos + sizeof(long) <= limit))
            throw new InvalidOperationException("pos+sizeof(long) <=limit");
        BitUtil.VH_LE_LONG.Set(bytes, pos, i);
        pos += sizeof(long);
    }
}
