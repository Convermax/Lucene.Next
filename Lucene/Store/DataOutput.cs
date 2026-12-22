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

namespace Lucene.Store;
public abstract class DataOutput
{
    private byte[] groupVIntBytes;
    /// <summary>
    /// Writes a single byte.
    /// 
    /// <p>The most primitive data type is an eight-bit byte. Files are accessed as sequences of bytes.
    /// All other data types are defined as sequences of bytes, so file formats are byte-order
    /// independent.
    /// </summary>
    /// <remarks>@seeIndexInput#readByte()</remarks>
    public abstract void WriteByte(byte b);
    /// <summary>
    /// Writes an array of bytes.
    /// </summary>
    /// <param name = "b">the bytes to write</param>
    /// <param name = "length">the number of bytes to write</param>
    /// <remarks>@seeDataInput#readBytes(byte[],int,int)</remarks>
    public virtual void WriteBytes(byte[] b, int length)
    {
        WriteBytes(b, 0, length);
    }

    /// <summary>
    /// Writes an array of bytes.
    /// </summary>
    /// <param name = "b">the bytes to write</param>
    /// <param name = "offset">the offset in the byte array</param>
    /// <param name = "length">the number of bytes to write</param>
    /// <remarks>@seeDataInput#readBytes(byte[],int,int)</remarks>
    public abstract void WriteBytes(byte[] b, int offset, int length);
    /// <summary>
    /// Writes an int as four bytes (LE byte order).
    /// </summary>
    /// <remarks>
    /// @seeDataInput#readInt()
    /// @seeBitUtil#VH_LE_INT
    /// </remarks>
    public virtual void WriteInt(int i)
    {
        WriteByte((byte)(i));
        WriteByte((byte)((i >> 8)));
        WriteByte((byte)((i >> 16)));
        WriteByte((byte)((i >> 24)));
    }

    /// <summary>
    /// Writes a short as two bytes (LE byte order).
    /// </summary>
    /// <remarks>
    /// @seeDataInput#readShort()
    /// @seeBitUtil#VH_LE_SHORT
    /// </remarks>
    public virtual void WriteShort(short i)
    {
        WriteByte((byte)(i));
        WriteByte((byte)((i >> 8)));
    }

    /// <summary>
    /// Writes an int in a variable-length format. Writes between one and five bytes. Smaller values
    /// take fewer bytes. Negative numbers are supported, but should be avoided.
    /// 
    /// <p>VByte is a variable-length format for positive integers is defined where the high-order bit
    /// of each byte indicates whether more bytes remain to be read. The low-order seven bits are
    /// appended as increasingly more significant bits in the resulting integer value. Thus values from
    /// zero to 127 may be stored in a single byte, values from 128 to 16,383 may be stored in two
    /// bytes, and so on.
    /// 
    /// <p>VByte Encoding Example
    /// 
    /// <table class="padding2" style="border-spacing: 0px; border-collapse: separate; border: 0">
    /// <caption>variable length encoding examples</caption>
    /// <tr style="vertical-align: top">
    ///   <th style="text-align:left">Value</th>
    ///   <th style="text-align:left">Byte 1</th>
    ///   <th style="text-align:left">Byte 2</th>
    ///   <th style="text-align:left">Byte 3</th>
    /// </tr>
    /// <tr style="vertical-align: bottom">
    ///   <td>0</td>
    ///   <td><code>00000000</code></td>
    ///   <td></td>
    ///   <td></td>
    /// </tr>
    /// <tr style="vertical-align: bottom">
    ///   <td>1</td>
    ///   <td><code>00000001</code></td>
    ///   <td></td>
    ///   <td></td>
    /// </tr>
    /// <tr style="vertical-align: bottom">
    ///   <td>2</td>
    ///   <td><code>00000010</code></td>
    ///   <td></td>
    ///   <td></td>
    /// </tr>
    /// <tr>
    ///   <td style="vertical-align: top">...</td>
    ///   <td></td>
    ///   <td></td>
    ///   <td></td>
    /// </tr>
    /// <tr style="vertical-align: bottom">
    ///   <td>127</td>
    ///   <td><code>01111111</code></td>
    ///   <td></td>
    ///   <td></td>
    /// </tr>
    /// <tr style="vertical-align: bottom">
    ///   <td>128</td>
    ///   <td><code>10000000</code></td>
    ///   <td><code>00000001</code></td>
    ///   <td></td>
    /// </tr>
    /// <tr style="vertical-align: bottom">
    ///   <td>129</td>
    ///   <td><code>10000001</code></td>
    ///   <td><code>00000001</code></td>
    ///   <td></td>
    /// </tr>
    /// <tr style="vertical-align: bottom">
    ///   <td>130</td>
    ///   <td><code>10000010</code></td>
    ///   <td><code>00000001</code></td>
    ///   <td></td>
    /// </tr>
    /// <tr>
    ///   <td style="vertical-align: top">...</td>
    ///   <td></td>
    ///   <td></td>
    ///   <td></td>
    /// </tr>
    /// <tr style="vertical-align: bottom">
    ///   <td>16,383</td>
    ///   <td><code>11111111</code></td>
    ///   <td><code>01111111</code></td>
    ///   <td></td>
    /// </tr>
    /// <tr style="vertical-align: bottom">
    ///   <td>16,384</td>
    ///   <td><code>10000000</code></td>
    ///   <td><code>10000000</code></td>
    ///   <td><code>00000001</code></td>
    /// </tr>
    /// <tr style="vertical-align: bottom">
    ///   <td>16,385</td>
    ///   <td><code>10000001</code></td>
    ///   <td><code>10000000</code></td>
    ///   <td><code>00000001</code></td>
    /// </tr>
    /// <tr>
    ///   <td style="vertical-align: top">...</td>
    ///   <td></td>
    ///   <td></td>
    ///   <td></td>
    /// </tr>
    /// </table>
    /// 
    /// <p>This provides compression while still being efficient to decode.
    /// </summary>
    /// <param name = "i">Smaller values take fewer bytes. Negative numbers are supported, but should be
    ///     avoided.</param>
    /// <exception cref = "IOException">If there is an I/O error writing to the underlying medium.</exception>
    /// <remarks>@seeDataInput#readVInt()</remarks>
    public void WriteVInt(int i)
    {
        while ((i & ~0x7F) != 0)
        {
            WriteByte((byte)(((i & 0x7F) | 0x80)));
            i >>>= 7;
        }

        WriteByte((byte)(i));
    }

    /// <summary>
    /// Write a {@link BitUtil#zigZagEncode(int) zig-zag}-encoded {@link #writeVInt(int)
    /// variable-length} integer. This is typically useful to write small signed ints and is equivalent
    /// to calling <code>writeVInt(BitUtil.zigZagEncode(i))</code>.
    /// </summary>
    /// <remarks>@seeDataInput#readZInt()</remarks>
    public void WriteZInt(int i)
    {
        WriteVInt(BitUtil.ZigZagEncode(i));
    }

    /// <summary>
    /// Writes a long as eight bytes (LE byte order).
    /// </summary>
    /// <remarks>
    /// @seeDataInput#readLong()
    /// @seeBitUtil#VH_LE_LONG
    /// </remarks>
    public virtual void WriteLong(long i)
    {
        WriteInt((int)(i));
        WriteInt((int)((i >> 32)));
    }

    /// <summary>
    /// Writes an long in a variable-length format. Writes between one and nine bytes. Smaller values
    /// take fewer bytes. Negative numbers are not supported.
    /// 
    /// <p>The format is described further in {@link DataOutput#writeVInt(int)}.
    /// </summary>
    /// <remarks>@seeDataInput#readVLong()</remarks>
    public void WriteVLong(long i)
    {
        if (i < 0)
        {
            throw new ArgumentException("cannot write negative vLong (got: " + i + ")");
        }

        WriteSignedVLong(i);
    }

    // write a potentially negative vLong
    private void WriteSignedVLong(long i)
    {
        while ((i & ~0x7FL) != 0L)
        {
            WriteByte((byte)(((i & 0x7F) | 0x80)));
            i >>>= 7;
        }

        WriteByte((byte)(i));
    }

    /// <summary>
    /// Write a {@link BitUtil#zigZagEncode(long) zig-zag}-encoded {@link #writeVLong(long)
    /// variable-length} long. Writes between one and ten bytes. This is typically useful to write
    /// small signed ints.
    /// </summary>
    /// <remarks>@seeDataInput#readZLong()</remarks>
    public void WriteZLong(long i)
    {
        WriteSignedVLong(BitUtil.ZigZagEncode(i));
    }

    /// <summary>
    /// Writes a string.
    /// 
    /// <p>Writes strings as UTF-8 encoded bytes. First the length, in bytes, is written as a {@link
    /// #writeVInt VInt}, followed by the bytes.
    /// </summary>
    /// <remarks>@seeDataInput#readString()</remarks>
    public virtual void WriteString(string s)
    {
        BytesRef utf8Result = new BytesRef(s);
        WriteVInt(utf8Result.length);
        WriteBytes(utf8Result.bytes, utf8Result.offset, utf8Result.length);
    }

    private static readonly int COPY_BUFFER_SIZE = 16384;
    private byte[] copyBuffer;
    /// <summary>
    /// Copy numBytes bytes from input to ourself.
    /// </summary>
    public virtual void CopyBytes(Lucene.Store.DataInput input, long numBytes)
    {
        if (!(numBytes >= 0))
            throw new InvalidOperationException("numBytes=" + numBytes);
        long left = numBytes;
        if (copyBuffer == null)
            copyBuffer = new byte[COPY_BUFFER_SIZE];
        while (left > 0)
        {
            int toCopy;
            if (left > COPY_BUFFER_SIZE)
                toCopy = COPY_BUFFER_SIZE;
            else
                toCopy = (int)(left);
            input.ReadBytes(copyBuffer, 0, toCopy);
            WriteBytes(copyBuffer, 0, toCopy);
            left -= toCopy;
        }
    }

    /// <summary>
    /// Writes a String map.
    /// 
    /// <p>First the size is written as an {@link #writeVInt(int) vInt}, followed by each key-value
    /// pair written as two consecutive {@link #writeString(String) String}s.
    /// </summary>
    /// <param name = "map">Input map.</param>
    /// <exception cref = "NullPointerException">if {@code map} is null.</exception>
    public virtual void WriteMapOfStrings(IDictionary<string, string> map)
    {
        WriteVInt(map.Count);
        foreach (KeyValuePair<string, string> entry in map.EntrySet())
        {
            WriteString(entry.GetKey());
            WriteString(entry.GetValue());
        }
    }

    /// <summary>
    /// Writes a String set.
    /// 
    /// <p>First the size is written as an {@link #writeVInt(int) vInt}, followed by each value written
    /// as a {@link #writeString(String) String}.
    /// </summary>
    /// <param name = "set">Input set.</param>
    /// <exception cref = "NullPointerException">if {@code set} is null.</exception>
    public virtual void WriteSetOfStrings(ISet<string> set)
    {
        WriteVInt(set.Count);
        foreach (string value in set)
        {
            WriteString(value);
        }
    }

    /// <summary>
    /// Encode integers using group-varint. It uses {@link DataOutput#writeVInt VInt} to encode tail
    /// values that are not enough for a group. we need a long[] because this is what postings are
    /// using, all longs are actually required to be integers.
    /// </summary>
    /// <param name = "values">the values to write</param>
    /// <param name = "limit">the number of values to write.</param>
    /// <remarks>
    /// @lucene.experimental
    /// @deprecatedThis method is preserved only for backwards codecs
    /// </remarks>
    [Obsolete("Obsolete")]
    public virtual void WriteGroupVInts(long[] values, int limit)
    {
        if (groupVIntBytes == null)
        {
            groupVIntBytes = new byte[GroupVIntUtil.MAX_LENGTH_PER_GROUP];
        }

        GroupVIntUtil.WriteGroupVInts(this, groupVIntBytes, values, limit);
    }

    /// <summary>
    /// Encode integers using group-varint. It uses {@link DataOutput#writeVInt VInt} to encode tail
    /// values that are not enough for a group.
    /// </summary>
    /// <param name = "values">the values to write</param>
    /// <param name = "limit">the number of values to write.</param>
    /// <remarks>@lucene.experimental</remarks>
    public virtual void WriteGroupVInts(int[] values, int limit)
    {
        if (groupVIntBytes == null)
        {
            groupVIntBytes = new byte[GroupVIntUtil.MAX_LENGTH_PER_GROUP];
        }

        GroupVIntUtil.WriteGroupVInts(this, groupVIntBytes, values, limit);
    }
}