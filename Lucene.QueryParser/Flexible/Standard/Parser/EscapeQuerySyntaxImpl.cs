using Lucene.Queryparser.Flexible.Core.Messages;
using Lucene.Queryparser.Flexible.Core.Parser;
using Lucene.Queryparser.Flexible.Core.Util;
using Lucene.Queryparser.Flexible.Messages;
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

namespace Lucene.Queryparser.Flexible.Standard.Parser;
public class EscapeQuerySyntaxImpl : EscapeQuerySyntax
{
    private static readonly char[] wildcardChars = new[]
    {
        '*',
        '?'
    };
    private static readonly string[] escapableTermExtraFirstChars = new[]
    {
        "+",
        "-",
        "@"
    };
    private static readonly string[] escapableTermChars = new[]
    {
        "\"",
        "<",
        ">",
        "=",
        "!",
        "(",
        ")",
        "^",
        "[",
        "{",
        ":",
        "]",
        "}",
        "~",
        "/"
    };
    // TODO: check what to do with these "*", "?", "\\"
    private static readonly string[] escapableQuotedChars = new[]
    {
        "\""
    };
    private static readonly string[] escapableWhiteChars = new[]
    {
        " ",
        "\t",
        "\n",
        "\r",
        "\f",
        "\b",
        "　"
    };
    private static readonly string[] escapableWordTokens = new[]
    {
        "AND",
        "OR",
        "NOT",
        "TO",
        "WITHIN",
        "SENTENCE",
        "PARAGRAPH",
        "INORDER"
    };
    private static CharSequence EscapeChar(CharSequence str, Locale locale)
    {
        if (str == null || str.IsEmpty())
            return str;
        CharSequence buffer = str;
        // regular escapable char for terms
        foreach (string escapableTermChar in escapableTermChars)
        {
            buffer = EscapeIgnoringCase(buffer, escapableTermChar.ToLowerCase(locale), "\\", locale);
        }

        // first char of a term as more escaping chars
        foreach (string escapableTermExtraFirstChar in escapableTermExtraFirstChars)
        {
            if (buffer.CharAt(0) == escapableTermExtraFirstChar.CharAt(0))
            {
                buffer = "\\" + buffer;
                break;
            }
        }

        return buffer;
    }

    private static CharSequence EscapeQuoted(CharSequence str, Locale locale)
    {
        if (str == null || str.IsEmpty())
            return str;
        CharSequence buffer = str;
        foreach (string escapableQuotedChar in escapableQuotedChars)
        {
            buffer = EscapeIgnoringCase(buffer, escapableQuotedChar.ToLowerCase(locale), "\\", locale);
        }

        return buffer;
    }

    private static CharSequence EscapeTerm(CharSequence term, Locale locale)
    {
        if (term == null || term.IsEmpty())
            return term;
        // escape single chars
        term = EscapeChar(term, locale);
        term = EscapeWhiteChar(term, locale);
        // escape parser words
        foreach (string escapableWordToken in escapableWordTokens)
        {
            if (escapableWordToken.EqualsIgnoreCase(term.ToString()))
                return "\\" + term;
        }

        return term;
    }

    /// <summary>
    /// Prepend every case-insensitive occurrence of the {@code sequence1} in the {@code string} with
    /// the {@code escapeChar}. When the {@code sequence1} is empty, every character in the {@code
    /// string} is escaped.
    /// </summary>
    /// <param name = "string">string to apply escaping to</param>
    /// <param name = "sequence1">the old character sequence in lowercase</param>
    /// <param name = "escapeChar">the escape character to prefix sequence1 in the returned string</param>
    /// <returns>CharSequence with every occurrence of {@code sequence1} prepended with {@code
    ///     escapeChar}</returns>
    private static CharSequence EscapeIgnoringCase(CharSequence @string, CharSequence sequence1, CharSequence escapeChar, Locale locale)
    {
        if (escapeChar == null || sequence1 == null || @string == null)
            throw new NullReferenceException();
        int count = @string.length();
        int sequence1Length = sequence1.length();
        // empty search string - escape every character
        if (sequence1Length == 0)
        {
            StringBuilder result = new StringBuilder(count * (1 + escapeChar.length()));
            for (int i = 0; i < count; i++)
            {
                result.Append(escapeChar);
                result.Append(@string.CharAt(i));
            }

            return result;
        }

        // normal case
        string lowercase = @string.ToString().ToLowerCase(locale);
        StringBuilder result = new StringBuilder();
        char first = sequence1.CharAt(0);
        int start = 0, copyStart = 0, firstIndex;
        while (start < count)
        {
            if ((firstIndex = lowercase.IndexOf(first, start)) == -1)
                break;
            bool found = true;
            if (sequence1.length() > 1)
            {
                if (firstIndex + sequence1Length > count)
                    break;
                for (int i = 1; i < sequence1Length; i++)
                {
                    if (lowercase.CharAt(firstIndex + i) != sequence1.CharAt(i))
                    {
                        found = false;
                        break;
                    }
                }
            }

            if (found)
            {
                result.Append(@string, copyStart, firstIndex);
                result.Append(escapeChar);
                result.Append(@string, firstIndex, firstIndex + sequence1Length);
                copyStart = start = firstIndex + sequence1Length;
            }
            else
            {
                start = firstIndex + 1;
            }
        }

        if (result.IsEmpty() && copyStart == 0)
            return @string;
        result.Append(@string, copyStart, @string.length());
        return result;
    }

    /// <summary>
    /// escape all tokens that are part of the parser syntax on a given string
    /// </summary>
    /// <param name = "str">string to get replaced</param>
    /// <param name = "locale">locale to be used when performing string compares</param>
    /// <returns>the new String</returns>
    private static CharSequence EscapeWhiteChar(CharSequence str, Locale locale)
    {
        if (str == null || str.IsEmpty())
            return str;
        CharSequence buffer = str;
        foreach (string escapableWhiteChar in escapableWhiteChars)
        {
            buffer = EscapeIgnoringCase(buffer, escapableWhiteChar.ToLowerCase(locale), "\\", locale);
        }

        return buffer;
    }

    public virtual CharSequence Escape(CharSequence text, Locale locale, Type type)
    {
        if (text == null || text.IsEmpty())
            return text;
        // escape wildcards and the escape char (this has to be performed before anything else)
        // since we need to preserve the UnescapedCharSequence and escape the original escape chars
        if (text is UnescapedCharSequence)
        {
            text = ((UnescapedCharSequence)(text)).ToStringEscaped(wildcardChars);
        }
        else
        {
            text = new UnescapedCharSequence(text).ToStringEscaped(wildcardChars);
        }

        if (type == Type.STRING)
        {
            return EscapeQuoted(text, locale);
        }
        else
        {
            return EscapeTerm(text, locale);
        }
    }

    /// <summary>
    /// Returns a String where the escape char has been removed, or kept only once if there was a
    /// double escape.
    /// 
    /// <p>Supports escaped Unicode characters, e.g. translates {@code \u005Cu0041} to {@code A}.
    /// </summary>
    public static UnescapedCharSequence DiscardEscapeChar(CharSequence input)
    {
        // Create char array to hold unescaped char sequence
        char[] output = new char[input.length()];
        bool[] wasEscaped = new bool[input.length()];
        // The length of the output can be less than the input
        // due to discarded escape chars. This variable holds
        // the actual length of the output
        int length = 0;
        // We remember whether the last processed character was
        // an escape character
        bool lastCharWasEscapeChar = false;
        // The multiplier the current unicode digit must be multiplied with.
        // E.g. the first digit must be multiplied with 16^3, the second with 16^2...
        int codePointMultiplier = 0;
        // Used to calculate the codepoint of the escaped unicode character
        int codePoint = 0;
        for (int i = 0; i < input.length(); i++)
        {
            char curChar = input.CharAt(i);
            if (codePointMultiplier > 0)
            {
                codePoint += HexToInt(curChar) * codePointMultiplier;
                codePointMultiplier >>>= 4;
                if (codePointMultiplier == 0)
                {
                    output[length++] = (char)(codePoint);
                    codePoint = 0;
                }
            }
            else if (lastCharWasEscapeChar)
            {
                if (curChar == 'u')
                {
                    // found an escaped unicode character
                    codePointMultiplier = 16 * 16 * 16;
                }
                else
                {
                    // this character was escaped
                    output[length] = curChar;
                    wasEscaped[length] = true;
                    length++;
                }

                lastCharWasEscapeChar = false;
            }
            else
            {
                if (curChar == '\\')
                {
                    lastCharWasEscapeChar = true;
                }
                else
                {
                    output[length] = curChar;
                    length++;
                }
            }
        }

        if (codePointMultiplier > 0)
        {
            throw new ParseException(new MessageImpl(QueryParserMessages.INVALID_SYNTAX_ESCAPE_UNICODE_TRUNCATION));
        }

        if (lastCharWasEscapeChar)
        {
            throw new ParseException(new MessageImpl(QueryParserMessages.INVALID_SYNTAX_ESCAPE_CHARACTER));
        }

        return new UnescapedCharSequence(output, wasEscaped, 0, length);
    }

    /// <summary>
    /// Returns the numeric value of the hexadecimal character
    /// </summary>
    private static int HexToInt(char c)
    {
        if ('0' <= c && c <= '9')
        {
            return c - '0';
        }
        else if ('a' <= c && c <= 'f')
        {
            return c - 'a' + 10;
        }
        else if ('A' <= c && c <= 'F')
        {
            return c - 'A' + 10;
        }
        else
        {
            throw new ParseException(new MessageImpl(QueryParserMessages.INVALID_SYNTAX_ESCAPE_NONE_HEX_UNICODE, c));
        }
    }

    public System.CharSequence Escape(System.CharSequence text, System.Locale locale, Lucene.Queryparser.Flexible.Core.Parser.EscapeQuerySyntax.Type type)
    {
        throw new NotImplementedException();
    }
}