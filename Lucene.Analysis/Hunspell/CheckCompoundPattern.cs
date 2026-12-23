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

namespace Lucene.Analysis.Hunspell;
internal class CheckCompoundPattern
{
    private readonly string endChars;
    private readonly string beginChars;
    private readonly string replacement;
    private readonly char[] endFlags;
    private readonly char[] beginFlags;
    private readonly Dictionary dictionary;
    internal CheckCompoundPattern(string unparsed, Dictionary.FlagParsingStrategy strategy, Dictionary dictionary)
    {
        this.dictionary = dictionary;
        string[] parts = unparsed.SplitRegex("\\s+");
        if (parts.Length < 3)
        {
            throw new ArgumentException("Invalid pattern: " + unparsed);
        }

        int flagSep = parts[1].IndexOf('/');
        endChars = flagSep < 0 ? parts[1] : parts[1].Substring(0, flagSep);
        endFlags = flagSep < 0 ? new char[0] : strategy.ParseFlags(parts[1].Substring(flagSep + 1));
        flagSep = parts[2].IndexOf('/');
        beginChars = flagSep < 0 ? parts[2] : parts[2].Substring(0, flagSep);
        beginFlags = flagSep < 0 ? new char[0] : strategy.ParseFlags(parts[2].Substring(flagSep + 1));
        replacement = parts.Length == 3 ? null : parts[3];
    }

    public override string ToString()
    {
        return endChars + " " + beginChars + (replacement == null ? "" : " -> " + replacement);
    }

    internal virtual bool ProhibitsCompounding(CharsRef word, int breakPos, Root<CharsRef> rootBefore, Root<CharsRef> rootAfter)
    {
        if (IsNonAffixedPattern(endChars))
        {
            if (!CharsMatch(word, breakPos - rootBefore.word.length, rootBefore.word))
            {
                return false;
            }
        }
        else if (!CharsMatch(word, breakPos - endChars.Length, CharBuffer.Wrap(endChars)))
        {
            return false;
        }

        if (IsNonAffixedPattern(beginChars))
        {
            if (!CharsMatch(word, breakPos, rootAfter.word))
            {
                return false;
            }
        }
        else if (!CharsMatch(word, breakPos, CharBuffer.Wrap(beginChars)))
        {
            return false;
        }

        if (endFlags.Length > 0 && !HasAllFlags(rootBefore, endFlags))
        {
            return false;
        }

        //noinspection RedundantIfStatement
        if (beginFlags.Length > 0 && !HasAllFlags(rootAfter, beginFlags))
        {
            return false;
        }

        return true;
    }

    private static bool IsNonAffixedPattern(string pattern)
    {
        return pattern.Length == 1 && pattern.CharAt(0) == '0';
    }

    private bool HasAllFlags(Root<CharsRef> root, char[] flags)
    {
        foreach (char flag in flags)
        {
            if (!dictionary.HasFlag(root.entryId, flag))
            {
                return false;
            }
        }

        return true;
    }

    internal virtual CharsRef ExpandReplacement(CharsRef word, int breakPos)
    {
        if (replacement != null && CharsMatch(word, breakPos, CharBuffer.Wrap(replacement)))
        {
            return new CharsRef(new string (word.chars, 0, word.offset + breakPos) + endChars + beginChars + word.SubSequence(breakPos + replacement.Length, word.length));
        }

        return null;
    }

    internal virtual int EndLength()
    {
        return endChars.Length;
    }

    private static bool CharsMatch(CharsRef word, int offset, ICharSequence pattern)
    {
        int len = pattern.Length;
        if (word.length - offset < len || offset < 0 || offset > word.length)
        {
            return false;
        }

        for (int i = 0; i < len; i++)
        {
            if (word.chars[word.offset + offset + i] != pattern.CharAt(i))
            {
                return false;
            }
        }

        return true;
    }
}