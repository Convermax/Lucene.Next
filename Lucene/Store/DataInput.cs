using Lucene.Util;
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
using System.Buffers;

namespace Lucene.Store;
public abstract class DataInput : ICloneable
{
    /// <summary>
    /// Reads and returns a single byte.
    /// </summary>
    /// <remarks>@seeDataOutput#writeByte(byte)</remarks>
    public abstract byte ReadByte();
    /// <summary>
    /// Reads a specified number of bytes into an array at the specified offset.
    /// </summary>
    /// <param name = "b">the array to read bytes into</param>
    /// <param name = "offset">the offset in the array to start storing bytes</param>
    /// <param name = "len">the number of bytes to read</param>
    /// <remarks>@seeDataOutput#writeBytes(byte[],int)</remarks>
    public abstract void ReadBytes(byte[] b, int offset, int len);
    /// <summary>
    /// Reads a specified number of bytes into an array at the specified offset with control over
    /// whether the read should be buffered (callers who have their own buffer should pass in "false"
    /// for useBuffer). Currently only {@link BufferedIndexInput} respects this parameter.
    /// </summary>
    /// <param name = "b">the array to read bytes into</param>
    /// <param name = "offset">the offset in the array to start storing bytes</param>
    /// <param name = "len">the number of bytes to read</param>
    /// <param name = "useBuffer">set to false if the caller will handle buffering.</param>
    /// <remarks>@seeDataOutput#writeBytes(byte[],int)</remarks>
    public virtual void ReadBytes(byte[] b, int offset, int len, bool useBuffer)
    {
        // Default to ignoring useBuffer entirely
        ReadBytes(b, offset, len);
    }

    /// <summary>
    /// Reads two bytes and returns a short (LE byte order).
    /// </summary>
    /// <remarks>
    /// @seeDataOutput#writeShort(short)
    /// @seeBitUtil#VH_LE_SHORT
    /// </remarks>
    public virtual short ReadShort()
    {
        byte b1 = ReadByte();
        byte b2 = ReadByte();
        return (short)((((b2 & 0xFF) << 8) | (b1 & 0xFF)));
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
    /// <remarks>
    /// @seeDataOutput#writeInt(int)
    /// @seeBitUtil#VH_LE_INT
    /// </remarks>
    public virtual int ReadInt()
    {
        byte b1 = ReadByte();
        byte b2 = ReadByte();
        byte b3 = ReadByte();
        byte b4 = ReadByte();
        return ((b4 & 0xFF) << 24) | ((b3 & 0xFF) << 16) | ((b2 & 0xFF) << 8) | (b1 & 0xFF);
    }

    /// <summary>
    /// Reads an int stored in variable-length format. Reads between one and five bytes. Smaller values
    /// take fewer bytes. Negative numbers are supported, but should be avoided.
    /// 
    /// <p>The format is described further in {@link DataOutput#writeVInt(int)}.
    /// </summary>
    /// <remarks>@seeDataOutput#writeVInt(int)</remarks>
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
    /// Read a {@link BitUtil#zigZagDecode(int) zig-zag}-encoded {@link #readVInt() variable-length}
    /// integer.
    /// </summary>
    /// <remarks>@seeDataOutput#writeZInt(int)</remarks>
    public virtual int ReadZInt()
    {
        return BitUtil.ZigZagDecode(ReadVInt());
    }

    /// <summary>
    /// Reads eight bytes and returns a long (LE byte order).
    /// </summary>
    /// <remarks>
    /// @seeDataOutput#writeLong(long)
    /// @seeBitUtil#VH_LE_LONG
    /// </remarks>
    public virtual long ReadLong()
    {
        return (ReadInt() & 0xFFFFFFFFL) | (((long)(ReadInt())) << 32);
    }

    /// <summary>
    /// Read a specified number of longs.
    /// </summary>
    /// <remarks>@lucene.experimental</remarks>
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
    /// Reads a long stored in variable-length format. Reads between one and nine bytes. Smaller values
    /// take fewer bytes. Negative numbers are not supported.
    /// 
    /// <p>The format is described further in {@link DataOutput#writeVInt(int)}.
    /// </summary>
    /// <remarks>@seeDataOutput#writeVLong(long)</remarks>
    public virtual long ReadVLong()
    {
        long i = 0;
        // NB: we may be called internally to decode negative (10 byte) values.
        for (int shift = 0; shift < 64; shift += 7)
        {
            byte b = ReadByte();
            i |= (long)((b & 0x7F)) << shift;
            if ((b & 0x80) == 0)
            {
                break;
            }
        }

        return i;
    }

    /// <summary>
    /// Read a {@link BitUtil#zigZagDecode(long) zig-zag}-encoded {@link #readVLong() variable-length}
    /// integer. Reads between one and ten bytes.
    /// </summary>
    /// <remarks>@seeDataOutput#writeZLong(long)</remarks>
    public virtual long ReadZLong()
    {
        return BitUtil.ZigZagDecode(ReadVLong());
    }

    /// <summary>
    /// Reads a string.
    /// </summary>
    /// <remarks>@seeDataOutput#writeString(String)</remarks>
    public virtual string ReadString()
    {
        int length = ReadVInt();
        byte[] bytes = ArrayPool<byte>.Shared.Rent(length);
        ReadBytes(bytes, 0, length);
        var result = Encoding.UTF8.GetString(bytes, 0, length);
        ArrayPool<byte>.Shared.Return(bytes, true);
        return result;
    }

    /// <summary>
    /// Returns a clone of this stream.
    /// 
    /// <p>Clones of a stream access the same data, and are positioned at the same point as the stream
    /// they were cloned from.
    /// 
    /// <p>Expert: Subclasses must ensure that clones may be positioned at different points in the
    /// input from each other and from the stream they were cloned from.
    /// </summary>
    public virtual Lucene.Store.DataInput Clone()
    {
        try
        {
            return (Lucene.Store.DataInput)(base.MemberwiseClone());
        }
        catch (CloneNotSupportedException e)
        {
            throw new Exception("This cannot happen: Failing to clone DataInput", e);
        }
    }

    /// <summary>
    /// Reads a Map&lt;String,String&gt; previously written with {@link
    /// DataOutput#writeMapOfStrings(Map)}.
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
    /// Reads a Set&lt;String&gt; previously written with {@link DataOutput#writeSetOfStrings(Set)}.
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
    /// Skip over <code>numBytes</code> bytes. This method may skip bytes in whatever way is most
    /// optimal, and may not have the same behavior as reading the skipped bytes. In general, negative
    /// <code>numBytes</code> are not supported.
    /// </summary>
    public abstract void SkipBytes(long numBytes);
    object System.ICloneable.Clone()
    {
        return Clone();
    }
}