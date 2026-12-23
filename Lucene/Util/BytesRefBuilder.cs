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

namespace Lucene.Util;
public class BytesRefBuilder
{
    private readonly BytesRef @ref;
    /// <summary>
    /// Sole constructor.
    /// </summary>
    public BytesRefBuilder()
    {
        @ref = new BytesRef();
    }

    /// <summary>
    /// Return a reference to the bytes of this builder.
    /// </summary>
    public virtual byte[] Bytes()
    {
        return @ref.bytes;
    }

    /// <summary>
    /// Return the number of bytes in this buffer.
    /// </summary>
    public virtual int Length()
    {
        return @ref.length;
    }

    /// <summary>
    /// Set the length.
    /// </summary>
    public virtual void SetLength(int length)
    {
        this.@ref.length = length;
    }

    /// <summary>
    /// Return the byte at the given offset.
    /// </summary>
    public virtual byte ByteAt(int offset)
    {
        return @ref.bytes[offset];
    }

    /// <summary>
    /// Set a byte.
    /// </summary>
    public virtual void SetByteAt(int offset, byte b)
    {
        @ref.bytes[offset] = b;
    }

    /// <summary>
    /// Ensure that this builder can hold at least <code>capacity</code> bytes without resizing.
    /// </summary>
    public virtual void Grow(int capacity)
    {
        @ref.bytes = ArrayUtil.Grow(@ref.bytes, capacity);
    }

    /// <summary>
    /// Used to grow the builder without copying bytes. see {@link ArrayUtil#growNoCopy(byte[], int)}.
    /// </summary>
    public virtual void GrowNoCopy(int capacity)
    {
        @ref.bytes = ArrayUtil.GrowNoCopy(@ref.bytes, capacity);
    }

    /// <summary>
    /// Append a single byte to this builder.
    /// </summary>
    public virtual void Append(byte b)
    {
        Grow(@ref.length + 1);
        @ref.bytes[@ref.length++] = b;
    }

    /// <summary>
    /// Append the provided bytes to this builder.
    /// </summary>
    public virtual void Append(byte[] b, int off, int len)
    {
        Grow(@ref.length + len);
        Array.Copy(b, off, @ref.bytes, @ref.length, len);
        @ref.length += len;
    }

    /// <summary>
    /// Append the provided bytes to this builder.
    /// </summary>
    public virtual void Append(BytesRef @ref)
    {
        Append(@ref.bytes, @ref.offset, @ref.length);
    }

    /// <summary>
    /// Append the provided bytes to this builder.
    /// </summary>
    public virtual void Append(BytesRefBuilder builder)
    {
        Append(builder.Get());
    }

    /// <summary>
    /// Reset this builder to the empty state.
    /// </summary>
    public virtual void Clear()
    {
        SetLength(0);
    }

    /// <summary>
    /// Replace the content of this builder with the provided bytes. Equivalent to calling {@link
    /// #clear()} and then {@link #append(byte[], int, int)}.
    /// </summary>
    public virtual void CopyBytes(byte[] b, int off, int len)
    {
        if (Asserts.Enabled && !(@ref.offset == 0))
            throw new InvalidOperationException("@ref.offset==0");
        @ref.length = len;
        GrowNoCopy(len);
        Array.Copy(b, off, @ref.bytes, 0, len);
    }

    /// <summary>
    /// Replace the content of this builder with the provided bytes. Equivalent to calling {@link
    /// #clear()} and then {@link #append(BytesRef)}.
    /// </summary>
    public virtual void CopyBytes(BytesRef @ref)
    {
        CopyBytes(@ref.bytes, @ref.offset, @ref.length);
    }

    /// <summary>
    /// Replace the content of this builder with the provided bytes. Equivalent to calling {@link
    /// #clear()} and then {@link #append(BytesRefBuilder)}.
    /// </summary>
    public virtual void CopyBytes(BytesRefBuilder builder)
    {
        CopyBytes(builder.Get());
    }

    /// <summary>
    /// Replace the content of this buffer with UTF-8 encoded bytes that would represent the provided
    /// text.
    /// </summary>
    public virtual void CopyChars(ICharSequence text)
    {
        CopyChars(text, 0, text.Length);
    }

    /// <summary>
    /// Replace the content of this buffer with UTF-8 encoded bytes that would represent the provided
    /// text.
    /// </summary>
    public virtual void CopyChars(ICharSequence text, int off, int len)
    {
        GrowNoCopy(UnicodeUtil.MaxUTF8Length(len));
        @ref.length = UnicodeUtil.UTF16toUTF8(text, off, len, @ref.bytes);
    }

    /// <summary>
    /// Replace the content of this buffer with UTF-8 encoded bytes that would represent the provided
    /// text.
    /// </summary>
    public virtual void CopyChars(char[] text, int off, int len)
    {
        GrowNoCopy(UnicodeUtil.MaxUTF8Length(len));
        @ref.length = UnicodeUtil.UTF16toUTF8(text, off, len, @ref.bytes);
    }

    /// <summary>
    /// Return a {@link BytesRef} that points to the internal content of this builder. Any update to
    /// the content of this builder might invalidate the provided <code>ref</code> and vice-versa.
    /// </summary>
    public virtual BytesRef Get()
    {
        if (Asserts.Enabled && !(@ref.offset == 0))
            throw new InvalidOperationException("Modifying the offset of the returned ref is illegal");
        return @ref;
    }

    /// <summary>
    /// Build a new {@link BytesRef} that has the same content as this buffer.
    /// </summary>
    public virtual BytesRef ToBytesRef()
    {
        return new BytesRef(ArrayUtil.CopyOfSubArray(@ref.bytes, 0, @ref.length));
    }

    public override bool Equals(object obj)
    {
        throw new NotSupportedException();
    }

    public override int GetHashCode()
    {
        throw new NotSupportedException();
    }

    public override string ToString()
    {
        return this.Get().ToString();
    }
}