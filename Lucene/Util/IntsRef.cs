using System.Text;

namespace Lucene.Util;

/// <summary>
/// Represents int[], as a slice (offset + length) into an existing int[]. The <c>Ints</c> member
/// should never be null; use <c>EmptyInts</c> if necessary.
/// </summary>
/// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
public sealed class IntsRef : IComparable<IntsRef>, ICloneable
{
    /// <summary>
    /// An empty integer array for convenience
    /// </summary>
    public static readonly int[] EmptyInts = new int[0];
    /// <summary>
    /// The contents of the IntsRef. Should never be <c>null</c>.
    /// </summary>
    public int[] Ints;
    /// <summary>
    /// Offset of first valid integer.
    /// </summary>
    public int Offset;
    /// <summary>
    /// Length of used ints.
    /// </summary>
    public int Length;
    /// <summary>
    /// Create a IntsRef with <see cref="EmptyInts"/>
    /// </summary>
    public IntsRef()
    {
        Ints = EmptyInts;
    }

    /// <summary>
    /// Create a IntsRef pointing to a new array of size <c>capacity</c>. Offset and length will
    /// both be zero.
    /// </summary>
    public IntsRef(int capacity)
    {
        Ints = new int[capacity];
    }

    /// <summary>
    /// This instance will directly reference ints w/o making a copy. ints should not be null.
    /// </summary>
    public IntsRef(int[] ints, int offset, int length)
    {
        this.Ints = ints;
        this.Offset = offset;
        this.Length = length;
        if (Asserts.Enabled && !IsValid())
            throw new InvalidOperationException("IsValid()");
    }

    /// <summary>
    /// Returns a shallow clone of this instance (the underlying ints are <b>not</b> copied and will be
    /// shared by both the returned object and this object.
    /// </summary>
    /// <seealso cref="DeepCopyOf"/>
    public IntsRef Clone()
    {
        return new IntsRef(Ints, Offset, Length);
    }

    public override int GetHashCode()
    {
        int prime = 31;
        int result = 0;
        int end = Offset + Length;
        for (int i = Offset; i < end; i++)
        {
            result = prime * result + Ints[i];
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
        return Arrays.Equals(this.Ints, this.Offset, this.Offset + this.Length, other.Ints, other.Offset, other.Offset + other.Length);
    }

    /// <summary>
    /// Signed int order comparison
    /// </summary>
    public int CompareTo(IntsRef other)
    {
        return Arrays.Compare(this.Ints, this.Offset, this.Offset + this.Length, other.Ints, other.Offset, other.Offset + other.Length);
    }

    public override string ToString()
    {
        StringBuilder sb = new StringBuilder();
        sb.Append('[');
        int end = Offset + Length;
        for (int i = Offset; i < end; i++)
        {
            if (i > Offset)
            {
                sb.Append(' ');
            }

            sb.Append(Integer.ToHexString(Ints[i]));
        }

        sb.Append(']');
        return sb.ToString();
    }

    /// <summary>
    /// <para>
    /// Creates a new IntsRef that points to a copy of the ints from <c>other</c>
    /// </para>
    /// <para>
    /// The returned IntsRef will have a length of other.length and an offset of zero.
    /// </para>
    /// </summary>
    public static IntsRef DeepCopyOf(IntsRef other)
    {
        return new IntsRef(ArrayUtil.CopyOfSubArray(other.Ints, other.Offset, other.Offset + other.Length), 0, other.Length);
    }

    /// <summary>
    /// Performs internal consistency checks. Always returns true (or throws IllegalStateException)
    /// </summary>
    public bool IsValid()
    {
        if (Ints == null)
        {
            throw new InvalidOperationException("ints is null");
        }

        if (Length < 0)
        {
            throw new InvalidOperationException("length is negative: " + Length);
        }

        if (Length > Ints.Length)
        {
            throw new InvalidOperationException("length is out of bounds: " + Length + ",ints.length=" + Ints.Length);
        }

        if (Offset < 0)
        {
            throw new InvalidOperationException("offset is negative: " + Offset);
        }

        if (Offset > Ints.Length)
        {
            throw new InvalidOperationException("offset out of bounds: " + Offset + ",ints.length=" + Ints.Length);
        }

        if (Offset + Length < 0)
        {
            throw new InvalidOperationException("offset+length is negative: offset=" + Offset + ",length=" + Length);
        }

        if (Offset + Length > Ints.Length)
        {
            throw new InvalidOperationException("offset+length out of bounds: offset=" + Offset + ",length=" + Length + ",ints.length=" + Ints.Length);
        }

        return true;
    }

    /// <summary>
    /// Returns a shallow clone of this instance (the underlying ints are <b>not</b> copied and will be
    /// shared by both the returned object and this object.
    /// </summary>
    /// <seealso cref="DeepCopyOf"/>
    object ICloneable.Clone()
    {
        return Clone();
    }
}
