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

namespace Lucene.Analysis.Util;
public class OpenStringBuilder : IAppendable, ICharSequence
{
    protected char[] buf;
    protected int len;

    public OpenStringBuilder() : this(32)
    {
    }

    public OpenStringBuilder(int size)
    {
        buf = new char[size];
    }

    public OpenStringBuilder(char[] arr, int len)
    {
        Set(arr, len);
    }

    public virtual void SetLength(int len)
    {
        this.len = len;
    }

    public virtual void Set(char[] arr, int end)
    {
        this.buf = arr;
        this.len = end;
    }

    public virtual char[] GetArray()
    {
        return buf;
    }

    public virtual int Size()
    {
        return len;
    }

    public virtual int Length()
    {
        return len;
    }

    public virtual int Capacity()
    {
        return buf.Length;
    }

    public virtual IAppendable Append(ICharSequence csq)
    {
        return Append(csq, 0, csq.Length);
    }

    public virtual IAppendable Append(ICharSequence csq, int start, int end)
    {
        Reserve(end - start);
        for (int i = start; i < end; i++)
        {
            UnsafeWrite(csq.CharAt(i));
        }

        return this;
    }

    public virtual IAppendable Append(char c)
    {
        Write(c);
        return this;
    }

    public virtual char CharAt(int index)
    {
        return buf[index];
    }

    public virtual void SetCharAt(int index, char ch)
    {
        buf[index] = ch;
    }

    public virtual ICharSequence SubSequence(int start, int end)
    {
        // todo
        throw new NotSupportedException();
    }

    public virtual void UnsafeWrite(char b)
    {
        buf[len++] = b;
    }

    public virtual void UnsafeWrite(int b)
    {
        UnsafeWrite((char)(b));
    }

    public virtual void UnsafeWrite(char[] b, int off, int len)
    {
        Array.Copy(b, off, buf, this.len, len);
        this.len += len;
    }

    protected virtual void Resize(int len)
    {
        char[] newbuf = new char[Math.Max(buf.Length << 1, len)];
        Array.Copy(buf, 0, newbuf, 0, Size());
        buf = newbuf;
    }

    public virtual void Reserve(int num)
    {
        if (len + num > buf.Length)
            Resize(len + num);
    }

    public virtual void Write(char b)
    {
        if (len >= buf.Length)
        {
            Resize(len + 1);
        }

        UnsafeWrite(b);
    }

    public virtual void Write(int b)
    {
        Write((char)(b));
    }

    public void Write(char[] b)
    {
        Write(b, 0, b.Length);
    }

    public virtual void Write(char[] b, int off, int len)
    {
        Reserve(len);
        UnsafeWrite(b, off, len);
    }

    public void Write(OpenStringBuilder arr)
    {
        Write(arr.buf, 0, len);
    }

    public virtual void Write(string s)
    {
        Reserve(s.Length);
        s.GetChars(0, s.Length, buf, len);
        len += s.Length;
    }

    public virtual void Flush()
    {
    }

    public void Reset()
    {
        len = 0;
    }

    public virtual char[] ToCharArray()
    {
        char[] newbuf = new char[Size()];
        Array.Copy(buf, 0, newbuf, 0, Size());
        return newbuf;
    }

    public override string ToString()
    {
        return new string (buf, 0, Size());
    }

    public J2N.Text.IAppendable Append(string? value)
    {
        Write(value ?? "null");
        return this;
    }

    public J2N.Text.IAppendable Append(string? value, int startIndex, int count)
    {
        string s = value ?? "null";
        Objects.CheckFromIndexSize(startIndex, count, s.Length);
        Reserve(count);
        s.CopyTo(startIndex, buf, len, count);
        len += count;
        return this;
    }

    public J2N.Text.IAppendable Append(System.Text.StringBuilder? value)
    {
        if (value == null)
        {
            Write("null");
            return this;
        }
        return Append(value, 0, value.Length);
    }

    public J2N.Text.IAppendable Append(System.Text.StringBuilder? value, int startIndex, int count)
    {
        if (value == null)
            return Append((string?)null, startIndex, count);
        Objects.CheckFromIndexSize(startIndex, count, value.Length);
        Reserve(count);
        value.CopyTo(startIndex, buf, len, count);
        len += count;
        return this;
    }

    public J2N.Text.IAppendable Append(char[]? value)
    {
        if (value == null)
        {
            Write("null");
            return this;
        }
        Write(value, 0, value.Length);
        return this;
    }

    public J2N.Text.IAppendable Append(char[]? value, int startIndex, int count)
    {
        if (value == null)
            return Append((string?)null, startIndex, count);
        Objects.CheckFromIndexSize(startIndex, count, value.Length);
        Write(value, startIndex, count);
        return this;
    }

    public bool HasValue => buf != null;

    int ICharSequence.Length => len;

    public char this[int index] => buf[index];

    public ICharSequence Subsequence(int startIndex, int length)
    {
        return SubSequence(startIndex, startIndex + length);
    }
}