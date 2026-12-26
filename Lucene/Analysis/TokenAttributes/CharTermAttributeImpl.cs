using System.Text;
using Lucene.Util;

namespace Lucene.Analysis.TokenAttributes;

/// <summary>
/// Default implementation of <see cref="ICharTermAttribute"/>.
/// </summary>
public class CharTermAttribute : AttributeImpl, ICharTermAttribute, ITermToBytesRefAttribute
{
    private static readonly int MinBufferSize = 10;
    private char[] termBuffer = new char[ArrayUtil.Oversize(MinBufferSize, sizeof(char))];
    private int termLength = 0;
    /// <summary>
    /// May be used by subclasses to convert to different charsets / encodings for implementing <see cref="BytesRef"/>.
    /// </summary>
    protected BytesRefBuilder builder = new BytesRefBuilder();

    public char this[int index] => CharAt(index);

    public virtual ReadOnlySpan<char> Span => termBuffer.AsSpan(0, termLength);

    /// <summary>
    /// Initialize this attribute with empty term text
    /// </summary>
    public CharTermAttribute()
    {
    }

    public virtual void CopyBuffer(char[] buffer, int offset, int length)
    {
        GrowTermBuffer(length);
        Array.Copy(buffer, offset, termBuffer, 0, length);
        termLength = length;
    }

    public virtual char[] Buffer => termBuffer;

    public virtual char[] ResizeBuffer(int newSize)
    {
        if (termBuffer.Length < newSize)
        {
            // Not big enough; create a new array with slight
            // over allocation and preserve content
            char[] newCharBuffer = new char[ArrayUtil.Oversize(newSize, sizeof(char))];
            Array.Copy(termBuffer, 0, newCharBuffer, 0, termBuffer.Length);
            termBuffer = newCharBuffer;
        }

        return termBuffer;
    }

    private void GrowTermBuffer(int newSize)
    {
        if (termBuffer.Length < newSize)
        {
            // Not big enough; create a new array with slight
            // over allocation:
            termBuffer = new char[ArrayUtil.Oversize(newSize, sizeof(char))];
        }
    }

    public virtual ICharTermAttribute SetLength(int length)
    {
        Objects.CheckFromIndexSize(0, length, termBuffer.Length);
        termLength = length;
        return this;
    }

    public virtual ICharTermAttribute SetEmpty()
    {
        termLength = 0;
        return this;
    }

    public virtual BytesRef BytesRef
    {
        get
        {
            builder.CopyChars(termBuffer, 0, termLength);
            return builder.Get();
        }
    }

    // *** CharSequence interface ***
    public virtual int Length => termLength;

    public virtual char CharAt(int index)
    {
        Objects.CheckIndex(index, termLength);
        return termBuffer[index];
    }

    public virtual string SubSequence(int start, int end)
    {
        Objects.CheckFromToIndex(start, end, termLength);
        return new string(termBuffer, start, end - start);
    }

    public virtual ICharTermAttribute Append(ReadOnlySpan<char> value)
    {
        if (value.IsEmpty)
            return this;
        value.CopyTo(ResizeBuffer(termLength + value.Length).AsSpan(termLength));
        termLength += value.Length;
        return this;
    }

    public virtual ICharTermAttribute Append(char c)
    {
        ResizeBuffer(termLength + 1)[termLength++] = c;
        return this;
    }

    public virtual ICharTermAttribute Append(string s)
    {
        if (s == null)
            return AppendNull();
        int len = s.Length;
        s.GetChars(0, len, ResizeBuffer(termLength + len), termLength);
        termLength += len;
        return this;
    }

    public virtual ICharTermAttribute Append(StringBuilder s)
    {
        if (s == null)
            return AppendNull();
        int len = s.Length;
        s.GetChars(0, len, ResizeBuffer(termLength + len), termLength);
        termLength += len;
        return this;
    }

    public virtual ICharTermAttribute Append(ICharTermAttribute ta)
    {
        if (ta == null)
            return AppendNull();
        int len = ta.Length;
        Array.Copy(ta.Buffer, 0, ResizeBuffer(termLength + len), termLength, len);
        termLength += len;
        return this;
    }

    private ICharTermAttribute AppendNull()
    {
        ResizeBuffer(termLength + 4);
        termBuffer[termLength++] = 'n';
        termBuffer[termLength++] = 'u';
        termBuffer[termLength++] = 'l';
        termBuffer[termLength++] = 'l';
        return this;
    }

    public override int GetHashCode()
    {
        int code = termLength;
        code = code * 31 + ArrayUtil.GetHashCode(termBuffer, 0, termLength);
        return code;
    }

    public override void Clear()
    {
        termLength = 0;
    }

    public override CharTermAttribute Clone()
    {
        CharTermAttribute t = (CharTermAttribute)base.Clone();
        // Do a deep clone
        t.termBuffer = new char[this.termLength];
        Array.Copy(this.termBuffer, 0, t.termBuffer, 0, this.termLength);
        t.builder = new BytesRefBuilder();
        return t;
    }

    public override bool Equals(object other)
    {
        if (other == this)
        {
            return true;
        }

        if (other is CharTermAttribute o)
        {
            if (termLength != o.termLength)
                return false;
            for (int i = 0; i < termLength; i++)
            {
                if (termBuffer[i] != o.termBuffer[i])
                {
                    return false;
                }
            }

            return true;
        }

        return false;
    }

    /// <summary>
    /// Returns solely the term text.
    /// </summary>
    public override string ToString()
    {
        return new string(termBuffer, 0, termLength);
    }

    public override void ReflectWith(AttributeReflector reflector)
    {
        reflector(typeof(ICharTermAttribute), "term", ToString());
        reflector(typeof(ITermToBytesRefAttribute), "bytes", BytesRef);
    }

    public override void CopyTo(AttributeImpl target)
    {
        ICharTermAttribute t = (ICharTermAttribute)target;
        t.CopyBuffer(termBuffer, 0, termLength);
    }

    public virtual ICharTermAttribute Append(string? value, int start, int end)
    {
        if (value == null)
        {
            Objects.CheckFromToIndex(start, end, 4);
            return Append("null".AsSpan(start, end - start));
        }
        Objects.CheckFromToIndex(start, end, value.Length);
        int len = end - start;
        if (len == 0)
            return this;
        value.CopyTo(start, ResizeBuffer(termLength + len), termLength, len);
        termLength += len;
        return this;
    }

    public virtual ICharTermAttribute Append(StringBuilder? value, int start, int end)
    {
        if (value == null)
        {
            Objects.CheckFromToIndex(start, end, 4);
            return Append("null".AsSpan(start, end - start));
        }
        Objects.CheckFromToIndex(start, end, value.Length);
        int len = end - start;
        if (len == 0)
            return this;
        value.CopyTo(start, ResizeBuffer(termLength + len), termLength, len);
        termLength += len;
        return this;
    }

    public virtual ICharTermAttribute Append(char[]? value)
    {
        if (value == null)
            return AppendNull();
        return Append(value, 0, value.Length);
    }

    public virtual ICharTermAttribute Append(char[]? value, int startIndex, int count)
    {
        if (value == null)
            return AppendNull();
        Objects.CheckFromIndexSize(startIndex, count, value.Length);
        if (count == 0)
            return this;
        Array.Copy(value, startIndex, ResizeBuffer(termLength + count), termLength, count);
        termLength += count;
        return this;
    }
}
