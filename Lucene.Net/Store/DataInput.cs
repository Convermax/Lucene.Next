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
using Xunit;
using Xunit.Abstractions;

namespace Org.Apache.Lucene.Store;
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
    /// Read all the group varints, including the tail vints. we need a long[] because this is what
    /// postings are using, all longs are actually required to be integers.
    /// </summary>
    /// <param name = "dst">the array to read ints into.</param>
    /// <param name = "limit">the number of int values to read.</param>
    /// <remarks>@lucene.experimental</remarks>
    public void ReadGroupVInts(long[] dst, int limit)
    {
        int i;
        for (i = 0; i <= limit - 4; i += 4)
        {
            ReadGroupVInt(dst, i);
        }

        for (; i < limit; ++i)
        {
            dst[i] = ReadVInt() & 0xFFFFFFFF;
        }
    }

    /// <summary>
    /// Override if you have a efficient implementation. In general this is when the input supports
    /// random access.
    /// </summary>
    protected virtual void ReadGroupVInt(long[] dst, int offset)
    {
        GroupVIntUtil.ReadGroupVInt(this, dst, offset);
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
        byte b = ReadByte();
        int i = b & 0x7F;
        for (int shift = 7; (b & 0x80) != 0; shift += 7)
        {
            b = ReadByte();
            i |= (b & 0x7F) << shift;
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
        return (ReadInt() & 0xFFFFFFFF) | (((long)(ReadInt())) << 32);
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
            floats[offset + i] = Float.IntBitsToFloat(ReadInt());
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
        byte b = ReadByte();
        long i = b & 0x7F;
        for (int shift = 7; (b & 0x80) != 0; shift += 7)
        {
            b = ReadByte();
            i |= (b & 0x7F) << shift;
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
        byte[] bytes = new byte[length];
        ReadBytes(bytes, 0, length);
        return new string (bytes, 0, length, StandardCharsets.UTF_8);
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
    public virtual Org.Apache.Lucene.Store.DataInput Clone()
    {
        try
        {
            return (Org.Apache.Lucene.Store.DataInput)(base.Clone());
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
    public virtual Dictionary<string, string> ReadMapOfStrings()
    {
        int count = ReadVInt();
        if (count == 0)
        {
            return Collections.EmptyMap();
        }
        else if (count == 1)
        {
            return Collections.SingletonMap(ReadString(), ReadString());
        }
        else
        {
            Dictionary<string, string> map = count > 10 ? new Dictionary() : new TreeMap();
            for (int i = 0; i < count; i++)
            {
                string key = ReadString();
                string val = ReadString();
                map.Put(key, val);
            }

            return Collections.UnmodifiableMap(map);
        }
    }

    /// <summary>
    /// Reads a Set&lt;String&gt; previously written with {@link DataOutput#writeSetOfStrings(Set)}.
    /// </summary>
    /// <returns>An immutable set containing the written contents.</returns>
    public virtual HashSet<string> ReadSetOfStrings()
    {
        int count = ReadVInt();
        if (count == 0)
        {
            return Collections.EmptySet();
        }
        else if (count == 1)
        {
            return Collections.Singleton(ReadString());
        }
        else
        {
            HashSet<string> set = count > 10 ? new HashSet() : new TreeSet();
            for (int i = 0; i < count; i++)
            {
                set.Add(ReadString());
            }

            return Collections.UnmodifiableSet(set);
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