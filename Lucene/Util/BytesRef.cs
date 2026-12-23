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

namespace Lucene.Util;
public sealed class BytesRef : IComparable<BytesRef>, ICloneable
{
    /// <summary>
    /// An empty byte array for convenience
    /// </summary>
    public static readonly byte[] EMPTY_BYTES = new byte[0];
    /// <summary>
    /// The contents of the BytesRef. Should never be {@code null}.
    /// </summary>
    public byte[] bytes;
    /// <summary>
    /// Offset of first valid byte.
    /// </summary>
    public int offset;
    /// <summary>
    /// Length of used bytes.
    /// </summary>
    public int length;
    /// <summary>
    /// Create a BytesRef with {@link #EMPTY_BYTES}
    /// </summary>
    public BytesRef() : this(EMPTY_BYTES)
    {
    }

    /// <summary>
    /// This instance will directly reference bytes w/o making a copy. bytes should not be null.
    /// </summary>
    public BytesRef(byte[] bytes, int offset, int length)
    {
        this.bytes = bytes;
        this.offset = offset;
        this.length = length;
        if (Asserts.Enabled && !(IsValid()))
            throw new InvalidOperationException("IsValid()");
    }

    /// <summary>
    /// This instance will directly reference bytes w/o making a copy. bytes should not be null
    /// </summary>
    public BytesRef(byte[] bytes) : this(bytes, 0, bytes.Length)
    {
    } /// <summary>
      /// This instance will directly reference bytes w/o making a copy. bytes should not be null
      /// </summary>
    public BytesRef(string str) : this(Encoding.UTF8.GetBytes(str))
    {
    }


    /// <summary>
    /// Create a BytesRef pointing to a new array of size <code>capacity</code>. Offset and length will
    /// both be zero.
    /// </summary>
    public BytesRef(int capacity)
    {
        this.bytes = capacity == 0 ? EMPTY_BYTES : new byte[capacity];
    }

    /// <summary>
    /// Initialize the byte[] from the UTF8 bytes for the provided String.
    /// </summary>
    /// <param name = "text">This must be well-formed unicode text, with no unpaired surrogates.</param>
    public BytesRef(ICharSequence text) : this(UnicodeUtil.MaxUTF8Length(text.Length))
    {
        length = UnicodeUtil.UTF16toUTF8(text, 0, text.Length, bytes);
    }

    /// <summary>
    /// Expert: compares the bytes against another BytesRef, returning true if the bytes are equal.
    /// </summary>
    /// <param name = "other">Another BytesRef, should not be null.</param>
    /// <remarks>@lucene.internal</remarks>
    public bool BytesEquals(BytesRef other)
    {
        return DummyArrays.Equals(this.bytes, this.offset, this.offset + this.length, other.bytes, other.offset, other.offset + other.length);
    }

    /// <summary>
    /// Returns a shallow clone of this instance (the underlying bytes are <b>not</b> copied and will
    /// be shared by both the returned object and this object.
    /// </summary>
    /// <remarks>@see#deepCopyOf</remarks>
    public BytesRef Clone()
    {
        return new BytesRef(bytes, offset, length);
    }

    /// <summary>
    /// Calculates the hash code as required by TermsHash during indexing.
    /// 
    /// <p>This is currently implemented as MurmurHash3 (32 bit), using the seed from {@link
    /// StringHelper#GOOD_FAST_HASH_SEED}, but is subject to change from release to release.
    /// </summary>
    public override int GetHashCode()
    {
        return StringHelper.Murmurhash3_x86_32(this, StringHelper.GOOD_FAST_HASH_SEED);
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
    /// Interprets stored bytes as UTF-8 bytes, returning the resulting string. May throw an {@link
    /// AssertionError} or a {@link RuntimeException} if the data is not well-formed UTF-8.
    /// </summary>
    public string Utf8ToString()
    {
        char[] @ref = ArrayPool<char>.Shared.Rent(length);
        int len = UnicodeUtil.UTF8toUTF16(bytes, offset, length, @ref);
        string result = new string (@ref, 0, len);
        ArrayPool<char>.Shared.Return(@ref, true);
        return result;
    }

    /// <summary>
    /// Returns hex encoded bytes, e.g. "[6c 75 63 65 6e 65]"
    /// </summary>
    public override string ToString()
    {
        StringBuilder sb = new StringBuilder(2 + 3 * length);
        sb.Append('[');
        int end = offset + length;
        for (int i = offset; i < end; i++)
        {
            if (i > offset)
            {
                sb.Append(' ');
            }

            sb.Append(Integer.ToHexString(bytes[i] & 0xff));
        }

        sb.Append(']');
        return sb.ToString();
    }

    /// <summary>
    /// Unsigned byte order comparison
    /// </summary>
    public int CompareTo(BytesRef other)
    {
        return DummyArrays.CompareUnsigned(this.bytes, this.offset, this.offset + this.length, other.bytes, other.offset, other.offset + other.length);
    }

    /// <summary>
    /// Creates a new BytesRef that points to a copy of the bytes from <code>other</code>
    /// 
    /// <p>The returned BytesRef will have a length of other.length and an offset of zero.
    /// </summary>
    public static BytesRef DeepCopyOf(BytesRef other)
    {
        return new BytesRef(ArrayUtil.CopyOfSubArray(other.bytes, other.offset, other.offset + other.length), 0, other.length);
    }

    /// <summary>
    /// Performs internal consistency checks. Always returns true (or throws IllegalStateException)
    /// </summary>
    public bool IsValid()
    {
        if (bytes == null)
        {
            throw new InvalidOperationException("bytes is null");
        }

        if (length < 0)
        {
            throw new InvalidOperationException("length is negative: " + length);
        }

        if (length > bytes.Length)
        {
            throw new InvalidOperationException("length is out of bounds: " + length + ",bytes.length=" + bytes.Length);
        }

        if (offset < 0)
        {
            throw new InvalidOperationException("offset is negative: " + offset);
        }

        if (offset > bytes.Length)
        {
            throw new InvalidOperationException("offset out of bounds: " + offset + ",bytes.length=" + bytes.Length);
        }

        if (offset + length < 0)
        {
            throw new InvalidOperationException("offset+length is negative: offset=" + offset + ",length=" + length);
        }

        if (offset + length > bytes.Length)
        {
            throw new InvalidOperationException("offset+length out of bounds: offset=" + offset + ",length=" + length + ",bytes.length=" + bytes.Length);
        }

        return true;
    }

    object System.ICloneable.Clone()
    {
        return Clone();
    }
}