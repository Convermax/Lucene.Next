using Lucene.Util;

namespace Lucene.Store;

/// <summary>
/// <para>
/// Abstract base class for performing write operations of Lucene's low-level data types.
/// </para>
/// <para>
/// <c>DataOutput</c> may only be used from one thread, because it is not thread safe (it keeps
/// internal state like file position).
/// </para>
/// </summary>
public abstract class DataOutput
{
    private byte[] groupVIntBytes;
    /// <summary>
    /// <para>
    /// Writes a single byte.
    /// </para>
    /// <para>
    /// The most primitive data type is an eight-bit byte. Files are accessed as sequences of bytes.
    /// All other data types are defined as sequences of bytes, so file formats are byte-order
    /// independent.
    /// </para>
    /// </summary>
    /// <remarks>See <c>IndexInput.ReadByte()</c></remarks>
    public abstract void WriteByte(byte b);
    /// <summary>
    /// Writes an array of bytes.
    /// </summary>
    /// <param name="b">the bytes to write</param>
    /// <param name="length">the number of bytes to write</param>
    /// <seealso cref="DataInput.ReadBytes(byte[], int, int)"/>
    public virtual void WriteBytes(byte[] b, int length)
    {
        WriteBytes(b, 0, length);
    }

    /// <summary>
    /// Writes an array of bytes.
    /// </summary>
    /// <param name="b">the bytes to write</param>
    /// <param name="offset">the offset in the byte array</param>
    /// <param name="length">the number of bytes to write</param>
    /// <seealso cref="DataInput.ReadBytes(byte[], int, int)"/>
    public abstract void WriteBytes(byte[] b, int offset, int length);
    /// <summary>
    /// Writes an int as four bytes (LE byte order).
    /// </summary>
    /// <seealso cref="DataInput.ReadInt()"/>
    /// <remarks>See <c>BitUtil.VH_LE_INT</c></remarks>
    public virtual void WriteInt(int i)
    {
        WriteByte((byte)i);
        WriteByte((byte)(i >> 8));
        WriteByte((byte)(i >> 16));
        WriteByte((byte)(i >> 24));
    }

    /// <summary>
    /// Writes a short as two bytes (LE byte order).
    /// </summary>
    /// <seealso cref="DataInput.ReadShort()"/>
    /// <remarks>See <c>BitUtil.VH_LE_SHORT</c></remarks>
    public virtual void WriteShort(short i)
    {
        WriteByte((byte)i);
        WriteByte((byte)(i >> 8));
    }

    /// <summary>
    /// <para>
    /// Writes an int in a variable-length format. Writes between one and five bytes. Smaller values
    /// take fewer bytes. Negative numbers are supported, but should be avoided.
    /// </para>
    /// <para>
    /// VByte is a variable-length format for positive integers is defined where the high-order bit
    /// of each byte indicates whether more bytes remain to be read. The low-order seven bits are
    /// appended as increasingly more significant bits in the resulting integer value. Thus values from
    /// zero to 127 may be stored in a single byte, values from 128 to 16,383 may be stored in two
    /// bytes, and so on.
    /// </para>
    /// <para>
    /// VByte Encoding Example
    ///
    /// <para><b>variable length encoding examples</b></para>
    /// </para>
    /// <list type="table">
    /// <listheader>
    /// <term>Value</term>
    /// <description>Byte 1</description>
    /// <description>Byte 2</description>
    /// <description>Byte 3</description>
    /// </listheader>
    /// <item>
    /// <term>0</term>
    /// <description><c>00000000</c></description>
    /// <description></description>
    /// <description></description>
    /// </item>
    /// <item>
    /// <term>1</term>
    /// <description><c>00000001</c></description>
    /// <description></description>
    /// <description></description>
    /// </item>
    /// <item>
    /// <term>2</term>
    /// <description><c>00000010</c></description>
    /// <description></description>
    /// <description></description>
    /// </item>
    /// <item>
    /// <term>...</term>
    /// <description></description>
    /// <description></description>
    /// <description></description>
    /// </item>
    /// <item>
    /// <term>127</term>
    /// <description><c>01111111</c></description>
    /// <description></description>
    /// <description></description>
    /// </item>
    /// <item>
    /// <term>128</term>
    /// <description><c>10000000</c></description>
    /// <description><c>00000001</c></description>
    /// <description></description>
    /// </item>
    /// <item>
    /// <term>129</term>
    /// <description><c>10000001</c></description>
    /// <description><c>00000001</c></description>
    /// <description></description>
    /// </item>
    /// <item>
    /// <term>130</term>
    /// <description><c>10000010</c></description>
    /// <description><c>00000001</c></description>
    /// <description></description>
    /// </item>
    /// <item>
    /// <term>...</term>
    /// <description></description>
    /// <description></description>
    /// <description></description>
    /// </item>
    /// <item>
    /// <term>16,383</term>
    /// <description><c>11111111</c></description>
    /// <description><c>01111111</c></description>
    /// <description></description>
    /// </item>
    /// <item>
    /// <term>16,384</term>
    /// <description><c>10000000</c></description>
    /// <description><c>10000000</c></description>
    /// <description><c>00000001</c></description>
    /// </item>
    /// <item>
    /// <term>16,385</term>
    /// <description><c>10000001</c></description>
    /// <description><c>10000000</c></description>
    /// <description><c>00000001</c></description>
    /// </item>
    /// <item>
    /// <term>...</term>
    /// <description></description>
    /// <description></description>
    /// <description></description>
    /// </item>
    /// </list>
    /// <para>
    /// This provides compression while still being efficient to decode.
    /// </para>
    /// </summary>
    /// <param name="i">Smaller values take fewer bytes. Negative numbers are supported, but should be
    ///     avoided.</param>
    /// <exception cref="IOException">If there is an I/O error writing to the underlying medium.</exception>
    /// <seealso cref="DataInput.ReadVInt()"/>
    public void WriteVInt(int i)
    {
        while ((i & ~0x7F) != 0)
        {
            WriteByte((byte)((i & 0x7F) | 0x80));
            i >>>= 7;
        }

        WriteByte((byte)i);
    }

    /// <summary>
    /// Write a zig-zag-encoded <see cref="WriteVInt(int)">variable-length</see> integer. This is typically useful to write small signed ints and is equivalent
    /// to calling <c>writeVInt(BitUtil.zigZagEncode(i))</c>.
    /// </summary>
    /// <seealso cref="DataInput.ReadZInt()"/>
    public void WriteZInt(int i)
    {
        WriteVInt(BitUtil.ZigZagEncode(i));
    }

    /// <summary>
    /// Writes a long as eight bytes (LE byte order).
    /// </summary>
    /// <seealso cref="DataInput.ReadLong()"/>
    /// <remarks>See <c>BitUtil.VH_LE_LONG</c></remarks>
    public virtual void WriteLong(long i)
    {
        WriteInt((int)i);
        WriteInt((int)(i >> 32));
    }

    /// <summary>
    /// <para>
    /// Writes an long in a variable-length format. Writes between one and nine bytes. Smaller values
    /// take fewer bytes. Negative numbers are not supported.
    /// </para>
    /// <para>
    /// The format is described further in <see cref="DataOutput.WriteVInt(int)"/>.
    /// </para>
    /// </summary>
    /// <seealso cref="DataInput.ReadVLong()"/>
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
            WriteByte((byte)((i & 0x7F) | 0x80));
            i >>>= 7;
        }

        WriteByte((byte)i);
    }

    /// <summary>
    /// Write a zig-zag-encoded <see cref="WriteVLong(long)">variable-length</see> long. Writes between one and ten bytes. This is typically useful to write
    /// small signed ints.
    /// </summary>
    /// <seealso cref="DataInput.ReadZLong()"/>
    public void WriteZLong(long i)
    {
        WriteSignedVLong(BitUtil.ZigZagEncode(i));
    }

    /// <summary>
    /// <para>
    /// Writes a string.
    /// </para>
    /// <para>
    /// Writes strings as UTF-8 encoded bytes. First the length, in bytes, is written as a <see cref="WriteVInt">VInt</see>, followed by the bytes.
    /// </para>
    /// </summary>
    /// <seealso cref="DataInput.ReadString()"/>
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
    public virtual void CopyBytes(DataInput input, long numBytes)
    {
        if (Asserts.Enabled && !(numBytes >= 0))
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
                toCopy = (int)left;
            input.ReadBytes(copyBuffer, 0, toCopy);
            WriteBytes(copyBuffer, 0, toCopy);
            left -= toCopy;
        }
    }

    /// <summary>
    /// <para>
    /// Writes a String map.
    /// </para>
    /// <para>
    /// First the size is written as an <see cref="WriteVInt(int)">vInt</see>, followed by each key-value
    /// pair written as two consecutive <see cref="WriteString(string)">String</see>s.
    /// </para>
    /// </summary>
    /// <param name="map">Input map.</param>
    /// <exception cref="NullReferenceException">if <c>map</c> is null.</exception>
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
    /// <para>
    /// Writes a String set.
    /// </para>
    /// <para>
    /// First the size is written as an <see cref="WriteVInt(int)">vInt</see>, followed by each value written
    /// as a <see cref="WriteString(string)">String</see>.
    /// </para>
    /// </summary>
    /// <param name="set">Input set.</param>
    /// <exception cref="NullReferenceException">if <c>set</c> is null.</exception>
    public virtual void WriteSetOfStrings(ISet<string> set)
    {
        WriteVInt(set.Count);
        foreach (string value in set)
        {
            WriteString(value);
        }
    }

    /// <summary>
    /// Encode integers using group-varint. It uses <see cref="DataOutput.WriteVInt">VInt</see> to encode tail
    /// values that are not enough for a group.
    /// </summary>
    /// <param name="values">the values to write</param>
    /// <param name="limit">the number of values to write.</param>
    /// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
    public virtual void WriteGroupVInts(int[] values, int limit)
    {
        if (groupVIntBytes == null)
        {
            groupVIntBytes = new byte[GroupVIntUtil.MAX_LENGTH_PER_GROUP];
        }

        GroupVIntUtil.WriteGroupVInts(this, groupVIntBytes, values, limit);
    }
}
