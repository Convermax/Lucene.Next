using Lucene.Util;

namespace Lucene.Store;

/// <summary>
/// Wraps another <see cref="Checksum"/> with an internal buffer to speed up checksum calculations.
/// </summary>
public class BufferedChecksum : Checksum
{
    private readonly Checksum @in;
    private readonly byte[] buffer;
    private int upto;
    /// <summary>
    /// Default buffer size: 1024
    /// </summary>
    public static readonly int DefaultBuffersize = 1024;
    /// <summary>
    /// Create a new BufferedChecksum with <see cref="DefaultBuffersize"/>
    /// </summary>
    public BufferedChecksum(Checksum @in) : this(@in, DefaultBuffersize)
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

    public override void Update(int b)
    {
        if (upto == buffer.Length)
        {
            Flush();
        }

        buffer[upto++] = (byte)b;
    }

    public override void Update(byte[] b, int off, int len)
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

    internal virtual void UpdateShort(short val)
    {
        if (upto + sizeof(short) > buffer.Length)
            Flush();
        BitUtil.VhLeShort.Set(buffer, upto, val);
        upto += sizeof(short);
    }

    internal virtual void UpdateInt(int val)
    {
        if (upto + sizeof(int) > buffer.Length)
            Flush();
        BitUtil.VhLeInt.Set(buffer, upto, val);
        upto += sizeof(int);
    }

    internal virtual void UpdateLong(long val)
    {
        if (upto + sizeof(long) > buffer.Length)
            Flush();
        BitUtil.VhLeLong.Set(buffer, upto, val);
        upto += sizeof(long);
    }

    internal virtual void UpdateLongs(long[] vals, int offset, int len)
    {
        if (upto > 0)
        {
            int remainingCapacityInLong = Math.Min((buffer.Length - upto) / sizeof(long), len);
            for (int i = 0; i < remainingCapacityInLong; i++, offset++, len--)
            {
                UpdateLong(vals[offset]);
            }

            if (0 == len)
                return;
        }

        LongBuffer b = ByteBuffer.Wrap(buffer).Order(ByteOrder.LittleEndian).AsLongBuffer();
        int capacityInLong = buffer.Length / sizeof(long);
        while (len > 0)
        {
            Flush();
            int l = Math.Min(capacityInLong, len);
            b.Put(0, vals, offset, l);
            upto += l * sizeof(long);
            offset += l;
            len -= l;
        }
    }

    public override long Value
    {
        get
        {
            Flush();
            return @in.Value;
        }
    }

    public override void Reset()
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
