using System.Text;

namespace Lucene.Util;

/// <summary>
/// A builder for <see cref="CharsRef"/> instances.
/// </summary>
/// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
public class CharsRefBuilder
{
    private static readonly string NullString = "null";
    private readonly CharsRef @ref;
    /// <summary>
    /// Sole constructor.
    /// </summary>
    public CharsRefBuilder()
    {
        @ref = new CharsRef();
    }

    /// <summary>
    /// Return a reference to the chars of this builder.
    /// </summary>
    public virtual char[] Chars => @ref.Chars;

    /// <summary>
    /// Gets or sets the length.
    /// </summary>
    public virtual int Length
    {
        get => @ref.Length;
        set => this.@ref.Length = value;
    }

    /// <summary>
    /// Return the char at the given offset.
    /// </summary>
    public virtual char CharAt(int offset)
    {
        return @ref.Chars[offset];
    }

    /// <summary>
    /// Set a char.
    /// </summary>
    public virtual void SetCharAt(int offset, char b)
    {
        @ref.Chars[offset] = b;
    }

    /// <summary>
    /// Reset this builder to the empty state.
    /// </summary>
    public virtual void Clear()
    {
        @ref.Length = 0;
    }

    public virtual ReadOnlySpan<char> AsSpan() => @ref.AsSpan();

    public virtual CharsRefBuilder Append(ReadOnlySpan<char> value)
    {
        if (value.IsEmpty)
            return this;
        Grow(@ref.Length + value.Length);
        value.CopyTo(@ref.Chars.AsSpan(@ref.Length));
        @ref.Length += value.Length;
        return this;
    }

    public virtual CharsRefBuilder Append(char c)
    {
        Grow(@ref.Length + 1);
        SetCharAt(@ref.Length++, c);
        return this;
    }

    /// <summary>
    /// Copies the given <see cref="CharsRef"/> referenced content into this instance.
    /// </summary>
    public virtual void CopyChars(CharsRef other)
    {
        CopyChars(other.Chars, other.Offset, other.Length);
    }

    /// <summary>
    /// Used to grow the reference array.
    /// </summary>
    public virtual void Grow(int newLength)
    {
        if (@ref.Chars.Length < newLength)
        {
            @ref.Chars = ArrayUtil.Grow(@ref.Chars, newLength);
        }
    }

    /// <summary>
    /// Copy the provided bytes, interpreted as UTF-8 bytes.
    /// </summary>
    public virtual void CopyUTF8Bytes(byte[] bytes, int offset, int length)
    {
        Grow(length);
        @ref.Length = UnicodeUtil.UTF8toUTF16(bytes, offset, length, @ref.Chars);
    }

    /// <summary>
    /// Copy the provided bytes, interpreted as UTF-8 bytes.
    /// </summary>
    public virtual void CopyUTF8Bytes(BytesRef bytes)
    {
        CopyUTF8Bytes(bytes.Bytes, bytes.Offset, bytes.Length);
    }

    /// <summary>
    /// Copies the given array into this instance.
    /// </summary>
    public virtual void CopyChars(char[] otherChars, int otherOffset, int otherLength)
    {
        Grow(otherLength);
        Array.Copy(otherChars, otherOffset, @ref.Chars, 0, otherLength);
        @ref.Length = otherLength;
    }

    /// <summary>
    /// Appends the given array to this CharsRef
    /// </summary>
    public virtual CharsRefBuilder Append(char[] otherChars, int otherOffset, int otherLength)
    {
        int newLen = @ref.Length + otherLength;
        Grow(newLen);
        Array.Copy(otherChars, otherOffset, @ref.Chars, @ref.Length, otherLength);
        @ref.Length = newLen;
        return this;
    }

    /// <summary>
    /// Return a <see cref="CharsRef"/> that points to the internal content of this builder. Any update to
    /// the content of this builder might invalidate the provided <c>ref</c> and vice-versa.
    /// </summary>
    public virtual CharsRef Get()
    {
        if (Asserts.Enabled && !(@ref.Offset == 0))
            throw new InvalidOperationException("Modifying the offset of the returned ref is illegal");
        return @ref;
    }

    /// <summary>
    /// Build a new <see cref="CharsRef"/> that has the same content as this builder.
    /// </summary>
    public virtual CharsRef ToCharsRef()
    {
        return new CharsRef(ArrayUtil.CopyOfSubArray(@ref.Chars, 0, @ref.Length), 0, @ref.Length);
    }

    public override string ToString()
    {
        return Get().ToString();
    }

    public override bool Equals(object obj)
    {
        throw new NotSupportedException();
    }

    public override int GetHashCode()
    {
        throw new NotSupportedException();
    }

    public CharsRefBuilder Append(string? value)
    {
        if (value == null)
            return Append(NullString.AsSpan());
        return Append(value.AsSpan());
    }

    public CharsRefBuilder Append(string? value, int startIndex, int end)
    {
        if (value == null)
            return Append(NullString.AsSpan());
        return Append(value.AsSpan(startIndex, end - startIndex));
    }

    public CharsRefBuilder Append(StringBuilder? value)
    {
        if (value == null)
            return Append(NullString.AsSpan());
        int len = value.Length;
        Grow(@ref.Length + len);
        value.CopyTo(0, @ref.Chars, @ref.Length, len);
        @ref.Length += len;
        return this;
    }

    public CharsRefBuilder Append(StringBuilder? value, int start, int end)
    {
        if (value == null)
            return Append(NullString.AsSpan());
        Objects.CheckFromToIndex(start, end, value.Length);
        int len = end - start;
        Grow(@ref.Length + len);
        value.CopyTo(start, @ref.Chars, @ref.Length, len);
        @ref.Length += len;
        return this;
    }

    public CharsRefBuilder Append(char[]? value)
    {
        return value == null ? Append(NullString.AsSpan()) : Append(value, 0, value.Length);
    }
}
