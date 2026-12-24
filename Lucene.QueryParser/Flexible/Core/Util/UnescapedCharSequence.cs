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

namespace Lucene.Queryparser.Flexible.Core.Util;

public sealed class UnescapedCharSequence : ICharSequence
{
    private readonly char[] chars;
    private readonly bool[] wasEscaped;

    /// <summary>
    /// Create an escaped ICharSequence
    /// </summary>
    public UnescapedCharSequence(char[] chars, bool[] wasEscaped, int offset, int length)
    {
        this.chars = new char[length];
        this.wasEscaped = new bool[length];
        Array.Copy(chars, offset, this.chars, 0, length);
        Array.Copy(wasEscaped, offset, this.wasEscaped, 0, length);
    }

    /// <summary>
    /// Create a non-escaped ICharSequence
    /// </summary>
    public UnescapedCharSequence(ICharSequence text)
    {
        this.chars = new char[text.length()];
        this.wasEscaped = new bool[text.length()];
        for (int i = 0; i < text.length(); i++)
        {
            this.chars[i] = text.CharAt(i);
            this.wasEscaped[i] = false;
        }
    }

    public char CharAt(int index)
    {
        return this.chars[index];
    }

    public int Length()
    {
        return this.chars.Length;
    }

    public ICharSequence SubSequence(int start, int end)
    {
        int newLength = end - start;
        return new UnescapedCharSequence(this.chars, this.wasEscaped, start, newLength);
    }

    public override string ToString()
    {
        return new string(this.chars);
    }

    /// <summary>
    /// Return a escaped String
    /// </summary>
    /// <returns>a escaped String</returns>
    public string ToStringEscaped()
    {
        // non efficient implementation
        StringBuilder result = new StringBuilder(this.Length());
        for (int i = 0; i < this.Length(); i++)
        {
            if (this.chars[i] == '\\' || this.wasEscaped[i])
            {
                result.Append('\\');
            }

            result.Append(this.chars[i]);
        }

        return result.ToString();
    }

    /// <summary>
    /// Return a escaped String
    /// </summary>
    /// <param name = "enabledChars">- array of chars to be escaped</param>
    /// <returns>a escaped String</returns>
    public string ToStringEscaped(char[] enabledChars)
    {
        // TODO: non efficient implementation, refactor this code
        StringBuilder result = new StringBuilder(this.Length());
        for (int i = 0; i < this.Length(); i++)
        {
            if (this.chars[i] == '\\')
            {
                result.Append('\\');
            }
            else
            {
                foreach (char character in enabledChars)
                {
                    if (this.chars[i] == character && this.wasEscaped[i])
                    {
                        result.Append('\\');
                        break;
                    }
                }
            }

            result.Append(this.chars[i]);
        }

        return result.ToString();
    }

    public bool WasEscaped(int index)
    {
        return this.wasEscaped[index];
    }

    public static bool WasEscaped(ICharSequence text, int index)
    {
        if (text is UnescapedCharSequence ucs)
            return ucs.wasEscaped[index];
        else
            return false;
    }

    public static ICharSequence ToLowerCase(ICharSequence text, Locale locale)
    {
        if (text is UnescapedCharSequence ucs)
        {
            char[] chars = text.ToString().ToLowerCase(locale).ToCharArray();
            bool[] wasEscaped = ucs.wasEscaped;
            return new UnescapedCharSequence(chars, wasEscaped, 0, chars.Length);
        }
        else
            return new UnescapedCharSequence(text.ToString().ToLowerCase(locale));
    }

    public ICharSequence Subsequence(int startIndex, int length)
    {
        throw new NotImplementedException();
    }

    public bool HasValue => throw new NotImplementedException();

    int ICharSequence.Length => Length();

    public char this[int index] => CharAt(index);
}
