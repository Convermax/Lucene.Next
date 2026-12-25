using static System.Globalization.UnicodeCategory;

namespace Lucene.Analysis.Miscellaneous;

/// <summary>
/// A BreakIterator-like API for iterating over subwords in text, according to
/// WordDelimiterGraphFilter rules.
/// </summary>
/// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
public sealed class WordDelimiterIterator
{
    internal const byte Lower = 0x01;
    internal const byte Upper = 0x02;
    internal const byte Digit = 0x04;
    internal const byte SubwordDelim = 0x08;
    // combinations: for testing, not for setting bits
    public const byte Alpha = 0x03;
    public const byte Alphanum = 0x07;
    /// <summary>
    /// Indicates the end of iteration
    /// </summary>
    public static readonly int Done = -1;
    public static readonly byte[] DefaultWordDelimTable;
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
    /// SubwordDelim tokens). (Defaults to true)
    /// </summary>
    internal readonly bool splitOnCaseChange;
    /// <summary>
    /// If false, causes numeric changes to be ignored (subwords will only be generated given
    /// SubwordDelim tokens). (Defaults to true)
    /// </summary>
    internal readonly bool splitOnNumerics;
    /// <summary>
    /// <para>
    /// If true, causes trailing "'s" to be removed for each subword. (Defaults to true)
    /// </para>
    /// <para>
    /// "O'Neil's" =&gt; "O", "Neil"
    /// </para>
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
            if (Character.IsLower(i))
            {
                code |= Lower;
            }
            else if (Character.IsUpper(i))
            {
                code |= Upper;
            }
            else if (Character.IsDigit(i))
            {
                code |= Digit;
            }

            if (code == 0)
            {
                code = SubwordDelim;
            }

            tab[i] = code;
        }

        DefaultWordDelimTable = tab;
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
        if (end == Done)
        {
            return "DONE";
        }

        return new string(text, current, end - current) + " [" + current + "-" + end + "]" + " type=" + String.Format(Locale.Root, "0x{0:x}", Type);
    }

    /// <summary>
    /// Advance to the next subword in the string.
    /// </summary>
    /// <returns>index of the next subword, or <see cref="Done"/> if all subwords have been returned</returns>
    internal int Next()
    {
        current = end;
        if (current == Done)
        {
            return Done;
        }

        if (skipPossessive)
        {
            current += 2;
            skipPossessive = false;
        }

        int lastType = 0;
        while (current < endBounds && IsSubwordDelim(lastType = CharType(text[current])))
        {
            current++;
        }

        if (current >= endBounds)
        {
            return end = Done;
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
    internal int Type
    {
        get
        {
            if (end == Done)
            {
                return 0;
            }

            int type = CharType(text[current]);
            switch (type)
            {
                case Lower:
                case Upper:
                    return Alpha;
                default:
                    return type;
            }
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
    /// <param name="lastType">Last subword type</param>
    /// <param name="type">Current subword type</param>
    /// <returns><c>true</c> if the transition indicates a break, <c>false</c> otherwise</returns>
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
    /// <returns><c>true</c> if the current word contains only one subword, <c>false</c> otherwise</returns>
    internal bool IsSingleWord
    {
        get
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
    }

    /// <summary>
    /// Set the internal word bounds (remove leading and trailing delimiters). Note, if a possessive is
    /// found, don't remove it yet, simply note it.
    /// </summary>
    private void SetBounds()
    {
        while (startBounds < length && IsSubwordDelim(CharType(text[startBounds])))
        {
            startBounds++;
        }

        while (endBounds > startBounds && IsSubwordDelim(CharType(text[endBounds - 1])))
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
    /// <param name="pos">Position in the text to check if it indicates an English possessive</param>
    /// <returns><c>true</c> if the text at the position indicates an English possessive, <c>false</c>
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
            case UppercaseLetter:
                return Upper;
            case LowercaseLetter:
                return Lower;
            case TitlecaseLetter:
            case ModifierLetter:
            case OtherLetter:
            case NonSpacingMark:
            case EnclosingMark:
            case SpacingCombiningMark:
                return Alpha;
            case DecimalDigitNumber:
            case LetterNumber:
            case OtherNumber:
                return Digit;
            case Surrogate:
                return Alpha | Digit;
            default:
                return SubwordDelim;
        }
    }

    /// <summary>
    /// Checks if the given word type includes <see cref="Alpha"/>
    /// </summary>
    /// <param name="type">Word type to check</param>
    /// <returns><c>true</c> if the type contains ALPHA, <c>false</c> otherwise</returns>
    internal static bool IsAlpha(int type)
    {
        return (type & Alpha) != 0;
    }

    /// <summary>
    /// Checks if the given word type includes <see cref="Digit"/>
    /// </summary>
    /// <param name="type">Word type to check</param>
    /// <returns><c>true</c> if the type contains DIGIT, <c>false</c> otherwise</returns>
    internal static bool IsDigit(int type)
    {
        return (type & Digit) != 0;
    }

    /// <summary>
    /// Checks if the given word type includes <see cref="SubwordDelim"/>
    /// </summary>
    /// <param name="type">Word type to check</param>
    /// <returns><c>true</c> if the type contains SubwordDelim, <c>false</c> otherwise</returns>
    internal static bool IsSubwordDelim(int type)
    {
        return (type & SubwordDelim) != 0;
    }

    /// <summary>
    /// Checks if the given word type includes <see cref="Upper"/>
    /// </summary>
    /// <param name="type">Word type to check</param>
    /// <returns><c>true</c> if the type contains UPPER, <c>false</c> otherwise</returns>
    internal static bool IsUpper(int type)
    {
        return (type & Upper) != 0;
    }
}
