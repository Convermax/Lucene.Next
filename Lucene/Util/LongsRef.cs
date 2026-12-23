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
public sealed class LongsRef : IComparable<LongsRef>, ICloneable
{
    /// <summary>
    /// An empty long array for convenience
    /// </summary>
    public static readonly long[] EMPTY_LONGS = new long[0];
    /// <summary>
    /// The contents of the LongsRef. Should never be {@code null}.
    /// </summary>
    public long[] longs;
    /// <summary>
    /// Offset of first valid long.
    /// </summary>
    public int offset;
    /// <summary>
    /// Length of used longs.
    /// </summary>
    public int length;
    /// <summary>
    /// Create a LongsRef with {@link #EMPTY_LONGS}
    /// </summary>
    public LongsRef()
    {
        longs = EMPTY_LONGS;
    }

    /// <summary>
    /// Create a LongsRef pointing to a new array of size <code>capacity</code>. Offset and length will
    /// both be zero.
    /// </summary>
    public LongsRef(int capacity)
    {
        longs = new long[capacity];
    }

    /// <summary>
    /// This instance will directly reference longs w/o making a copy. longs should not be null
    /// </summary>
    public LongsRef(long[] longs, int offset, int length)
    {
        this.longs = longs;
        this.offset = offset;
        this.length = length;
        if (Asserts.Enabled && !(IsValid()))
            throw new InvalidOperationException("IsValid()");
    }

    /// <summary>
    /// Returns a shallow clone of this instance (the underlying longs are <b>not</b> copied and will
    /// be shared by both the returned object and this object.
    /// </summary>
    /// <remarks>@see#deepCopyOf</remarks>
    public LongsRef Clone()
    {
        return new LongsRef(longs, offset, length);
    }

    public override int GetHashCode()
    {
        int prime = 31;
        int result = 0;
        long end = (long)(offset) + length;
        for (int i = offset; i < end; i++)
        {
            result = prime * result + (int)((longs[i] ^ (longs[i] >>> 32)));
        }

        return result;
    }

    public override bool Equals(object other)
    {
        if (other == null)
        {
            return false;
        }

        if (other is LongsRef lr)
        {
            return this.LongsEquals(lr);
        }

        return false;
    }

    public bool LongsEquals(LongsRef other)
    {
        return DummyArrays.Equals(this.longs, this.offset, this.offset + this.length, other.longs, other.offset, other.offset + other.length);
    }

    /// <summary>
    /// Signed int order comparison
    /// </summary>
    public int CompareTo(LongsRef other)
    {
        return DummyArrays.Compare(this.longs, this.offset, this.offset + this.length, other.longs, other.offset, other.offset + other.length);
    }

    public override string ToString()
    {
        StringBuilder sb = new StringBuilder();
        sb.Append('[');
        long end = (long)(offset) + length;
        for (int i = offset; i < end; i++)
        {
            if (i > offset)
            {
                sb.Append(' ');
            }

            sb.Append(LongUtils.ToHexString(longs[i]));
        }

        sb.Append(']');
        return sb.ToString();
    }

    /// <summary>
    /// Creates a new LongsRef that points to a copy of the longs from <code>other</code>
    /// 
    /// <p>The returned LongsRef will have a length of other.length and an offset of zero.
    /// </summary>
    public static LongsRef DeepCopyOf(LongsRef other)
    {
        return new LongsRef(ArrayUtil.CopyOfSubArray(other.longs, other.offset, other.offset + other.length), 0, other.length);
    }

    /// <summary>
    /// Performs internal consistency checks. Always returns true (or throws IllegalStateException)
    /// </summary>
    public bool IsValid()
    {
        if (longs == null)
        {
            throw new InvalidOperationException("longs is null");
        }

        if (length < 0)
        {
            throw new InvalidOperationException("length is negative: " + length);
        }

        if (length > longs.Length)
        {
            throw new InvalidOperationException("length is out of bounds: " + length + ",longs.length=" + longs.Length);
        }

        if (offset < 0)
        {
            throw new InvalidOperationException("offset is negative: " + offset);
        }

        if (offset > longs.Length)
        {
            throw new InvalidOperationException("offset out of bounds: " + offset + ",longs.length=" + longs.Length);
        }

        if (offset + length < 0)
        {
            throw new InvalidOperationException("offset+length is negative: offset=" + offset + ",length=" + length);
        }

        if (offset + length > longs.Length)
        {
            throw new InvalidOperationException("offset+length out of bounds: offset=" + offset + ",length=" + length + ",longs.length=" + longs.Length);
        }

        return true;
    }

    object System.ICloneable.Clone()
    {
        return Clone();
    }
}