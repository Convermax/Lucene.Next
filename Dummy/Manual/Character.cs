using System.Globalization;
using System.Runtime.CompilerServices;
using J2N.Text;

namespace J2N;

/// <summary>
/// Java's Character: code points as numbers, unpaired surrogates included, which Rune does not take. The properties are those of
/// .NET and agree with Java's for every code point both know, but for IsLower and IsUpper: they go by the category, so ª, º,
/// modifier letters, Roman numerals and circled letters are neither, as in Lucene.Net 4.8. Java counts them.
/// </summary>
public static class Character
{
    public const int MinRadix = 2;
    public const int MaxRadix = 36;
    public const int MinCodePoint = 0;
    public const int MinSupplementaryCodePoint = 0x10000;
    public const int MaxCodePoint = 0x10FFFF;
    public const char MinSurrogate = '\uD800', MinHighSurrogate = '\uD800', MaxHighSurrogate = '\uDBFF';
    public const char MaxSurrogate = '\uDFFF', MinLowSurrogate = '\uDC00', MaxLowSurrogate = '\uDFFF';

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static int CharCount(int codePoint) => codePoint >= MinSupplementaryCodePoint ? 2 : 1;

    public static bool IsSupplementaryCodePoint(int codePoint) => codePoint is >= MinSupplementaryCodePoint and <= MaxCodePoint;

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static int ToCodePoint(char high, char low) => ((high - 0xD800) << 10) + (low - 0xDC00) + MinSupplementaryCodePoint;

    public static int CodePointAt(ReadOnlySpan<char> text, int index)
    {
        char c = text[index];
        return char.IsHighSurrogate(c) && index + 1 < text.Length && char.IsLowSurrogate(text[index + 1]) ? ToCodePoint(c, text[index + 1]) : c;
    }

    public static int CodePointAt(this string text, int index) => CodePointAt(text.AsSpan(), index);

    /// <param name="limit">the end in the array of what may be read</param>
    public static int CodePointAt(char[] text, int index, int limit) => CodePointAt(text.AsSpan(0, limit), index);

    public static int CodePointAt(this ICharSequence text, int index)
    {
        char c = text[index];
        return char.IsHighSurrogate(c) && index + 1 < text.Length && char.IsLowSurrogate(text[index + 1]) ? ToCodePoint(c, text[index + 1]) : c;
    }

    public static int CodePointCount(ReadOnlySpan<char> text)
    {
        int count = text.Length;
        for (int i = 1; i < text.Length; i++)
        {
            if (char.IsSurrogatePair(text[i - 1], text[i]))
            {
                count--;
                i++;
            }
        }

        return count;
    }

    public static int CodePointCount(this string text, int start, int end) => CodePointCount(text.AsSpan(start, end - start));
    public static int CodePointCount(char[] text, int offset, int count) => CodePointCount(text.AsSpan(offset, count));

    public static int CodePointCount(this ICharSequence text, int start, int end)
    {
        int count = 0;
        for (int i = start; i < end; count++)
        {
            i += i + 1 < end && char.IsSurrogatePair(text[i], text[i + 1]) ? 2 : 1;
        }

        return count;
    }

    private static int OffsetByCodePoints(ReadOnlySpan<char> text, int index, int codePointOffset)
    {
        ArgumentOutOfRangeException.ThrowIfGreaterThan((uint)index, (uint)text.Length, nameof(index));
        for (; codePointOffset > 0; codePointOffset--)
        {
            index += index + 1 < text.Length && char.IsSurrogatePair(text[index], text[index + 1]) ? 2 : 1;
            ArgumentOutOfRangeException.ThrowIfGreaterThan(index, text.Length);
        }

        for (; codePointOffset < 0; codePointOffset++)
        {
            index -= index >= 2 && char.IsSurrogatePair(text[index - 2], text[index - 1]) ? 2 : 1;
            ArgumentOutOfRangeException.ThrowIfNegative(index);
        }

        return index;
    }

    public static int OffsetByCodePoints(this string text, int index, int codePointOffset) => OffsetByCodePoints(text.AsSpan(), index, codePointOffset);

    public static int OffsetByCodePoints(char[] text, int start, int count, int index, int codePointOffset) =>
        start + OffsetByCodePoints(text.AsSpan(start, count), index - start, codePointOffset);

    public static char[] ToChars(int codePoint)
    {
        char[] chars = new char[CharCount(codePoint)];
        ToChars(codePoint, chars, 0);
        return chars;
    }

    public static int ToChars(int codePoint, char[] destination, int index)
    {
        if ((uint)codePoint > MaxCodePoint)
            throw new ArgumentException("not a code point: " + codePoint.ToString("X", CultureInfo.InvariantCulture));
        if (codePoint < MinSupplementaryCodePoint)
        {
            destination[index] = (char)codePoint;
            return 1;
        }

        destination[index + 1] = (char)(0xDC00 | (codePoint & 0x3FF)); // the last one first: nothing is written where there is no room for both
        destination[index] = (char)(0xD800 + ((codePoint - MinSupplementaryCodePoint) >> 10));
        return 2;
    }

    public static UnicodeCategory GetType(int codePoint) => CharUnicodeInfo.GetUnicodeCategory(codePoint);
    public static UnicodeCategory GetType(char c) => CharUnicodeInfo.GetUnicodeCategory(c);
    public static bool IsLetter(int codePoint) => GetType(codePoint) <= UnicodeCategory.OtherLetter;
    public static bool IsLetter(char c) => char.IsLetter(c);
    public static bool IsDigit(int codePoint) => GetType(codePoint) == UnicodeCategory.DecimalDigitNumber;
    public static bool IsDigit(char c) => char.IsDigit(c);
    public static bool IsLetterOrDigit(int codePoint) => GetType(codePoint) is <= UnicodeCategory.OtherLetter or UnicodeCategory.DecimalDigitNumber;
    public static bool IsLetterOrDigit(char c) => char.IsLetterOrDigit(c);
    public static bool IsLower(int codePoint) => GetType(codePoint) == UnicodeCategory.LowercaseLetter;
    public static bool IsLower(char c) => char.IsLower(c);
    public static bool IsUpper(int codePoint) => GetType(codePoint) == UnicodeCategory.UppercaseLetter;
    public static bool IsUpper(char c) => char.IsUpper(c);

    /// <summary>
    /// Not what .NET calls white space: a space that does not break is none, and the separators U+001C to U+001F are
    /// </summary>
    public static bool IsWhiteSpace(int codePoint) => codePoint <= ' '
        ? codePoint is ' ' or >= 0x09 and <= 0x0D or >= 0x1C and <= 0x1F
        : GetType(codePoint) is UnicodeCategory.SpaceSeparator or UnicodeCategory.LineSeparator or UnicodeCategory.ParagraphSeparator && codePoint is not (0xA0 or 0x2007 or 0x202F);

    public static bool IsWhiteSpace(char c) => IsWhiteSpace((int)c);

    /// <summary>The value of a digit or a Latin letter, also a full-width one, in a number with this radix, or -1</summary>
    public static int Digit(char c, int radix)
    {
        int value = c switch
        {
            >= 'a' and <= 'z' => c - 'a' + 10,
            >= 'A' and <= 'Z' => c - 'A' + 10,
            >= '\uFF41' and <= '\uFF5A' => c - '\uFF41' + 10,
            >= '\uFF21' and <= '\uFF3A' => c - '\uFF21' + 10,
            _ => char.IsDigit(c) ? CharUnicodeInfo.GetDecimalDigitValue(c) : -1,
        };
        return value < radix ? value : -1;
    }

    // what CharUtils calls: Java knows no culture here either, and changes the two Turkish letters
    internal static int ToLower(int codePoint) => codePoint switch
    {
        0x130 => 'i',
        < MinSupplementaryCodePoint => char.ToLowerInvariant((char)codePoint),
        _ => System.Text.Rune.ToLowerInvariant(new System.Text.Rune(codePoint)).Value,
    };

    internal static int ToUpper(int codePoint) => codePoint switch
    {
        0x131 => 'I',
        < MinSupplementaryCodePoint => char.ToUpperInvariant((char)codePoint),
        _ => System.Text.Rune.ToUpperInvariant(new System.Text.Rune(codePoint)).Value,
    };
}
