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
public class IntsRefBuilder
{
    private readonly IntsRef @ref;
    /// <summary>
    /// Sole constructor.
    /// </summary>
    public IntsRefBuilder()
    {
        @ref = new IntsRef();
    }

    /// <summary>
    /// Return a reference to the ints of this builder.
    /// </summary>
    public virtual int[] Ints()
    {
        return @ref.ints;
    }

    /// <summary>
    /// Return the number of ints in this buffer.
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
    /// Empty this builder.
    /// </summary>
    public virtual void Clear()
    {
        SetLength(0);
    }

    /// <summary>
    /// Return the int at the given offset.
    /// </summary>
    public virtual int IntAt(int offset)
    {
        return @ref.ints[offset];
    }

    /// <summary>
    /// Set an int.
    /// </summary>
    public virtual void SetIntAt(int offset, int b)
    {
        @ref.ints[offset] = b;
    }

    /// <summary>
    /// Append the provided int to this buffer.
    /// </summary>
    public virtual void Append(int i)
    {
        Grow(@ref.length + 1);
        @ref.ints[@ref.length++] = i;
    }

    /// <summary>
    /// Used to grow the reference array.
    /// 
    /// <p>In general this should not be used as it does not take the offset into account.
    /// </summary>
    /// <remarks>@lucene.internal</remarks>
    public virtual void Grow(int newLength)
    {
        @ref.ints = ArrayUtil.Grow(@ref.ints, newLength);
    }

    /// <summary>
    /// Grow the reference array without copying the origin data to the new array.
    /// </summary>
    public virtual void GrowNoCopy(int newLength)
    {
        @ref.ints = ArrayUtil.GrowNoCopy(@ref.ints, newLength);
    }

    /// <summary>
    /// Copies the given array into this instance.
    /// </summary>
    public virtual void CopyInts(int[] otherInts, int otherOffset, int otherLength)
    {
        GrowNoCopy(otherLength);
        Array.Copy(otherInts, otherOffset, @ref.ints, 0, otherLength);
        @ref.length = otherLength;
    }

    /// <summary>
    /// Copies the given array into this instance.
    /// </summary>
    public virtual void CopyInts(IntsRef ints)
    {
        CopyInts(ints.ints, ints.offset, ints.length);
    }

    /// <summary>
    /// Copy the given UTF-8 bytes into this builder. Works as if the bytes were first converted from
    /// UTF-8 to UTF-32 and then copied into this builder.
    /// </summary>
    public virtual void CopyUTF8Bytes(BytesRef bytes)
    {
        GrowNoCopy(bytes.length);
        @ref.length = UnicodeUtil.UTF8toUTF32(bytes, @ref.ints);
    }

    /// <summary>
    /// Return a {@link IntsRef} that points to the internal content of this builder. Any update to the
    /// content of this builder might invalidate the provided <code>ref</code> and vice-versa.
    /// </summary>
    public virtual IntsRef Get()
    {
        if (Asserts.Enabled && !(@ref.offset == 0))
            throw new InvalidOperationException("Modifying the offset of the returned ref is illegal");
        return @ref;
    }

    /// <summary>
    /// Build a new {@link CharsRef} that has the same content as this builder.
    /// </summary>
    public virtual IntsRef ToIntsRef()
    {
        return IntsRef.DeepCopyOf(Get());
    }

    public override bool Equals(object obj)
    {
        throw new NotSupportedException();
    }

    public override int GetHashCode()
    {
        throw new NotSupportedException();
    }
}