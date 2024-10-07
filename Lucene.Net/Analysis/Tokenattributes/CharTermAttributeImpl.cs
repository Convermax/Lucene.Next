using Lucene.Util;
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
using System.ComponentModel.Design;

namespace Lucene.Analysis.Tokenattributes;
public class CharTermAttributeImpl : AttributeImpl, CharTermAttribute, TermToBytesRefAttribute
{
    private static readonly int MIN_BUFFER_SIZE = 10;
    private char[] termBuffer = new char[ArrayUtil.Oversize(MIN_BUFFER_SIZE, sizeof(char))];
    private int termLength = 0;
    /// <summary>
    /// May be used by subclasses to convert to different charsets / encodings for implementing {@link
    /// #getBytesRef()}.
    /// </summary>
    protected BytesRefBuilder builder = new BytesRefBuilder();

    public bool HasValue => throw new NotImplementedException();

    int ICharSequence.Length => throw new NotImplementedException();

    public char this[int index] => throw new NotImplementedException();

    /// <summary>
    /// Initialize this attribute with empty term text
    /// </summary>
    public CharTermAttributeImpl()
    {
    }

    public virtual void CopyBuffer(char[] buffer, int offset, int length)
    {
        GrowTermBuffer(length);
        Array.Copy(buffer, offset, termBuffer, 0, length);
        termLength = length;
    }

    public virtual char[] Buffer()
    {
        return termBuffer;
    }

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

    public virtual CharTermAttribute SetLength(int length)
    {
        Objects.CheckFromIndexSize(0, length, termBuffer.Length);
        termLength = length;
        return this;
    }

    public virtual CharTermAttribute SetEmpty()
    {
        termLength = 0;
        return this;
    }

    public virtual BytesRef GetBytesRef()
    {
        builder.CopyChars(termBuffer, 0, termLength);
        return builder.Get();
    }

    // *** CharSequence interface ***
    public virtual int Length()
    {
        return termLength;
    }

    public virtual char CharAt(int index)
    {
        Objects.CheckIndex(index, termLength);
        return termBuffer[index];
    }

    public virtual string SubSequence(int start, int end)
    {
        Objects.CheckFromToIndex(start, end, termLength);
        return new string (termBuffer, start, end - start);
    }

    //public virtual CharTermAttribute Append(ICharSequence csq)
    //{
    //    if (csq == null)
    //        return AppendNull();
    //    return Append(csq, 0, csq.Length);
    //}

    //public virtual CharTermAttribute Append(ICharSequence csq, int start, int end)
    //{
    //    if (csq == null)
    //        csq = CharBuffer.Wrap("null");
    //    // TODO: the optimized cases (jdk methods) will already do such checks, maybe re-organize this?
    //    Objects.CheckFromToIndex(start, end, csq.Length);
    //    int len = end - start;
    //    if (len == 0)
    //        return this;
    //    ResizeBuffer(termLength + len);
    //    if (len > 4)
    //    {
    //        // only use instanceof check series for longer CSQs, else simply iterate
    //        if (csq is string)
    //        {
    //            ((string)(csq)).GetChars(start, end, termBuffer, termLength);
    //        }
    //        else if (csq is StringBuilder)
    //        {
    //            ((StringBuilder)(csq)).GetChars(start, end, termBuffer, termLength);
    //        }
    //        else if (csq is CharTermAttribute)
    //        {
    //            Array.Copy(((CharTermAttribute)(csq)).Buffer(), start, termBuffer, termLength, len);
    //        }
    //        else if (csq is CharBuffer && ((CharBuffer)(csq)).HasArray)
    //        {
    //            CharBuffer cb = (CharBuffer)(csq);
    //            Array.Copy(cb.Array, cb.ArrayOffset + cb.Position + start, termBuffer, termLength, len);
    //        }
    //        else if (csq is StringBuffer)
    //        {
    //            ((StringBuffer)(csq)).GetChars(start, end, termBuffer, termLength);
    //        }
    //        else
    //        {
    //            while (start < end)
    //                termBuffer[termLength++] = csq.CharAt(start++);
    //            // no fall-through here, as termLength is updated!
    //            return this;
    //        }

    //        termLength += len;
    //        return this;
    //    }
    //    else
    //    {
    //        while (start < end)
    //            termBuffer[termLength++] = csq.CharAt(start++);
    //        return this;
    //    }
    //}

    public virtual CharTermAttribute Append(char c)
    {
        ResizeBuffer(termLength + 1)[termLength++] = c;
        return this;
    }

    public virtual CharTermAttribute Append(string s)
    {
        if (s == null)
            return AppendNull();
        int len = s.Length;
        s.GetChars(0, len, ResizeBuffer(termLength + len), termLength);
        termLength += len;
        return this;
    }

    public virtual CharTermAttribute Append(StringBuilder s)
    {
        if (s == null)
            return AppendNull();
        int len = s.Length;
        s.GetChars(0, len, ResizeBuffer(termLength + len), termLength);
        termLength += len;
        return this;
    }

    public virtual CharTermAttribute Append(CharTermAttribute ta)
    {
        if (ta == null)
            return AppendNull();
        int len = ta.Length;
        Array.Copy(ta.Buffer(), 0, ResizeBuffer(termLength + len), termLength, len);
        termLength += len;
        return this;
    }

    private CharTermAttribute AppendNull()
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

    public override CharTermAttributeImpl Clone()
    {
        CharTermAttributeImpl t = (CharTermAttributeImpl)(base.Clone());
        // Do a deep clone
        t.termBuffer = new char[this.termLength];
        Array.Copy(this.termBuffer, 0, t.termBuffer, 0, this.termLength);
        t.builder = new BytesRefBuilder();
        t.builder.CopyBytes(builder.Get());
        return t;
    }

    public override bool Equals(object other)
    {
        if (other == this)
        {
            return true;
        }

        if (other is CharTermAttributeImpl o)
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
    /// Returns solely the term text as specified by the {@link CharSequence} interface.
    /// </summary>
    public override string ToString()
    {
        return new string (termBuffer, 0, termLength);
    }

    public override void ReflectWith(AttributeReflector reflector)
    {
        reflector(typeof(CharTermAttribute), "term", ToString());
        reflector(typeof(TermToBytesRefAttribute), "bytes", GetBytesRef());
    }

    public override void CopyTo(AttributeImpl target)
    {
        CharTermAttribute t = (CharTermAttribute)(target);
        t.CopyBuffer(termBuffer, 0, termLength);
    }

    public J2N.Text.IAppendable Append(string? value, int startIndex, int count)
    {
        throw new NotImplementedException();
    }

    public J2N.Text.IAppendable Append(System.Text.StringBuilder? value, int startIndex, int count)
    {
        throw new NotImplementedException();
    }

    public J2N.Text.IAppendable Append(char[]? value)
    {
        throw new NotImplementedException();
    }

    public J2N.Text.IAppendable Append(char[]? value, int startIndex, int count)
    {
        throw new NotImplementedException();
    }

    public J2N.Text.IAppendable Append(J2N.Text.ICharSequence? value)
    {
        throw new NotImplementedException();
    }

    public J2N.Text.IAppendable Append(J2N.Text.ICharSequence? value, int startIndex, int count)
    {
        throw new NotImplementedException();
    }

    J2N.Text.IAppendable J2N.Text.IAppendable.Append(char value)
    {
        return Append(value);
    }

    J2N.Text.IAppendable J2N.Text.IAppendable.Append(string? value)
    {
        return Append(value);
    }

    J2N.Text.IAppendable J2N.Text.IAppendable.Append(System.Text.StringBuilder? value)
    {
        return Append(value);
    }

    public ICharSequence Subsequence(int startIndex, int length)
    {
        throw new NotImplementedException();
    }

    public IAppendable Append(string? value, int startIndex, int count)
    {
        throw new NotImplementedException();
    }

    public IAppendable Append(StringBuilder? value, int startIndex, int count)
    {
        throw new NotImplementedException();
    }

    public IAppendable Append(char[]? value)
    {
        throw new NotImplementedException();
    }

    public IAppendable Append(char[]? value, int startIndex, int count)
    {
        throw new NotImplementedException();
    }

    IAppendable IAppendable.Append(ICharSequence? value)
    {
        throw new NotImplementedException();
    }

    IAppendable IAppendable.Append(ICharSequence? value, int startIndex, int count)
    {
        throw new NotImplementedException();
    }
}