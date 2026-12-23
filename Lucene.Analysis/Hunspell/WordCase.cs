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
/// <summary>
/// Case pattern of a word.
/// </summary>
public enum WordCase
{
    /// <summary>
    /// e.g. WORD
    /// </summary>
    UPPER,
    /// <summary>
    /// e.g. Word
    /// </summary>
    TITLE,
    /// <summary>
    /// e.g. word
    /// </summary>
    LOWER,
    /// <summary>
    /// e.g. WoRd or wOrd
    /// </summary>
    MIXED,
    /// <summary>
    /// e.g "-" or "/" or "42"
    /// </summary>
    NEUTRAL
}

public static class WordCaseUtils
{
    internal static WordCase CaseOf(char[] word, int length)
    {
        CharCase startCase = ToCharCase(word[0]);
        bool seenUpper = false;
        bool seenLower = false;
        for (int i = 1; i < length; i++)
        {
            char c = word[i];
            if (!seenUpper && Char.IsUpper(c))
            {
                seenUpper = true;
            }
            else if (!seenLower && ToCharCase(c) == CharCase.LOWER)
            {
                seenLower = true;
            }
            if (seenUpper && seenLower)
                break;
        }
        return Get(startCase, seenUpper, seenLower);
    }
    private static WordCase Get(CharCase startCase, bool seenUpper, bool seenLower)
    {
        if (seenLower && seenUpper)
            return WordCase.MIXED;
        switch (startCase)
        {
            case CharCase.LOWER:
                return seenUpper ? WordCase.MIXED : WordCase.LOWER;
            case CharCase.UPPER:
                return !seenLower ? WordCase.UPPER : WordCase.TITLE;
            case CharCase.NEUTRAL:
            default:
                return seenLower ? WordCase.LOWER : seenUpper ? WordCase.UPPER : WordCase.NEUTRAL;
        }
    }
    internal static WordCase CaseOf(ICharSequence word)
    {
        return CaseOf(word, word.Length);
    }
    internal static WordCase CaseOf(string word)
    {
        return CaseOf(word.AsCharSequence(), word.Length);
    }
    internal static WordCase CaseOf(ICharSequence word, int length)
    {
        CharCase startCase = ToCharCase(word.CharAt(0));
        bool seenUpper = false;
        bool seenLower = false;
        for (int i = 1; i < length; i++)
        {
            char c = word.CharAt(i);
            if (!seenUpper && Char.IsUpper(c))
            {
                seenUpper = true;
            }
            else if (!seenLower && ToCharCase(c) == CharCase.LOWER)
            {
                seenLower = true;
            }
            if (seenUpper && seenLower)
                break;
        }
        return Get(startCase, seenUpper, seenLower);
    }
    private static CharCase ToCharCase(char c)
    {
        if (Char.IsUpper(c))
        {
            return CharCase.UPPER;
        }
        if (Character.IsLower(c) && CharUtils.ToUpper(c) != c)
        {
            return CharCase.LOWER;
        }
        return CharCase.NEUTRAL;
    }
    private enum CharCase
    {

        UPPER, LOWER, NEUTRAL
    }

}