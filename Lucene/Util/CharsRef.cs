namespace Lucene.Util;

/// <summary>
/// Represents char[], as a slice (offset + length) into an existing char[]. The <c>Chars</c>
/// member should never be null; use <c>EmptyChars</c> if necessary.
/// </summary>
/// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
public sealed class CharsRef : IComparable<CharsRef>, ICharSequence, ICloneable
{
    /// <summary>
    /// An empty character array for convenience
    /// </summary>
    public static readonly char[] EmptyChars = new char[0];
    /// <summary>
    /// The contents of the CharsRef. Should never be <c>null</c>.
    /// </summary>
    public char[] Chars;
    /// <summary>
    /// Offset of first valid character.
    /// </summary>
    public int Offset;
    /// <summary>
    /// Length of used characters.
    /// </summary>
    public int Length;
    /// <summary>
    /// Creates a new <see cref="Lucene.Util.CharsRef"/> initialized an empty array zero-length
    /// </summary>
    public CharsRef() : this(EmptyChars, 0, 0)
    {
    }

    /// <summary>
    /// Creates a new <see cref="Lucene.Util.CharsRef"/> initialized with an array of the given capacity
    /// </summary>
    public CharsRef(int capacity)
    {
        Chars = new char[capacity];
    }

    /// <summary>
    /// Creates a new <see cref="Lucene.Util.CharsRef"/> initialized with the given array, offset and length
    /// </summary>
    public CharsRef(char[] chars, int offset, int length)
    {
        this.Chars = chars;
        this.Offset = offset;
        this.Length = length;
        if (Asserts.Enabled && !IsValid())
            throw new InvalidOperationException("IsValid()");
    }

    /// <summary>
    /// Creates a new <see cref="Lucene.Util.CharsRef"/> initialized with the given Strings character array
    /// </summary>
    public CharsRef(string @string)
    {
        this.Chars = @string.ToCharArray();
        this.Offset = 0;
        this.Length = Chars.Length;
    }

    /// <summary>
    /// Returns a shallow clone of this instance (the underlying characters are <b>not</b> copied and
    /// will be shared by both the returned object and this object.
    /// </summary>
    /// <seealso cref="DeepCopyOf"/>
    public CharsRef Clone()
    {
        return new CharsRef(Chars, Offset, Length);
    }

    public override int GetHashCode()
    {
        return StringHashCode(Chars, Offset, Length);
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
        return Arrays.Equals(this.Chars, this.Offset, this.Offset + this.Length, other.Chars, other.Offset, other.Offset + other.Length);
    }

    /// <summary>
    /// Signed int order comparison
    /// </summary>
    public int CompareTo(CharsRef other)
    {
        return Arrays.Compare(this.Chars, this.Offset, this.Offset + this.Length, other.Chars, other.Offset, other.Offset + other.Length);
    }

    public override string ToString()
    {
        return new string(Chars, Offset, Length);
    }

    public char CharAt(int index)
    {
        // NOTE: must do a real check here to meet the specs of CharSequence
        Objects.CheckIndex(index, Length);
        return Chars[Offset + index];
    }

    public ICharSequence SubSequence(int start, int end)
    {
        // NOTE: must do a real check here to meet the specs of CharSequence
        Objects.CheckFromToIndex(start, end, Length);
        return new CharsRef(Chars, Offset + start, end - start);
    }

    int ICharSequence.Length => Length;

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
        return new CharsRef(ArrayUtil.CopyOfSubArray(other.Chars, other.Offset, other.Offset + other.Length), 0, other.Length);
    }

    /// <summary>
    /// Performs internal consistency checks. Always returns true (or throws IllegalStateException)
    /// </summary>
    public bool IsValid()
    {
        if (Chars == null)
        {
            throw new InvalidOperationException("chars is null");
        }

        if (Length < 0)
        {
            throw new InvalidOperationException("length is negative: " + Length);
        }

        if (Length > Chars.Length)
        {
            throw new InvalidOperationException("length is out of bounds: " + Length + ",chars.length=" + Chars.Length);
        }

        if (Offset < 0)
        {
            throw new InvalidOperationException("offset is negative: " + Offset);
        }

        if (Offset > Chars.Length)
        {
            throw new InvalidOperationException("offset out of bounds: " + Offset + ",chars.length=" + Chars.Length);
        }

        if (Offset + Length < 0)
        {
            throw new InvalidOperationException("offset+length is negative: offset=" + Offset + ",length=" + Length);
        }

        if (Offset + Length > Chars.Length)
        {
            throw new InvalidOperationException("offset+length out of bounds: offset=" + Offset + ",length=" + Length + ",chars.length=" + Chars.Length);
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
