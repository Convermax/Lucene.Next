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
public sealed class IntsRef : IComparable<IntsRef>, ICloneable
{
    /// <summary>
    /// An empty integer array for convenience
    /// </summary>
    public static readonly int[] EMPTY_INTS = new int[0];
    /// <summary>
    /// The contents of the IntsRef. Should never be {@code null}.
    /// </summary>
    public int[] ints;
    /// <summary>
    /// Offset of first valid integer.
    /// </summary>
    public int offset;
    /// <summary>
    /// Length of used ints.
    /// </summary>
    public int length;
    /// <summary>
    /// Create a IntsRef with {@link #EMPTY_INTS}
    /// </summary>
    public IntsRef()
    {
        ints = EMPTY_INTS;
    }

    /// <summary>
    /// Create a IntsRef pointing to a new array of size <code>capacity</code>. Offset and length will
    /// both be zero.
    /// </summary>
    public IntsRef(int capacity)
    {
        ints = new int[capacity];
    }

    /// <summary>
    /// This instance will directly reference ints w/o making a copy. ints should not be null.
    /// </summary>
    public IntsRef(int[] ints, int offset, int length)
    {
        this.ints = ints;
        this.offset = offset;
        this.length = length;
        if (Asserts.Enabled && !(IsValid()))
            throw new InvalidOperationException("IsValid()");
    }

    /// <summary>
    /// Returns a shallow clone of this instance (the underlying ints are <b>not</b> copied and will be
    /// shared by both the returned object and this object.
    /// </summary>
    /// <remarks>@see#deepCopyOf</remarks>
    public IntsRef Clone()
    {
        return new IntsRef(ints, offset, length);
    }

    public override int GetHashCode()
    {
        int prime = 31;
        int result = 0;
        int end = offset + length;
        for (int i = offset; i < end; i++)
        {
            result = prime * result + ints[i];
        }

        return result;
    }

    public override bool Equals(object other)
    {
        if (other == null)
        {
            return false;
        }

        if (other is IntsRef ir)
        {
            return this.IntsEquals(ir);
        }

        return false;
    }

    public bool IntsEquals(IntsRef other)
    {
        return DummyArrays.Equals(this.ints, this.offset, this.offset + this.length, other.ints, other.offset, other.offset + other.length);
    }

    /// <summary>
    /// Signed int order comparison
    /// </summary>
    public int CompareTo(IntsRef other)
    {
        return DummyArrays.Compare(this.ints, this.offset, this.offset + this.length, other.ints, other.offset, other.offset + other.length);
    }

    public override string ToString()
    {
        StringBuilder sb = new StringBuilder();
        sb.Append('[');
        int end = offset + length;
        for (int i = offset; i < end; i++)
        {
            if (i > offset)
            {
                sb.Append(' ');
            }

            sb.Append(Integer.ToHexString(ints[i]));
        }

        sb.Append(']');
        return sb.ToString();
    }

    /// <summary>
    /// Creates a new IntsRef that points to a copy of the ints from <code>other</code>
    /// 
    /// <p>The returned IntsRef will have a length of other.length and an offset of zero.
    /// </summary>
    public static IntsRef DeepCopyOf(IntsRef other)
    {
        return new IntsRef(ArrayUtil.CopyOfSubArray(other.ints, other.offset, other.offset + other.length), 0, other.length);
    }

    /// <summary>
    /// Performs internal consistency checks. Always returns true (or throws IllegalStateException)
    /// </summary>
    public bool IsValid()
    {
        if (ints == null)
        {
            throw new InvalidOperationException("ints is null");
        }

        if (length < 0)
        {
            throw new InvalidOperationException("length is negative: " + length);
        }

        if (length > ints.Length)
        {
            throw new InvalidOperationException("length is out of bounds: " + length + ",ints.length=" + ints.Length);
        }

        if (offset < 0)
        {
            throw new InvalidOperationException("offset is negative: " + offset);
        }

        if (offset > ints.Length)
        {
            throw new InvalidOperationException("offset out of bounds: " + offset + ",ints.length=" + ints.Length);
        }

        if (offset + length < 0)
        {
            throw new InvalidOperationException("offset+length is negative: offset=" + offset + ",length=" + length);
        }

        if (offset + length > ints.Length)
        {
            throw new InvalidOperationException("offset+length out of bounds: offset=" + offset + ",length=" + length + ",ints.length=" + ints.Length);
        }

        return true;
    }

    object System.ICloneable.Clone()
    {
        return Clone();
    }
}