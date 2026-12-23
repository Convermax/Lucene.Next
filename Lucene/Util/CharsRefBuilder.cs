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
public class CharsRefBuilder : IAppendable
{
    private static readonly string NULL_STRING = "null";
    private readonly CharsRef @ref;
    /// <summary>
    /// Sole constructor.
    /// </summary>
    public CharsRefBuilder()
    {
        @ref = new CharsRef();
    }

    /// <summary>
    /// Return a reference to the chars of this builder.
    /// </summary>
    public virtual char[] Chars()
    {
        return @ref.chars;
    }

    /// <summary>
    /// Return the number of chars in this buffer.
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
    /// Return the char at the given offset.
    /// </summary>
    public virtual char CharAt(int offset)
    {
        return @ref.chars[offset];
    }

    /// <summary>
    /// Set a char.
    /// </summary>
    public virtual void SetCharAt(int offset, char b)
    {
        @ref.chars[offset] = b;
    }

    /// <summary>
    /// Reset this builder to the empty state.
    /// </summary>
    public virtual void Clear()
    {
        @ref.length = 0;
    }

    public virtual CharsRefBuilder Append(ICharSequence csq)
    {
        if (csq == null)
        {
            return Append(NULL_STRING);
        }

        return Append(csq, 0, csq.Length);
    }

    public virtual CharsRefBuilder Append(ICharSequence csq, int start, int end)
    {
        if (csq == null)
        {
            return Append(NULL_STRING);
        }

        Grow(@ref.length + end - start);
        for (int i = start; i < end; ++i)
        {
            SetCharAt(@ref.length++, csq.CharAt(i));
        }

        return this;
    }

    public virtual CharsRefBuilder Append(char c)
    {
        Grow(@ref.length + 1);
        SetCharAt(@ref.length++, c);
        return this;
    }

    /// <summary>
    /// Copies the given {@link CharsRef} referenced content into this instance.
    /// </summary>
    public virtual void CopyChars(CharsRef other)
    {
        CopyChars(other.chars, other.offset, other.length);
    }

    /// <summary>
    /// Used to grow the reference array.
    /// </summary>
    public virtual void Grow(int newLength)
    {
        @ref.chars = ArrayUtil.Grow(@ref.chars, newLength);
    }

    /// <summary>
    /// Copy the provided bytes, interpreted as UTF-8 bytes.
    /// </summary>
    public virtual void CopyUTF8Bytes(byte[] bytes, int offset, int length)
    {
        Grow(length);
        @ref.length = UnicodeUtil.UTF8toUTF16(bytes, offset, length, @ref.chars);
    }

    /// <summary>
    /// Copy the provided bytes, interpreted as UTF-8 bytes.
    /// </summary>
    public virtual void CopyUTF8Bytes(BytesRef bytes)
    {
        CopyUTF8Bytes(bytes.bytes, bytes.offset, bytes.length);
    }

    /// <summary>
    /// Copies the given array into this instance.
    /// </summary>
    public virtual void CopyChars(char[] otherChars, int otherOffset, int otherLength)
    {
        Grow(otherLength);
        Array.Copy(otherChars, otherOffset, @ref.chars, 0, otherLength);
        @ref.length = otherLength;
    }

    /// <summary>
    /// Appends the given array to this CharsRef
    /// </summary>
    public virtual J2N.Text.IAppendable Append(char[] otherChars, int otherOffset, int otherLength)
    {
        int newLen = @ref.length + otherLength;
        Grow(newLen);
        Array.Copy(otherChars, otherOffset, @ref.chars, @ref.length, otherLength);
        @ref.length = newLen;
        return this;
    }

    /// <summary>
    /// Return a {@link CharsRef} that points to the internal content of this builder. Any update to
    /// the content of this builder might invalidate the provided <code>ref</code> and vice-versa.
    /// </summary>
    public virtual CharsRef Get()
    {
        if (Asserts.Enabled && !(@ref.offset == 0))
            throw new InvalidOperationException("Modifying the offset of the returned ref is illegal");
        return @ref;
    }

    /// <summary>
    /// Build a new {@link CharsRef} that has the same content as this builder.
    /// </summary>
    public virtual CharsRef ToCharsRef()
    {
        return new CharsRef(ArrayUtil.CopyOfSubArray(@ref.chars, 0, @ref.length), 0, @ref.length);
    }

    public override string ToString()
    {
        return Get().ToString();
    }

    public override bool Equals(object obj)
    {
        throw new NotSupportedException();
    }

    public override int GetHashCode()
    {
        throw new NotSupportedException();
    }

    public CharsRefBuilder Append(string? value)
    {
        return this.Append(CharBuffer.Wrap(value));
    }


    public J2N.Text.IAppendable Append(string? value, int startIndex, int end)
    {
        return this.Append(CharBuffer.Wrap(value), startIndex, end);
    }

    public J2N.Text.IAppendable Append(System.Text.StringBuilder? value)
    {
        if (value == null)
            return Append(NULL_STRING);
        int len = value.Length;
        Grow(@ref.length + len);
        value.CopyTo(0, @ref.chars, @ref.length, len);
        @ref.length += len;
        return this;
    }

    public J2N.Text.IAppendable Append(System.Text.StringBuilder? value, int start, int end)
    {
        if (value == null)
            return Append(NULL_STRING);
        Objects.CheckFromToIndex(start, end, value.Length);
        int len = end - start;
        Grow(@ref.length + len);
        value.CopyTo(start, @ref.chars, @ref.length, len);
        @ref.length += len;
        return this;
    }

    public J2N.Text.IAppendable Append(char[]? value)
    {
        return value == null ? Append(NULL_STRING) : Append(value, 0, value.Length);
    }
    
    J2N.Text.IAppendable J2N.Text.IAppendable.Append(char value)
    {
        return Append(value);
    }

    J2N.Text.IAppendable J2N.Text.IAppendable.Append(char[]? value, int startIndex, int count)
    {
        return Append(value, startIndex, count);
    }

    IAppendable IAppendable.Append(string? value)
    {
        return Append(value);
    }

    IAppendable IAppendable.Append(ICharSequence? value, int startIndex, int count)
    {
        return Append(value, startIndex, count);
    }

    IAppendable IAppendable.Append(ICharSequence? value)
    {
        return Append(value);
    }
}