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

namespace Lucene.Analysis.Miscellaneous;
public sealed class WordDelimiterIterator
{
    internal static readonly int LOWER = 0x01;
    internal static readonly int UPPER = 0x02;
    internal static readonly int DIGIT = 0x04;
    internal static readonly int SUBWORD_DELIM = 0x08;
    // combinations: for testing, not for setting bits
    public static readonly int ALPHA = 0x03;
    public static readonly int ALPHANUM = 0x07;
    /// <summary>
    /// Indicates the end of iteration
    /// </summary>
    public static readonly int DONE = -1;
    public static readonly byte[] DEFAULT_WORD_DELIM_TABLE;
    internal char[] text;
    internal int length;
    /// <summary>
    /// start position of text, excluding leading delimiters
    /// </summary>
    internal int startBounds;
    /// <summary>
    /// end position of text, excluding trailing delimiters
    /// </summary>
    internal int endBounds;
    /// <summary>
    /// Beginning of subword
    /// </summary>
    internal int current;
    /// <summary>
    /// End of subword
    /// </summary>
    internal int end;
    /* does this string end with a possessive such as 's */
    private bool hasFinalPossessive = false;
    /// <summary>
    /// If false, causes case changes to be ignored (subwords will only be generated given
    /// SUBWORD_DELIM tokens). (Defaults to true)
    /// </summary>
    internal readonly bool splitOnCaseChange;
    /// <summary>
    /// If false, causes numeric changes to be ignored (subwords will only be generated given
    /// SUBWORD_DELIM tokens). (Defaults to true)
    /// </summary>
    internal readonly bool splitOnNumerics;
    /// <summary>
    /// If true, causes trailing "'s" to be removed for each subword. (Defaults to true)
    /// 
    /// <p>"O'Neil's" =&gt; "O", "Neil"
    /// </summary>
    internal readonly bool stemEnglishPossessive;
    private readonly byte[] charTypeTable;
    /// <summary>
    /// if true, need to skip over a possessive found in the last call to next()
    /// </summary>
    private bool skipPossessive = false;
    // TODO: should there be a WORD_DELIM category for chars that only separate words (no catenation
    // of subwords will be
    // done if separated by these chars?) "," would be an obvious candidate...
    static WordDelimiterIterator()
    {
        byte[] tab = new byte[256];
        for (int i = 0; i < 256; i++)
        {
            byte code = 0;
            if (Character.IsLowerCase(i))
            {
                code |= LOWER;
            }
            else if (Character.IsUpperCase(i))
            {
                code |= UPPER;
            }
            else if (Character.IsDigit(i))
            {
                code |= DIGIT;
            }

            if (code == 0)
            {
                code = SUBWORD_DELIM;
            }

            tab[i] = code;
        }

        DEFAULT_WORD_DELIM_TABLE = tab;
    }

    /// <summary>
    /// Create a new WordDelimiterIterator operating with the supplied rules.
    /// </summary>
    /// <param name = "charTypeTable">table containing character types</param>
    /// <param name = "splitOnCaseChange">if true, causes "PowerShot" to be two tokens; ("Power-Shot" remains
    ///     two parts regardless)</param>
    /// <param name = "splitOnNumerics">if true, causes "j2se" to be three tokens; "j" "2" "se"</param>
    /// <param name = "stemEnglishPossessive">if true, causes trailing "'s" to be removed for each subword:
    ///     "O'Neil's" =&gt; "O", "Neil"</param>
    internal WordDelimiterIterator(byte[] charTypeTable, bool splitOnCaseChange, bool splitOnNumerics, bool stemEnglishPossessive)
    {
        this.charTypeTable = charTypeTable;
        this.splitOnCaseChange = splitOnCaseChange;
        this.splitOnNumerics = splitOnNumerics;
        this.stemEnglishPossessive = stemEnglishPossessive;
    }

    public override string ToString()
    {
        if (end == DONE)
        {
            return "DONE";
        }

        return new string (text, current, end - current) + " [" + current + "-" + end + "]" + " type=" + String.Format(Locale.ROOT, "%#02x", Type());
    }

    /// <summary>
    /// Advance to the next subword in the string.
    /// </summary>
    /// <returns>index of the next subword, or {@link #DONE} if all subwords have been returned</returns>
    internal int Next()
    {
        current = end;
        if (current == DONE)
        {
            return DONE;
        }

        if (skipPossessive)
        {
            current += 2;
            skipPossessive = false;
        }

        int lastType = 0;
        while (current < endBounds && (IsSubwordDelim(lastType = CharType(text[current]))))
        {
            current++;
        }

        if (current >= endBounds)
        {
            return end = DONE;
        }

        for (end = current + 1; end < endBounds; end++)
        {
            int type = CharType(text[end]);
            if (IsBreak(lastType, type))
            {
                break;
            }

            lastType = type;
        }

        if (end < endBounds - 1 && EndsWithPossessive(end + 2))
        {
            skipPossessive = true;
        }

        return end;
    }

    /// <summary>
    /// Return the type of the current subword. This currently uses the type of the first character in
    /// the subword.
    /// </summary>
    /// <returns>type of the current word</returns>
    internal int Type()
    {
        if (end == DONE)
        {
            return 0;
        }

        int type = CharType(text[current]);
        switch (type)
        {
            case LOWER:
            case UPPER:
                return ALPHA;
            default:
                return type;
                break;
        }
    }

    /// <summary>
    /// Reset the text to a new value, and reset all state
    /// </summary>
    /// <param name = "text">New text</param>
    /// <param name = "length">length of the text</param>
    internal void SetText(char[] text, int length)
    {
        this.text = text;
        this.length = this.endBounds = length;
        current = startBounds = end = 0;
        skipPossessive = hasFinalPossessive = false;
        SetBounds();
    }

    /// <summary>
    /// Determines whether the transition from lastType to type indicates a break
    /// </summary>
    /// <param name = "lastType">Last subword type</param>
    /// <param name = "type">Current subword type</param>
    /// <returns>{@code true} if the transition indicates a break, {@code false} otherwise</returns>
    private bool IsBreak(int lastType, int type)
    {
        if ((type & lastType) != 0)
        {
            return false;
        }

        if (!splitOnCaseChange && IsAlpha(lastType) && IsAlpha(type))
        {
            // ALPHA->ALPHA: always ignore if case isn't considered.
            return false;
        }
        else if (IsUpper(lastType) && IsAlpha(type))
        {
            // UPPER->letter: Don't split
            return false;
        }
        else if (!splitOnNumerics && ((IsAlpha(lastType) && IsDigit(type)) || (IsDigit(lastType) && IsAlpha(type))))
        {
            // ALPHA->NUMERIC, NUMERIC->ALPHA :Don't split
            return false;
        }

        return true;
    }

    /// <summary>
    /// Determines if the current word contains only one subword. Note, it could be potentially
    /// surrounded by delimiters
    /// </summary>
    /// <returns>{@code true} if the current word contains only one subword, {@code false} otherwise</returns>
    internal bool IsSingleWord()
    {
        if (hasFinalPossessive)
        {
            return current == startBounds && end == endBounds - 2;
        }
        else
        {
            return current == startBounds && end == endBounds;
        }
    }

    /// <summary>
    /// Set the internal word bounds (remove leading and trailing delimiters). Note, if a possessive is
    /// found, don't remove it yet, simply note it.
    /// </summary>
    private void SetBounds()
    {
        while (startBounds < length && (IsSubwordDelim(CharType(text[startBounds]))))
        {
            startBounds++;
        }

        while (endBounds > startBounds && (IsSubwordDelim(CharType(text[endBounds - 1]))))
        {
            endBounds--;
        }

        if (EndsWithPossessive(endBounds))
        {
            hasFinalPossessive = true;
        }

        current = startBounds;
    }

    /// <summary>
    /// Determines if the text at the given position indicates an English possessive which should be
    /// removed
    /// </summary>
    /// <param name = "pos">Position in the text to check if it indicates an English possessive</param>
    /// <returns>{@code true} if the text at the position indicates an English possessive, {@code false}
    ///     otherwise</returns>
    private bool EndsWithPossessive(int pos)
    {
        return (stemEnglishPossessive && pos > 2 && text[pos - 2] == '\'' && (text[pos - 1] == 's' || text[pos - 1] == 'S') && IsAlpha(CharType(text[pos - 3])) && (pos == endBounds || IsSubwordDelim(CharType(text[pos]))));
    }

    /// <summary>
    /// Determines the type of the given character
    /// </summary>
    /// <param name = "ch">Character whose type is to be determined</param>
    /// <returns>Type of the character</returns>
    private int CharType(int ch)
    {
        if (ch < charTypeTable.Length)
        {
            return charTypeTable[ch];
        }

        return GetType(ch);
    }

    /// <summary>
    /// Computes the type of the given character
    /// </summary>
    /// <param name = "ch">Character whose type is to be determined</param>
    /// <returns>Type of the character</returns>
    public static byte GetType(int ch)
    {
        switch (Character.GetType(ch))
        {
            case Character.UPPERCASE_LETTER:
                return UPPER;
            case Character.LOWERCASE_LETTER:
                return LOWER;
            case Character.TITLECASE_LETTER:
            case Character.MODIFIER_LETTER:
            case Character.OTHER_LETTER:
            case Character.NON_SPACING_MARK:
            case Character.ENCLOSING_MARK:
            case Character.COMBINING_SPACING_MARK:
                return ALPHA;
            case Character.DECIMAL_DIGIT_NUMBER:
            case Character.LETTER_NUMBER:
            case Character.OTHER_NUMBER:
                return DIGIT;
            case Character.SURROGATE:
                return ALPHA | DIGIT;
            default:
                return SUBWORD_DELIM;
                break;
        }
    }

    /// <summary>
    /// Checks if the given word type includes {@link #ALPHA}
    /// </summary>
    /// <param name = "type">Word type to check</param>
    /// <returns>{@code true} if the type contains ALPHA, {@code false} otherwise</returns>
    internal static bool IsAlpha(int type)
    {
        return (type & ALPHA) != 0;
    }

    /// <summary>
    /// Checks if the given word type includes {@link #DIGIT}
    /// </summary>
    /// <param name = "type">Word type to check</param>
    /// <returns>{@code true} if the type contains DIGIT, {@code false} otherwise</returns>
    internal static bool IsDigit(int type)
    {
        return (type & DIGIT) != 0;
    }

    /// <summary>
    /// Checks if the given word type includes {@link #SUBWORD_DELIM}
    /// </summary>
    /// <param name = "type">Word type to check</param>
    /// <returns>{@code true} if the type contains SUBWORD_DELIM, {@code false} otherwise</returns>
    internal static bool IsSubwordDelim(int type)
    {
        return (type & SUBWORD_DELIM) != 0;
    }

    /// <summary>
    /// Checks if the given word type includes {@link #UPPER}
    /// </summary>
    /// <param name = "type">Word type to check</param>
    /// <returns>{@code true} if the type contains UPPER, {@code false} otherwise</returns>
    internal static bool IsUpper(int type)
    {
        return (type & UPPER) != 0;
    }
}