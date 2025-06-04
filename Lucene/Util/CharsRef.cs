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
public sealed class CharsRef : IComparable<CharsRef>, ICharSequence, ICloneable
{
    /// <summary>
    /// An empty character array for convenience
    /// </summary>
    public static readonly char[] EMPTY_CHARS = new char[0];
    /// <summary>
    /// The contents of the CharsRef. Should never be {@code null}.
    /// </summary>
    public char[] chars;
    /// <summary>
    /// Offset of first valid character.
    /// </summary>
    public int offset;
    /// <summary>
    /// Length of used characters.
    /// </summary>
    public int length;
    /// <summary>
    /// Creates a new {@link CharsRef} initialized an empty array zero-length
    /// </summary>
    public CharsRef() : this(EMPTY_CHARS, 0, 0)
    {
    }

    /// <summary>
    /// Creates a new {@link CharsRef} initialized with an array of the given capacity
    /// </summary>
    public CharsRef(int capacity)
    {
        chars = new char[capacity];
    }

    /// <summary>
    /// Creates a new {@link CharsRef} initialized with the given array, offset and length
    /// </summary>
    public CharsRef(char[] chars, int offset, int length)
    {
        this.chars = chars;
        this.offset = offset;
        this.length = length;
        if (!(IsValid()))
            Trace.Fail("IsValid()");
    }

    /// <summary>
    /// Creates a new {@link CharsRef} initialized with the given Strings character array
    /// </summary>
    public CharsRef(string @string)
    {
        this.chars = @string.ToCharArray();
        this.offset = 0;
        this.length = chars.Length;
    }

    /// <summary>
    /// Returns a shallow clone of this instance (the underlying characters are <b>not</b> copied and
    /// will be shared by both the returned object and this object.
    /// </summary>
    /// <remarks>@see#deepCopyOf</remarks>
    public CharsRef Clone()
    {
        return new CharsRef(chars, offset, length);
    }

    public override int GetHashCode()
    {
        return StringHashCode(chars, offset, length);
    }

    /// <summary>
    /// </summary>
    /// <returns>the hash code of the given char sub-array, calculated by {@link String#hashCode()}
    ///     specification</returns>
    public static int StringHashCode(char[] chars, int offset, int length)
    {
        int end = offset + length;
        int result = 0;
        for (int i = offset; i < end; i++)
        {
            result = 31 * result + chars[i];
        }

        return result;
    }

    public override bool Equals(object other)
    {
        if (other == null)
        {
            return false;
        }

        if (other is CharsRef cr)
        {
            return this.CharsEquals(cr);
        }

        return false;
    }

    public bool CharsEquals(CharsRef other)
    {
        return DummyArrays.Equals(this.chars, this.offset, this.offset + this.length, other.chars, other.offset, other.offset + other.length);
    }

    /// <summary>
    /// Signed int order comparison
    /// </summary>
    public int CompareTo(CharsRef other)
    {
        return DummyArrays.Compare(this.chars, this.offset, this.offset + this.length, other.chars, other.offset, other.offset + other.length);
    }

    public override string ToString()
    {
        return new string (chars, offset, length);
    }

    public int Length()
    {
        return length;
    }

    public char CharAt(int index)
    {
        // NOTE: must do a real check here to meet the specs of CharSequence
        Objects.CheckIndex(index, length);
        return chars[offset + index];
    }

    public ICharSequence SubSequence(int start, int end)
    {
        // NOTE: must do a real check here to meet the specs of CharSequence
        Objects.CheckFromToIndex(start, end, length);
        return new CharsRef(chars, offset + start, end - start);
    }

    /// <summary>
    /// </summary>
    /// <remarks>@deprecatedThis comparator is only a transition mechanism</remarks>
    private static readonly IComparer<CharsRef> utf16SortedAsUTF8SortOrder = new UTF16SortedAsUTF8Comparator();

    public bool HasValue => throw new NotImplementedException();

    int ICharSequence.Length => throw new NotImplementedException();

    public char this[int index] => throw new NotImplementedException();

    /// <summary>
    /// </summary>
    /// <remarks>@deprecatedThis comparator is only a transition mechanism</remarks>
    [Obsolete("Obsolete")]
    public static IComparer<CharsRef> GetUTF16SortedAsUTF8Comparator()
    {
        return utf16SortedAsUTF8SortOrder;
    }

    /// <summary>
    /// </summary>
    /// <remarks>@deprecatedThis comparator is only a transition mechanism</remarks>
    [Obsolete("Obsolete")]
    private class UTF16SortedAsUTF8Comparator : IComparer<CharsRef>
    {
        // Only singleton
        internal UTF16SortedAsUTF8Comparator()
        {
        }

        public virtual int Compare(CharsRef a, CharsRef b)
        {
            int aEnd = a.offset + a.length;
            int bEnd = b.offset + b.length;
            int i = DummyArrays.Mismatch(a.chars, a.offset, aEnd, b.chars, b.offset, bEnd);
            if (i >= 0 && i < Math.Min(a.length, b.length))
            {
                char aChar = a.chars[a.offset + i];
                char bChar = b.chars[b.offset + i];
                /* aChar != bChar, fix up each one if they're both in or above the surrogate range, then compare them */
                if (aChar >= 0xd800 && bChar >= 0xd800)
                {
                    if (aChar >= 0xe000)
                    {
                        aChar -= unchecked((char)0x800);
                    }
                    else
                    {
                        aChar += unchecked((char)0x2000);
                    }

                    if (bChar >= 0xe000)
                    {
                        bChar -= unchecked((char)0x800);
                    }
                    else
                    {
                        bChar += unchecked((char)0x2000);
                    }
                }

                /* now aChar and bChar are in code point order */
                return (int)(aChar) - (int)(bChar); /* int must be 32 bits wide */
            }

            // One is a prefix of the other, or, they are equal:
            return a.length - b.length;
        }
    }

    /// <summary>
    /// Creates a new CharsRef that points to a copy of the chars from <code>other</code>
    /// 
    /// <p>The returned CharsRef will have a length of other.length and an offset of zero.
    /// </summary>
    public static CharsRef DeepCopyOf(CharsRef other)
    {
        return new CharsRef(ArrayUtil.CopyOfSubArray(other.chars, other.offset, other.offset + other.length), 0, other.length);
    }

    /// <summary>
    /// Performs internal consistency checks. Always returns true (or throws IllegalStateException)
    /// </summary>
    public bool IsValid()
    {
        if (chars == null)
        {
            throw new InvalidOperationException("chars is null");
        }

        if (length < 0)
        {
            throw new InvalidOperationException("length is negative: " + length);
        }

        if (length > chars.Length)
        {
            throw new InvalidOperationException("length is out of bounds: " + length + ",chars.length=" + chars.Length);
        }

        if (offset < 0)
        {
            throw new InvalidOperationException("offset is negative: " + offset);
        }

        if (offset > chars.Length)
        {
            throw new InvalidOperationException("offset out of bounds: " + offset + ",chars.length=" + chars.Length);
        }

        if (offset + length < 0)
        {
            throw new InvalidOperationException("offset+length is negative: offset=" + offset + ",length=" + length);
        }

        if (offset + length > chars.Length)
        {
            throw new InvalidOperationException("offset+length out of bounds: offset=" + offset + ",length=" + length + ",chars.length=" + chars.Length);
        }

        return true;
    }

    object System.ICloneable.Clone()
    {
        return Clone();
    }

    public ICharSequence Subsequence(int startIndex, int length)
    {
        return SubSequence(startIndex, startIndex + length);
    }
}