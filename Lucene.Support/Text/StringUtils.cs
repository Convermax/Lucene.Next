using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace Lucene.Support;

public static class StringUtils
{
    public static bool EqualsIgnoreCase(this string left, string right)
    {
        if (left is null)
            throw new NullReferenceException();
        if (ReferenceEquals(left, right))
            return true;
        if (right is null || left.Length != right.Length)
            return false;
        for (int i = 0; i < left.Length; i++)
        {
            char c1 = left[i];
            char c2 = right[i];
            if (c1 == c2)
                continue;
            char u1 = CharUtils.ToUpper(c1);
            char u2 = CharUtils.ToUpper(c2);
            if (u1 == u2)
                continue;
            if (CharUtils.ToLower(u1) == CharUtils.ToLower(u2))
                continue;
            return false;
        }
        return true;
    }

    /// <summary>
    /// Java's hashCode(). GetHashCode gives another number in every process, so nothing that is written or has to come out the same again may follow it
    /// </summary>
    public static int HashCode(this string str)
    {
        int hash = 0;
        foreach (char c in str)
            hash = 31 * hash + c;
        return hash;
    }

    public static string ReplaceAll(this string str, string before, string after)
    {
        return new Matcher(new Regex(before), str).ReplaceAll(after);
    }

    public static string ToLowerCase(this string str, CultureInfo culture)
    {
        string input = str;
        if (input.IndexOf('\u03A3') >= 0)
            input = ApplyGreekFinalSigma(input);
        if (input.IndexOf('\u0130') >= 0 && culture.TwoLetterISOLanguageName is not ("tr" or "az"))
            input = input.Replace("\u0130", "i\u0307", StringComparison.Ordinal);
        return input.ToLower(culture);
    }

    private static bool IsCased(char c)
    {
        var cat = CharUnicodeInfo.GetUnicodeCategory(c);
        return cat is UnicodeCategory.UppercaseLetter or UnicodeCategory.LowercaseLetter or UnicodeCategory.TitlecaseLetter;
    }

    private static bool IsCaseIgnorable(char c)
    {
        var cat = CharUnicodeInfo.GetUnicodeCategory(c);
        return cat is UnicodeCategory.NonSpacingMark or UnicodeCategory.EnclosingMark or UnicodeCategory.Format
            or UnicodeCategory.ModifierLetter or UnicodeCategory.ModifierSymbol
            || c is '\'' or '.' or ':' or '\u00B7' or '\u2019';
    }

    private static bool IsFinalSigma(string src, int index)
    {
        bool precededByCased = false;
        for (int i = index - 1; i >= 0; i--)
        {
            char c = src[i];
            if (IsCaseIgnorable(c))
                continue;
            precededByCased = IsCased(c);
            break;
        }
        if (!precededByCased)
            return false;
        for (int i = index + 1; i < src.Length; i++)
        {
            char c = src[i];
            if (IsCaseIgnorable(c))
                continue;
            if (IsCased(c))
                return false;
            break;
        }
        return true;
    }

    private static string ApplyGreekFinalSigma(string src)
    {
        char[]? chars = null;
        for (int i = 0; i < src.Length; i++)
        {
            if (src[i] == '\u03A3' && IsFinalSigma(src, i))
            {
                chars ??= src.ToCharArray();
                chars[i] = '\u03C2';
            }
        }
        return chars is null ? src : new string(chars);
    }

    public static string ToUpperCase(this string str, CultureInfo format)
    {
        string upper = str.ToUpper(format);
        if (upper.IndexOf('\u00df') >= 0)
            upper = upper.Replace("\u00df", "SS", StringComparison.Ordinal);
        if (upper.IndexOf('\u0131') >= 0)
            upper = upper.Replace('\u0131', 'I');
        return upper;
    }

    public static string ReplaceFirst(this string str, string val, string repl)
    {
        return new Matcher(new Regex(val), str).ReplaceFirst(repl);
    }

    public static string[] SplitRegex(this string str, string val)
    {
        var regex = new Regex(val);
        var match = regex.Match(str);
        if (!match.Success)
            return [str];

        var list = new List<string>();
        int index = 0;
        while (match.Success)
        {
            if (index == 0 && match.Index == 0 && match.Length == 0)
            {
                match = match.NextMatch();
                continue;
            }
            list.Add(str.Substring(index, match.Index - index));
            index = match.Index + match.Length;
            match = match.NextMatch();
        }
        if (index == 0)
            return [str];
        list.Add(str.Substring(index));
        int end = list.Count;
        while (end > 0 && list[end - 1].Length == 0)
            end--;
        return end == list.Count ? list.ToArray() : list.GetRange(0, end).ToArray();
    }

    public static string[] SplitJava(this string str, string separator)
    {
        if (separator.Length == 0)
        {
            if (str.Length == 0)
                return [str];
            var chars = new string[str.Length];
            for (int i = 0; i < str.Length; i++)
                chars[i] = str[i].ToString();
            return chars;
        }
        if (!str.Contains(separator, StringComparison.Ordinal))
            return [str];
        string[] parts = str.Split(separator);
        int end = parts.Length;
        while (end > 0 && parts[end - 1].Length == 0)
            end--;
        return end == parts.Length ? parts : parts[..end];
    }

    public static void AppendFromTo(this StringBuilder sb, string val, int start, int end)
    {
        sb.Append(val, start, end - start);
    }

    public static bool IsEmpty(this string list)
    {
        return list.Length == 0;
    }

    public static bool IsEmpty(this StringBuilder s)
    {
        return s.Length == 0;
    }

    public static IEnumerable<int> CodePoints(this string s)
    {
        ArgumentNullException.ThrowIfNull(s);
        for (int i = 0; i < s.Length; i++)
        {
            char c1 = s[i];
            if (char.IsHighSurrogate(c1) && i + 1 < s.Length)
            {
                char c2 = s[i + 1];
                if (char.IsLowSurrogate(c2))
                {
                    i++;
                    yield return char.ConvertToUtf32(c1, c2);
                    continue;
                }
            }
            yield return c1;
        }
    }

    public static void GetChars(this string str, int start, int end, char[] dest, int position)
    {
        if (start < 0 || start > end || end > str.Length)
            throw new IndexOutOfRangeException();
        ArgumentNullException.ThrowIfNull(dest);
        if (position < 0 || position > dest.Length - (end - start))
            throw new IndexOutOfRangeException();

        str.CopyTo(start, dest, position, end - start);
    }

    public static void GetChars(this StringBuilder str, int start, int end, char[] dest, int idx)
    {
        if (start < 0 || end < 0 || start > end || end > str.Length)
            throw new IndexOutOfRangeException();
        ArgumentNullException.ThrowIfNull(dest);
        if (idx < 0 || idx > dest.Length - (end - start))
            throw new IndexOutOfRangeException();

        str.CopyTo(start, dest, idx, end - start);
    }

    public static string SubstringFromTo(this string str, int start, int end)
    {
        return str.Substring(start, end - start);
    }

    public static string Strip(this string str)
    {
        int start = 0;
        int end = str.Length;
        while (start < end)
        {
            int cp = Character.CodePointAt(str, start);
            if (!Character.IsWhiteSpace(cp))
                break;
            start += Character.CharCount(cp);
        }
        while (end > start)
        {
            int cp = str[end - 1];
            int step = 1;
            if (char.IsLowSurrogate((char)cp) && end >= 2 && char.IsHighSurrogate(str[end - 2]))
            {
                cp = char.ConvertToUtf32(str[end - 2], (char)cp);
                step = 2;
            }
            if (!Character.IsWhiteSpace(cp))
                break;
            end -= step;
        }
        return start == 0 && end == str.Length ? str : str.Substring(start, end - start);
    }

    public static bool IsBlank(this string str)
    {
        for (int i = 0; i < str.Length;)
        {
            int cp = Character.CodePointAt(str, i);
            if (!Character.IsWhiteSpace(cp))
                return false;
            i += Character.CharCount(cp);
        }
        return true;
    }

    public static ICharSequence SubSequence(this string str, int start, int end)
    {
        return CharBuffer.Wrap(str.Substring(start, end - start));
    }

    public static ICharSequence SubSequence(this ICharSequence str, int start, int end)
    {
        return str.Subsequence(start, end - start);
    }

    public static string Substring(this StringBuilder str, int start, int end)
    {
        if (start < 0 || start > end || end > str.Length)
            throw new IndexOutOfRangeException();
        var dst = new char[end - start];
        str.CopyTo(start, dst, 0, dst.Length);
        return new string(dst);
    }

    public static string Repeat(this string str, int times)
    {
        ArgumentNullException.ThrowIfNull(str);
        if (times < 0)
            throw new ArgumentException($"count is negative: {times}");
        if (times == 0 || str.Length == 0)
            return string.Empty;
        if (times == 1)
            return str;
        return string.Create(checked(str.Length * times), (str, times), static (span, state) =>
        {
            var src = state.str.AsSpan();
            for (int i = 0; i < state.times; i++)
                src.CopyTo(span.Slice(i * src.Length, src.Length));
        });
    }

    public static void SetCharAt(this StringBuilder str, int pos, char ch)
    {
        if (pos < 0 || pos >= str.Length)
            throw new IndexOutOfRangeException();
        str[pos] = ch;
    }

    public static void DeleteCharAt(this StringBuilder str, int pos)
    {
        if (pos < 0 || pos >= str.Length)
            throw new IndexOutOfRangeException();
        str.Delete(pos, 1);
    }

    public static char CharAt(this StringBuilder str, int pos)
    {
        return str[pos];
    }

    public static Encoding Charset(this Encoding enc)
    {
        return enc;
    }

    public static string Name(this Encoding enc)
    {
        return enc.WebName.ToUpperInvariant();
    }
}
