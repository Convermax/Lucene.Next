namespace Lucene.Util;

/// <summary>
/// A builder for <see cref="IntsRef"/> instances.
/// </summary>
/// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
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
    public virtual int[] Ints => @ref.Ints;

    /// <summary>
    /// Gets or sets the length.
    /// </summary>
    public virtual int Length
    {
        get => @ref.Length;
        set => this.@ref.Length = value;
    }

    /// <summary>
    /// Empty this builder.
    /// </summary>
    public virtual void Clear()
    {
        Length = 0;
    }

    /// <summary>
    /// Return the int at the given offset.
    /// </summary>
    public virtual int IntAt(int offset)
    {
        return @ref.Ints[offset];
    }

    /// <summary>
    /// Set an int.
    /// </summary>
    public virtual void SetIntAt(int offset, int b)
    {
        @ref.Ints[offset] = b;
    }

    /// <summary>
    /// Append the provided int to this buffer.
    /// </summary>
    public virtual void Append(int i)
    {
        Grow(@ref.Length + 1);
        @ref.Ints[@ref.Length++] = i;
    }

    /// <summary>
    /// <para>
    /// Used to grow the reference array.
    /// </para>
    /// <para>
    /// In general this should not be used as it does not take the offset into account.
    /// </para>
    /// </summary>
    /// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
    public virtual void Grow(int newLength)
    {
        if (@ref.Ints.Length < newLength)
        {
            @ref.Ints = ArrayUtil.Grow(@ref.Ints, newLength);
        }
    }

    /// <summary>
    /// Grow the reference array without copying the origin data to the new array.
    /// </summary>
    public virtual void GrowNoCopy(int newLength)
    {
        @ref.Ints = ArrayUtil.GrowNoCopy(@ref.Ints, newLength);
    }

    /// <summary>
    /// Copies the given array into this instance.
    /// </summary>
    public virtual void CopyInts(int[] otherInts, int otherOffset, int otherLength)
    {
        GrowNoCopy(otherLength);
        Array.Copy(otherInts, otherOffset, @ref.Ints, 0, otherLength);
        @ref.Length = otherLength;
    }

    /// <summary>
    /// Copies the given array into this instance.
    /// </summary>
    public virtual void CopyInts(IntsRef ints)
    {
        CopyInts(ints.Ints, ints.Offset, ints.Length);
    }

    /// <summary>
    /// Copy the given UTF-8 bytes into this builder. Works as if the bytes were first converted from
    /// UTF-8 to UTF-32 and then copied into this builder.
    /// </summary>
    public virtual void CopyUTF8Bytes(BytesRef bytes)
    {
        GrowNoCopy(bytes.Length);
        @ref.Length = UnicodeUtil.UTF8toUTF32(bytes, @ref.Ints);
    }

    /// <summary>
    /// Return a <see cref="IntsRef"/> that points to the internal content of this builder. Any update to the
    /// content of this builder might invalidate the provided <c>ref</c> and vice-versa.
    /// </summary>
    public virtual IntsRef Get()
    {
        if (Asserts.Enabled && !(@ref.Offset == 0))
            throw new InvalidOperationException("Modifying the offset of the returned ref is illegal");
        return @ref;
    }

    /// <summary>
    /// Build a new <see cref="CharsRef"/> that has the same content as this builder.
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
