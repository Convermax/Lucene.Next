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
public class StemmerUtil
{
    /// <summary>
    /// no instance
    /// </summary>
    private StemmerUtil()
    {
    }

    /// <summary>
    /// Returns true if the character array starts with the prefix.
    /// </summary>
    /// <param name = "s">Input Buffer</param>
    /// <param name = "len">length of input buffer</param>
    /// <param name = "prefix">Prefix string to test</param>
    /// <returns>true if <code>s</code> starts with <code>prefix</code></returns>
    public static bool StartsWith(char[] s, int len, string prefix)
    {
        int prefixLen = prefix.Length;
        if (prefixLen > len)
            return false;
        for (int i = 0; i < prefixLen; i++)
            if (s[i] != prefix.CharAt(i))
                return false;
        return true;
    }

    /// <summary>
    /// Returns true if the character array ends with the suffix.
    /// </summary>
    /// <param name = "s">Input Buffer</param>
    /// <param name = "len">length of input buffer</param>
    /// <param name = "suffix">Suffix string to test</param>
    /// <returns>true if <code>s</code> ends with <code>suffix</code></returns>
    public static bool EndsWith(char[] s, int len, string suffix)
    {
        int suffixLen = suffix.Length;
        if (suffixLen > len)
            return false;
        for (int i = suffixLen - 1; i >= 0; i--)
            if (s[len - (suffixLen - i)] != suffix.CharAt(i))
                return false;
        return true;
    }

    /// <summary>
    /// Returns true if the character array ends with the suffix.
    /// </summary>
    /// <param name = "s">Input Buffer</param>
    /// <param name = "len">length of input buffer</param>
    /// <param name = "suffix">Suffix string to test</param>
    /// <returns>true if <code>s</code> ends with <code>suffix</code></returns>
    public static bool EndsWith(char[] s, int len, char[] suffix)
    {
        int suffixLen = suffix.Length;
        if (suffixLen > len)
            return false;
        for (int i = suffixLen - 1; i >= 0; i--)
            if (s[len - (suffixLen - i)] != suffix[i])
                return false;
        return true;
    }

    /// <summary>
    /// Delete a character in-place
    /// </summary>
    /// <param name = "s">Input Buffer</param>
    /// <param name = "pos">Position of character to delete</param>
    /// <param name = "len">length of input buffer</param>
    /// <returns>length of input buffer after deletion</returns>
    public static int Delete(char[] s, int pos, int len)
    {
        if (Asserts.Enabled && !(pos < len))
            throw new InvalidOperationException("pos<len");
        if (pos < len - 1)
        {
            // don't arraycopy if asked to delete last character
            Array.Copy(s, pos + 1, s, pos, len - pos - 1);
        }

        return len - 1;
    }

    /// <summary>
    /// Delete n characters in-place
    /// </summary>
    /// <param name = "s">Input Buffer</param>
    /// <param name = "pos">Position of character to delete</param>
    /// <param name = "len">Length of input buffer</param>
    /// <param name = "nChars">number of characters to delete</param>
    /// <returns>length of input buffer after deletion</returns>
    public static int DeleteN(char[] s, int pos, int len, int nChars)
    {
        if (Asserts.Enabled && !(pos + nChars <= len))
            throw new InvalidOperationException("pos+nChars<=len");
        if (pos + nChars < len)
        {
            // don't arraycopy if asked to delete the last characters
            Array.Copy(s, pos + nChars, s, pos, len - pos - nChars);
        }

        return len - nChars;
    }
}