using System.Buffers;
using System.Text;
using Lucene.Util;

namespace Lucene.Store;

/// <summary>
/// <para>
/// Abstract base class for performing read operations of Lucene's low-level data types.
/// </para>
/// <para>
/// <c>DataInput</c> may only be used from one thread, because it is not thread safe (it keeps
/// internal state like file position). To allow multithreaded use, every <c>DataInput</c> instance
/// must be cloned before used in another thread. Subclasses must therefore implement <c>Clone()</c>, returning a new <c>DataInput</c> which operates on the same underlying resource, but
/// positioned independently.
/// </para>
/// </summary>
public abstract class DataInput : ICloneable
{
    /// <summary>
    /// Reads and returns a single byte.
    /// </summary>
    /// <seealso cref="DataOutput.WriteByte(byte)"/>
    public abstract byte ReadByte();
    /// <summary>
    /// Reads a specified number of bytes into an array at the specified offset.
    /// </summary>
    /// <param name="b">the array to read bytes into</param>
    /// <param name="offset">the offset in the array to start storing bytes</param>
    /// <param name="len">the number of bytes to read</param>
    /// <seealso cref="DataOutput.WriteBytes(byte[], int)"/>
    public abstract void ReadBytes(byte[] b, int offset, int len);
    /// <summary>
    /// Reads a specified number of bytes into an array at the specified offset with control over
    /// whether the read should be buffered (callers who have their own buffer should pass in "false"
    /// for useBuffer). Currently only <see cref="BufferedIndexInput"/> respects this parameter.
    /// </summary>
    /// <param name="b">the array to read bytes into</param>
    /// <param name="offset">the offset in the array to start storing bytes</param>
    /// <param name="len">the number of bytes to read</param>
    /// <param name="useBuffer">set to false if the caller will handle buffering.</param>
    /// <seealso cref="DataOutput.WriteBytes(byte[], int)"/>
    public virtual void ReadBytes(byte[] b, int offset, int len, bool useBuffer)
    {
        // Default to ignoring useBuffer entirely
        ReadBytes(b, offset, len);
    }

    /// <summary>
    /// Reads two bytes and returns a short (LE byte order).
    /// </summary>
    /// <seealso cref="DataOutput.WriteShort(short)"/>
    /// <remarks>See <c>BitUtil.VH_LE_SHORT</c></remarks>
    public virtual short ReadShort()
    {
        byte b1 = ReadByte();
        byte b2 = ReadByte();
        return (short)(((b2 & 0xFF) << 8) | (b1 & 0xFF));
    }

    /// <summary>
    /// Reads a specified number of shorts into an array at the specified offset.
    /// </summary>
    /// <param name = "values">the array to read shorts into</param>
    /// <param name = "offset">the offset in the array to start storing shorts</param>
    /// <param name = "len">the number of shorts to read</param>
    public virtual void ReadShorts(short[] values, int offset, int len)
    {
        Objects.CheckFromIndexSize(offset, len, values.Length);
        for (int i = 0; i < len; i++)
        {
            values[offset + i] = ReadShort();
        }
    }

    /// <summary>
    /// Reads four bytes and returns an int (LE byte order).
    /// </summary>
    /// <seealso cref="DataOutput.WriteInt(int)"/>
    /// <remarks>See <c>BitUtil.VH_LE_INT</c></remarks>
    public virtual int ReadInt()
    {
        byte b1 = ReadByte();
        byte b2 = ReadByte();
        byte b3 = ReadByte();
        byte b4 = ReadByte();
        return ((b4 & 0xFF) << 24) | ((b3 & 0xFF) << 16) | ((b2 & 0xFF) << 8) | (b1 & 0xFF);
    }

    /// <summary>
    /// <para>
    /// Reads an int stored in variable-length format. Reads between one and five bytes. Smaller values
    /// take fewer bytes. Negative numbers are supported, but should be avoided.
    /// </para>
    /// <para>
    /// The format is described further in <see cref="DataOutput.WriteVInt(int)"/>.
    /// </para>
    /// </summary>
    /// <seealso cref="DataOutput.WriteVInt(int)"/>
    public virtual int ReadVInt()
    {
        int i = 0;
        for (int shift = 0; shift < 32; shift += 7)
        {
            byte b = ReadByte();
            i |= (b & 0x7F) << shift;
            if ((b & 0x80) == 0)
            {
                break;
            }
        }

        return i;
    }

    /// <summary>
    /// Read a zig-zag-encoded <see cref="ReadVInt()">variable-length</see>
    /// integer.
    /// </summary>
    /// <seealso cref="DataOutput.WriteZInt(int)"/>
    public virtual int ReadZInt()
    {
        return BitUtil.ZigZagDecode(ReadVInt());
    }

    /// <summary>
    /// Reads eight bytes and returns a long (LE byte order).
    /// </summary>
    /// <seealso cref="DataOutput.WriteLong(long)"/>
    /// <remarks>See <c>BitUtil.VH_LE_LONG</c></remarks>
    public virtual long ReadLong()
    {
        return (ReadInt() & 0xFFFFFFFFL) | (((long)ReadInt()) << 32);
    }

    /// <summary>
    /// Read a specified number of longs.
    /// </summary>
    /// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
    public virtual void ReadLongs(long[] dst, int offset, int length)
    {
        Objects.CheckFromIndexSize(offset, length, dst.Length);
        for (int i = 0; i < length; ++i)
        {
            dst[offset + i] = ReadLong();
        }
    }

    /// <summary>
    /// Reads a specified number of ints into an array at the specified offset.
    /// </summary>
    /// <param name = "dst">the array to read bytes into</param>
    /// <param name = "offset">the offset in the array to start storing ints</param>
    /// <param name = "length">the number of ints to read</param>
    public virtual void ReadInts(int[] dst, int offset, int length)
    {
        Objects.CheckFromIndexSize(offset, length, dst.Length);
        for (int i = 0; i < length; ++i)
        {
            dst[offset + i] = ReadInt();
        }
    }

    /// <summary>
    /// Reads a specified number of floats into an array at the specified offset.
    /// </summary>
    /// <param name = "floats">the array to read bytes into</param>
    /// <param name = "offset">the offset in the array to start storing floats</param>
    /// <param name = "len">the number of floats to read</param>
    public virtual void ReadFloats(float[] floats, int offset, int len)
    {
        Objects.CheckFromIndexSize(offset, len, floats.Length);
        for (int i = 0; i < len; i++)
        {
            floats[offset + i] = FloatUtils.IntBitsToFloat(ReadInt());
        }
    }

    /// <summary>
    /// <para>
    /// Reads a long stored in variable-length format. Reads between one and nine bytes. Smaller values
    /// take fewer bytes. Negative numbers are not supported.
    /// </para>
    /// <para>
    /// The format is described further in <see cref="DataOutput.WriteVInt(int)"/>.
    /// </para>
    /// </summary>
    /// <seealso cref="DataOutput.WriteVLong(long)"/>
    public virtual long ReadVLong()
    {
        long i = 0;
        // NB: we may be called internally to decode negative (10 byte) values.
        for (int shift = 0; shift < 64; shift += 7)
        {
            byte b = ReadByte();
            i |= (long)(b & 0x7F) << shift;
            if ((b & 0x80) == 0)
            {
                break;
            }
        }

        return i;
    }

    /// <summary>
    /// Read a zig-zag-encoded <see cref="ReadVLong()">variable-length</see>
    /// integer. Reads between one and ten bytes.
    /// </summary>
    /// <seealso cref="DataOutput.WriteZLong(long)"/>
    public virtual long ReadZLong()
    {
        return BitUtil.ZigZagDecode(ReadVLong());
    }

    /// <summary>
    /// Reads a string.
    /// </summary>
    /// <seealso cref="DataOutput.WriteString(string)"/>
    public virtual string ReadString()
    {
        int length = ReadVInt();
        byte[] bytes = ArrayPool<byte>.Shared.Rent(length);
        ReadBytes(bytes, 0, length);
        var result = TextUtils.PlainText(bytes.AsSpan(0, length)) ?? Encoding.UTF8.GetString(bytes, 0, length);
        ArrayPool<byte>.Shared.Return(bytes, true);
        return result;
    }

    /// <summary>
    /// <para>
    /// Returns a clone of this stream.
    /// </para>
    /// <para>
    /// Clones of a stream access the same data, and are positioned at the same point as the stream
    /// they were cloned from.
    /// </para>
    /// <para>
    /// Expert: Subclasses must ensure that clones may be positioned at different points in the
    /// input from each other and from the stream they were cloned from.
    /// </para>
    /// </summary>
    public virtual DataInput Clone()
    {
        try
        {
            return (DataInput)base.MemberwiseClone();
        }
        catch (CloneNotSupportedException e)
        {
            throw new Exception("This cannot happen: Failing to clone DataInput", e);
        }
    }

    /// <summary>
    /// Reads a Map&lt;String,String&gt; previously written with <see cref="DataOutput.WriteMapOfStrings(IDictionary{string, string})"/>.
    /// </summary>
    /// <returns>An immutable map containing the written contents.</returns>
    public virtual IDictionary<string, string> ReadMapOfStrings()
    {
        int count = ReadVInt();
        if (count == 0)
        {
            return Collections.EmptyMap<string, string>();
        }
        else if (count == 1)
        {
            return Collections.SingletonMap(ReadString(), ReadString());
        }
        else
        {
            KeyValuePair<string, string>[] entries = (KeyValuePair<string, string>[])(new KeyValuePair<string, string>[count]);
            for (int i = 0; i < count; i++)
            {
                entries[i] = new KeyValuePair<string, string>(ReadString(), ReadString());
            }

            return Collections.UnmodifiableMap(new Dictionary<string, string>(entries));
        }
    }

    /// <summary>
    /// Reads a Set&lt;String&gt; previously written with <see cref="DataOutput.WriteSetOfStrings(ISet{string})"/>.
    /// </summary>
    /// <returns>An immutable set containing the written contents.</returns>
    public virtual ISet<string> ReadSetOfStrings()
    {
        int count = ReadVInt();
        if (count == 0)
        {
            return Collections.EmptySet<string>();
        }
        else if (count == 1)
        {
            return Collections.Singleton(ReadString());
        }
        else
        {
            string[] set = new string[count];
            for (int i = 0; i < count; i++)
            {
                set[i] = ReadString();
            }

            return Collections.UnmodifiableSet(new HashSet<string>(set));
        }
    }

    /// <summary>
    /// Skip over <c>numBytes</c> bytes. This method may skip bytes in whatever way is most
    /// optimal, and may not have the same behavior as reading the skipped bytes. In general, negative
    /// <c>numBytes</c> are not supported.
    /// </summary>
    public abstract void SkipBytes(long numBytes);
    /// <summary>
    /// <para>
    /// Returns a clone of this stream.
    /// </para>
    /// <para>
    /// Clones of a stream access the same data, and are positioned at the same point as the stream
    /// they were cloned from.
    /// </para>
    /// <para>
    /// Expert: Subclasses must ensure that clones may be positioned at different points in the
    /// input from each other and from the stream they were cloned from.
    /// </para>
    /// </summary>
    object ICloneable.Clone()
    {
        return Clone();
    }
}
