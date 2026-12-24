namespace Lucene.Util;

/// <summary>
/// Represents char[], as a slice (offset + length) into an existing char[]. The <c>Chars</c>
/// member should never be null; use <c>EMPTY_CHARS</c> if necessary.
/// </summary>
/// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
public sealed class CharsRef : IComparable<CharsRef>, ICharSequence, ICloneable
{
    /// <summary>
    /// An empty character array for convenience
    /// </summary>
    public static readonly char[] EMPTY_CHARS = new char[0];
    /// <summary>
    /// The contents of the CharsRef. Should never be <c>null</c>.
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
    /// Creates a new <see cref="Lucene.Util.CharsRef"/> initialized an empty array zero-length
    /// </summary>
    public CharsRef() : this(EMPTY_CHARS, 0, 0)
    {
    }

    /// <summary>
    /// Creates a new <see cref="Lucene.Util.CharsRef"/> initialized with an array of the given capacity
    /// </summary>
    public CharsRef(int capacity)
    {
        chars = new char[capacity];
    }

    /// <summary>
    /// Creates a new <see cref="Lucene.Util.CharsRef"/> initialized with the given array, offset and length
    /// </summary>
    public CharsRef(char[] chars, int offset, int length)
    {
        this.chars = chars;
        this.offset = offset;
        this.length = length;
        if (Asserts.Enabled && !IsValid())
            throw new InvalidOperationException("IsValid()");
    }

    /// <summary>
    /// Creates a new <see cref="Lucene.Util.CharsRef"/> initialized with the given Strings character array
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
    /// <seealso cref="DeepCopyOf"/>
    public CharsRef Clone()
    {
        return new CharsRef(chars, offset, length);
    }

    public override int GetHashCode()
    {
        return StringHashCode(chars, offset, length);
    }

    /// <returns>the hash code of the given char sub-array, calculated by <c>string.GetHashCode()</c>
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
        return Arrays.Equals(this.chars, this.offset, this.offset + this.length, other.chars, other.offset, other.offset + other.length);
    }

    /// <summary>
    /// Signed int order comparison
    /// </summary>
    public int CompareTo(CharsRef other)
    {
        return Arrays.Compare(this.chars, this.offset, this.offset + this.length, other.chars, other.offset, other.offset + other.length);
    }

    public override string ToString()
    {
        return new string(chars, offset, length);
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

    int ICharSequence.Length => Length();

    public char this[int index] => CharAt(index);

    /// <summary>
    /// <para>
    /// Creates a new CharsRef that points to a copy of the chars from <c>other</c>
    /// </para>
    /// <para>
    /// The returned CharsRef will have a length of other.length and an offset of zero.
    /// </para>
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

    /// <summary>
    /// Returns a shallow clone of this instance (the underlying characters are <b>not</b> copied and
    /// will be shared by both the returned object and this object.
    /// </summary>
    /// <seealso cref="DeepCopyOf"/>
    object ICloneable.Clone()
    {
        return Clone();
    }

    public ICharSequence Subsequence(int startIndex, int length)
    {
        return SubSequence(startIndex, startIndex + length);
    }
}
