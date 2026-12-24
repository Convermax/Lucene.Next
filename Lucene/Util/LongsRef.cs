using System.Text;

namespace Lucene.Util;

/// <summary>
/// Represents long[], as a slice (offset + length) into an existing long[]. The <c>Longs</c>
/// member should never be null; use <c>EMPTY_LONGS</c> if necessary.
/// </summary>
/// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
public sealed class LongsRef : IComparable<LongsRef>, ICloneable
{
    /// <summary>
    /// An empty long array for convenience
    /// </summary>
    public static readonly long[] EMPTY_LONGS = new long[0];
    /// <summary>
    /// The contents of the LongsRef. Should never be <c>null</c>.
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
    /// Create a LongsRef with <see cref="EMPTY_LONGS"/>
    /// </summary>
    public LongsRef()
    {
        longs = EMPTY_LONGS;
    }

    /// <summary>
    /// Create a LongsRef pointing to a new array of size <c>capacity</c>. Offset and length will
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
        return new LongsRef(longs, offset, length);
    }

    public override int GetHashCode()
    {
        int prime = 31;
        int result = 0;
        long end = (long)offset + length;
        for (int i = offset; i < end; i++)
        {
            result = prime * result + (int)(longs[i] ^ (longs[i] >>> 32));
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
        return Arrays.Equals(this.longs, this.offset, this.offset + this.length, other.longs, other.offset, other.offset + other.length);
    }

    /// <summary>
    /// Signed int order comparison
    /// </summary>
    public int CompareTo(LongsRef other)
    {
        return Arrays.Compare(this.longs, this.offset, this.offset + this.length, other.longs, other.offset, other.offset + other.length);
    }

    public override string ToString()
    {
        StringBuilder sb = new StringBuilder();
        sb.Append('[');
        long end = (long)offset + length;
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
    /// <para>
    /// Creates a new LongsRef that points to a copy of the longs from <c>other</c>
    /// </para>
    /// <para>
    /// The returned LongsRef will have a length of other.length and an offset of zero.
    /// </para>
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
