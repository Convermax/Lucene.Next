using System.Text;

namespace Lucene.Util;

/// <summary>
/// Represents long[], as a slice (offset + length) into an existing long[]. The <c>Longs</c>
/// member should never be null; use <c>EmptyLongs</c> if necessary.
/// </summary>
/// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
public sealed class LongsRef : IComparable<LongsRef>, ICloneable
{
    /// <summary>
    /// An empty long array for convenience
    /// </summary>
    public static readonly long[] EmptyLongs = new long[0];
    /// <summary>
    /// The contents of the LongsRef. Should never be <c>null</c>.
    /// </summary>
    public long[] Longs;
    /// <summary>
    /// Offset of first valid long.
    /// </summary>
    public int Offset;
    /// <summary>
    /// Length of used longs.
    /// </summary>
    public int Length;
    /// <summary>
    /// Create a LongsRef with <see cref="EmptyLongs"/>
    /// </summary>
    public LongsRef()
    {
        Longs = EmptyLongs;
    }

    /// <summary>
    /// Create a LongsRef pointing to a new array of size <c>capacity</c>. Offset and length will
    /// both be zero.
    /// </summary>
    public LongsRef(int capacity)
    {
        Longs = new long[capacity];
    }

    /// <summary>
    /// This instance will directly reference longs w/o making a copy. longs should not be null
    /// </summary>
    public LongsRef(long[] longs, int offset, int length)
    {
        this.Longs = longs;
        this.Offset = offset;
        this.Length = length;
        if (Asserts.Enabled && !IsValid())
            throw new InvalidOperationException("IsValid()");
    }

    /// <summary>
    /// Returns a shallow clone of this instance (the underlying longs are <b>not</b> copied and will
    /// be shared by both the returned object and this object.
    /// </summary>
    /// <seealso cref="DeepCopyOf"/>
    public LongsRef Clone()
    {
        return new LongsRef(Longs, Offset, Length);
    }

    public override int GetHashCode()
    {
        int prime = 31;
        int result = 0;
        long end = (long)Offset + Length;
        for (int i = Offset; i < end; i++)
        {
            result = prime * result + (int)(Longs[i] ^ (Longs[i] >>> 32));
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
        return Arrays.Equals(this.Longs, this.Offset, this.Offset + this.Length, other.Longs, other.Offset, other.Offset + other.Length);
    }

    /// <summary>
    /// Signed int order comparison
    /// </summary>
    public int CompareTo(LongsRef other)
    {
        return Arrays.Compare(this.Longs, this.Offset, this.Offset + this.Length, other.Longs, other.Offset, other.Offset + other.Length);
    }

    public override string ToString()
    {
        StringBuilder sb = new StringBuilder();
        sb.Append('[');
        long end = (long)Offset + Length;
        for (int i = Offset; i < end; i++)
        {
            if (i > Offset)
            {
                sb.Append(' ');
            }

            sb.Append(LongUtils.ToHexString(Longs[i]));
        }

        sb.Append(']');
        return sb.ToString();
    }

    /// <summary>
    /// <para>
    /// Creates a new LongsRef that points to a copy of the longs from <c>other</c>
    /// </para>
    /// <para>
    /// The returned LongsRef will have a length of other.length and an offset of zero.
    /// </para>
    /// </summary>
    public static LongsRef DeepCopyOf(LongsRef other)
    {
        return new LongsRef(ArrayUtil.CopyOfSubArray(other.Longs, other.Offset, other.Offset + other.Length), 0, other.Length);
    }

    /// <summary>
    /// Performs internal consistency checks. Always returns true (or throws IllegalStateException)
    /// </summary>
    public bool IsValid()
    {
        if (Longs == null)
        {
            throw new InvalidOperationException("longs is null");
        }

        if (Length < 0)
        {
            throw new InvalidOperationException("length is negative: " + Length);
        }

        if (Length > Longs.Length)
        {
            throw new InvalidOperationException("length is out of bounds: " + Length + ",longs.length=" + Longs.Length);
        }

        if (Offset < 0)
        {
            throw new InvalidOperationException("offset is negative: " + Offset);
        }

        if (Offset > Longs.Length)
        {
            throw new InvalidOperationException("offset out of bounds: " + Offset + ",longs.length=" + Longs.Length);
        }

        if (Offset + Length < 0)
        {
            throw new InvalidOperationException("offset+length is negative: offset=" + Offset + ",length=" + Length);
        }

        if (Offset + Length > Longs.Length)
        {
            throw new InvalidOperationException("offset+length out of bounds: offset=" + Offset + ",length=" + Length + ",longs.length=" + Longs.Length);
        }

        return true;
    }

    /// <summary>
    /// Returns a shallow clone of this instance (the underlying longs are <b>not</b> copied and will
    /// be shared by both the returned object and this object.
    /// </summary>
    /// <seealso cref="DeepCopyOf"/>
    object ICloneable.Clone()
    {
        return Clone();
    }
}
