using System.Buffers;
using System.Text;

namespace Lucene.Util;

/// <summary>
/// <para>
/// Represents byte[], as a slice (offset + length) into an existing byte[]. The <c>Bytes</c>
/// member should never be null; use <c>EmptyBytes</c> if necessary.
/// </para>
/// <para>
/// <b>Important note:</b> Unless otherwise noted, Lucene uses this class to represent terms that
/// are encoded as <b>UTF8</b> bytes in the index. To convert them to a Java <see cref="string"/> (which is
/// UTF16), use <c>Utf8ToString</c>. Using code like <c>new String(bytes, offset, length)</c> to
/// do this is <b>wrong</b>, as it does not respect the correct character set and may return wrong
/// results (depending on the platform's defaults)!
/// </para>
/// <para>
/// <c>BytesRef</c> implements <see cref="IComparable{T}"/>. The underlying byte arrays are sorted
/// lexicographically, numerically treating elements as unsigned. This is identical to Unicode
/// codepoint order.
/// </para>
/// </summary>
public sealed class BytesRef : IComparable<BytesRef>, ICloneable
{
    /// <summary>
    /// An empty byte array for convenience
    /// </summary>
    public static readonly byte[] EmptyBytes = new byte[0];
    /// <summary>
    /// The contents of the BytesRef. Should never be <c>null</c>.
    /// </summary>
    public byte[] Bytes;
    /// <summary>
    /// Offset of first valid byte.
    /// </summary>
    public int Offset;
    /// <summary>
    /// Length of used bytes.
    /// </summary>
    public int Length;
    /// <summary>
    /// Create a BytesRef with <see cref="EmptyBytes"/>
    /// </summary>
    public BytesRef() : this(EmptyBytes)
    {
    }

    /// <summary>
    /// This instance will directly reference bytes w/o making a copy. bytes should not be null.
    /// </summary>
    public BytesRef(byte[] bytes, int offset, int length)
    {
        this.Bytes = bytes;
        this.Offset = offset;
        this.Length = length;
        if (Asserts.Enabled && !IsValid())
            throw new InvalidOperationException("IsValid()");
    }

    /// <summary>
    /// This instance will directly reference bytes w/o making a copy. bytes should not be null
    /// </summary>
    public BytesRef(byte[] bytes) : this(bytes, 0, bytes.Length)
    {
    }

    /// <summary>
    /// This instance will directly reference bytes w/o making a copy. bytes should not be null
    /// </summary>
    public BytesRef(string str) : this(Encoding.UTF8.GetBytes(str))
    {
    }

    /// <summary>
    /// Create a BytesRef pointing to a new array of size <c>capacity</c>. Offset and length will
    /// both be zero.
    /// </summary>
    public BytesRef(int capacity)
    {
        this.Bytes = capacity == 0 ? EmptyBytes : new byte[capacity];
    }

    /// <summary>
    /// Initialize the byte[] from the UTF8 bytes for the provided String.
    /// </summary>
    /// <param name = "text">This must be well-formed unicode text, with no unpaired surrogates.</param>
    public BytesRef(ICharSequence text) : this(UnicodeUtil.MaxUTF8Length(text.Length))
    {
        Length = UnicodeUtil.UTF16toUTF8(text, 0, text.Length, Bytes);
    }

    /// <summary>
    /// Expert: compares the bytes against another BytesRef, returning true if the bytes are equal.
    /// </summary>
    /// <param name = "other">Another BytesRef, should not be null.</param>
    /// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
    public bool BytesEquals(BytesRef other)
    {
        return Arrays.Equals(this.Bytes, this.Offset, this.Offset + this.Length, other.Bytes, other.Offset, other.Offset + other.Length);
    }

    /// <summary>
    /// Returns a shallow clone of this instance (the underlying bytes are <b>not</b> copied and will
    /// be shared by both the returned object and this object.
    /// </summary>
    /// <seealso cref="DeepCopyOf"/>
    public BytesRef Clone()
    {
        return new BytesRef(Bytes, Offset, Length);
    }

    /// <summary>
    /// <para>
    /// Calculates the hash code as required by TermsHash during indexing.
    /// </para>
    /// <para>
    /// This is currently implemented as MurmurHash3 (32 bit), using the seed from <see cref="StringHelper.GoodFastHashSeed"/>, but is subject to change from release to release.
    /// </para>
    /// </summary>
    public override int GetHashCode()
    {
        return StringHelper.Murmurhash3_x86_32(this, StringHelper.GoodFastHashSeed);
    }

    public override bool Equals(object other)
    {
        if (other == null)
        {
            return false;
        }

        if (other is BytesRef br)
        {
            return this.BytesEquals(br);
        }

        return false;
    }

    /// <summary>
    /// Interprets stored bytes as UTF-8 bytes, returning the resulting string. May throw an <see cref="InvalidOperationException"/> or a <see cref="Exception"/> if the data is not well-formed UTF-8.
    /// </summary>
    public string Utf8ToString()
    {
        if (TextUtils.PlainText(Bytes.AsSpan(Offset, Length)) is string plain)
        {
            return plain;
        }

        char[] @ref = ArrayPool<char>.Shared.Rent(Length);
        int len = UnicodeUtil.UTF8toUTF16(Bytes, Offset, Length, @ref);
        string result = new string(@ref, 0, len);
        ArrayPool<char>.Shared.Return(@ref);
        return result;
    }

    /// <summary>
    /// Returns hex encoded bytes, e.g. "[6c 75 63 65 6e 65]"
    /// </summary>
    public override string ToString()
    {
        StringBuilder sb = new StringBuilder(2 + 3 * Length);
        sb.Append('[');
        int end = Offset + Length;
        for (int i = Offset; i < end; i++)
        {
            if (i > Offset)
            {
                sb.Append(' ');
            }

            sb.Append(Integer.ToHexString(Bytes[i] & 0xff));
        }

        sb.Append(']');
        return sb.ToString();
    }

    /// <summary>
    /// Unsigned byte order comparison
    /// </summary>
    public int CompareTo(BytesRef other)
    {
        return Arrays.CompareUnsigned(this.Bytes, this.Offset, this.Offset + this.Length, other.Bytes, other.Offset, other.Offset + other.Length);
    }

    /// <summary>
    /// <para>
    /// Creates a new BytesRef that points to a copy of the bytes from <c>other</c>
    /// </para>
    /// <para>
    /// The returned BytesRef will have a length of other.length and an offset of zero.
    /// </para>
    /// </summary>
    public static BytesRef DeepCopyOf(BytesRef other)
    {
        return new BytesRef(ArrayUtil.CopyOfSubArray(other.Bytes, other.Offset, other.Offset + other.Length), 0, other.Length);
    }

    /// <summary>
    /// Performs internal consistency checks. Always returns true (or throws IllegalStateException)
    /// </summary>
    public bool IsValid()
    {
        if (Bytes == null)
        {
            throw new InvalidOperationException("bytes is null");
        }

        if (Length < 0)
        {
            throw new InvalidOperationException("length is negative: " + Length);
        }

        if (Length > Bytes.Length)
        {
            throw new InvalidOperationException("length is out of bounds: " + Length + ",bytes.length=" + Bytes.Length);
        }

        if (Offset < 0)
        {
            throw new InvalidOperationException("offset is negative: " + Offset);
        }

        if (Offset > Bytes.Length)
        {
            throw new InvalidOperationException("offset out of bounds: " + Offset + ",bytes.length=" + Bytes.Length);
        }

        if (Offset + Length < 0)
        {
            throw new InvalidOperationException("offset+length is negative: offset=" + Offset + ",length=" + Length);
        }

        if (Offset + Length > Bytes.Length)
        {
            throw new InvalidOperationException("offset+length out of bounds: offset=" + Offset + ",length=" + Length + ",bytes.length=" + Bytes.Length);
        }

        return true;
    }

    /// <summary>
    /// Returns a shallow clone of this instance (the underlying bytes are <b>not</b> copied and will
    /// be shared by both the returned object and this object.
    /// </summary>
    /// <seealso cref="DeepCopyOf"/>
    object ICloneable.Clone()
    {
        return Clone();
    }
}
