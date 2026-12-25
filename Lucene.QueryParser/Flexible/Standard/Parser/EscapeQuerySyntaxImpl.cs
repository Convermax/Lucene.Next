using System.Globalization;
using System.Text;
using Lucene.QueryParsers.Flexible.Core.Messages;
using Lucene.QueryParsers.Flexible.Core.Parser;
using Lucene.QueryParsers.Flexible.Core.Util;
using Lucene.QueryParsers.Flexible.Messages;

namespace Lucene.QueryParsers.Flexible.Standard.Parser;

/// <summary>
/// Implementation of <see cref="IEscapeQuerySyntax"/> for the standard lucene syntax.
/// </summary>
public class EscapeQuerySyntaxImpl : IEscapeQuerySyntax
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
        "\u3000"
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
    private static ICharSequence EscapeChar(ICharSequence str, CultureInfo locale)
    {
        if (str == null || str.Length == 0)
            return str;
        ICharSequence buffer = str;
        // regular escapable char for terms
        foreach (string escapableTermChar in escapableTermChars)
        {
            buffer = EscapeIgnoringCase(buffer, CharBuffer.Wrap(escapableTermChar.ToLowerCase(locale)), CharBuffer.Wrap("\\"), locale);
        }

        // first char of a term as more escaping chars
        foreach (string escapableTermExtraFirstChar in escapableTermExtraFirstChars)
        {
            if (buffer[0] == escapableTermExtraFirstChar[0])
            {
                buffer = CharBuffer.Wrap("\\" + buffer);
                break;
            }
        }

        return buffer;
    }

    private static ICharSequence EscapeQuoted(ICharSequence str, CultureInfo locale)
    {
        if (str == null || str.Length == 0)
            return str;
        ICharSequence buffer = str;
        foreach (string escapableQuotedChar in escapableQuotedChars)
        {
            buffer = EscapeIgnoringCase(buffer, CharBuffer.Wrap(escapableQuotedChar.ToLowerCase(locale)), CharBuffer.Wrap("\\"), locale);
        }

        return buffer;
    }

    private static ICharSequence EscapeTerm(ICharSequence term, CultureInfo locale)
    {
        if (term == null || term.Length == 0)
            return term;
        // escape single chars
        term = EscapeChar(term, locale);
        term = EscapeWhiteChar(term, locale);
        // escape parser words
        foreach (string escapableWordToken in escapableWordTokens)
        {
            if (escapableWordToken.EqualsIgnoreCase(term.ToString()))
                return CharBuffer.Wrap("\\" + term);
        }

        return term;
    }

    /// <summary>
    /// Prepend every case-insensitive occurrence of the <c>sequence1</c> in the <c>string</c> with
    /// the <c>escapeChar</c>. When the <c>sequence1</c> is empty, every character in the <c>string</c> is escaped.
    /// </summary>
    /// <param name="string">string to apply escaping to</param>
    /// <param name="sequence1">the old character sequence in lowercase</param>
    /// <param name="escapeChar">the escape character to prefix sequence1 in the returned string</param>
    /// <returns>ICharSequence with every occurrence of <c>sequence1</c> prepended with <c>escapeChar</c></returns>
    private static ICharSequence EscapeIgnoringCase(ICharSequence @string, ICharSequence sequence1, ICharSequence escapeChar, CultureInfo locale)
    {
        if (escapeChar == null || sequence1 == null || @string == null)
            throw new NullReferenceException();
        int count = @string.Length;
        int sequence1Length = sequence1.Length;
        // empty search string - escape every character
        if (sequence1Length == 0)
        {
            string escapeStr = escapeChar.ToString();
            StringBuilder result = new StringBuilder(count * (1 + escapeChar.Length));
            for (int i = 0; i < count; i++)
            {
                result.Append(escapeStr);
                result.Append(@string[i]);
            }

            return CharBuffer.Wrap(result);
        }

        // normal case
        string input = @string.ToString();
        string lowercase = input.ToLowerCase(locale);
        string escapeString = escapeChar.ToString();
        StringBuilder sb = new StringBuilder();
        char first = sequence1[0];
        int start = 0, copyStart = 0, firstIndex;
        while (start < count)
        {
            if ((firstIndex = lowercase.IndexOf(first, start)) == -1)
                break;
            bool found = true;
            if (sequence1.Length > 1)
            {
                if (firstIndex + sequence1Length > count)
                    break;
                for (int i = 1; i < sequence1Length; i++)
                {
                    if (lowercase[firstIndex + i] != sequence1[i])
                    {
                        found = false;
                        break;
                    }
                }
            }

            if (found)
            {
                sb.AppendFromTo(input, copyStart, firstIndex);
                sb.Append(escapeString);
                sb.AppendFromTo(input, firstIndex, firstIndex + sequence1Length);
                copyStart = start = firstIndex + sequence1Length;
            }
            else
            {
                start = firstIndex + 1;
            }
        }

        if (sb.Length == 0 && copyStart == 0)
            return @string;
        sb.AppendFromTo(input, copyStart, count);
        return CharBuffer.Wrap(sb);
    }

    /// <summary>
    /// escape all tokens that are part of the parser syntax on a given string
    /// </summary>
    /// <param name="str">string to get replaced</param>
    /// <param name="locale">locale to be used when performing string compares</param>
    /// <returns>the new String</returns>
    private static ICharSequence EscapeWhiteChar(ICharSequence str, CultureInfo locale)
    {
        if (str == null || str.Length == 0)
            return str;
        ICharSequence buffer = str;
        foreach (string escapableWhiteChar in escapableWhiteChars)
        {
            buffer = EscapeIgnoringCase(buffer, CharBuffer.Wrap(escapableWhiteChar.ToLowerCase(locale)), CharBuffer.Wrap("\\"), locale);
        }

        return buffer;
    }

    public virtual ICharSequence Escape(ICharSequence text, CultureInfo locale, IEscapeQuerySyntax.Type type)
    {
        if (text == null || text.Length == 0)
            return text;
        // escape wildcards and the escape char (this has to be performed before anything else)
        // since we need to preserve the UnescapedCharSequence and escape the original escape chars
        if (text is UnescapedCharSequence ucs)
        {
            text = CharBuffer.Wrap(ucs.ToStringEscaped(wildcardChars));
        }
        else
        {
            text = CharBuffer.Wrap(new UnescapedCharSequence(text).ToStringEscaped(wildcardChars));
        }

        if (type == IEscapeQuerySyntax.Type.String)
        {
            return EscapeQuoted(text, locale);
        }
        else
        {
            return EscapeTerm(text, locale);
        }
    }

    /// <summary>
    /// <para>
    /// Returns a String where the escape char has been removed, or kept only once if there was a
    /// double escape.
    /// </para>
    /// <para>
    /// Supports escaped Unicode characters, e.g. translates <c>\u005Cu0041</c> to <c>A</c>.
    /// </para>
    /// </summary>
    public static UnescapedCharSequence DiscardEscapeChar(ICharSequence input)
    {
        // Create char array to hold unescaped char sequence
        char[] output = new char[input.Length];
        bool[] wasEscaped = new bool[input.Length];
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
        for (int i = 0; i < input.Length; i++)
        {
            char curChar = input[i];
            if (codePointMultiplier > 0)
            {
                codePoint += HexToInt(curChar) * codePointMultiplier;
                codePointMultiplier >>>= 4;
                if (codePointMultiplier == 0)
                {
                    output[length++] = (char)codePoint;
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
            throw new ParseException(new MessageImpl(QueryParserMessages.InvalidSyntaxEscapeUnicodeTruncation));
        }

        if (lastCharWasEscapeChar)
        {
            throw new ParseException(new MessageImpl(QueryParserMessages.InvalidSyntaxEscapeCharacter));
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
            throw new ParseException(new MessageImpl(QueryParserMessages.InvalidSyntaxEscapeNoneHexUnicode, c));
        }
    }
}
