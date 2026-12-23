using J2N;
using J2N.IO;
using J2N.Text;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace J2N;

public static class StringUtils
{
    public static bool EqualsIgnoreCase(this string left, string right)
    {
        return String.Equals(left, right, StringComparison.InvariantCultureIgnoreCase);
    }
    public static string ReplaceAll(this string str, string before, string after)
    {
        return new Matcher(new Regex(before), str).ReplaceAll(after);
    }
    public static string ToLowerCase(this string str, CultureInfo culture)
    {
        string lower = str.ToLower(culture);
        if (lower.IndexOf('\u0130') >= 0 && culture.TwoLetterISOLanguageName is not ("tr" or "az"))
            return lower.Replace("\u0130", "i\u0307", StringComparison.Ordinal);
        return lower;
    }
    public static string ToUpperCase(this string str, CultureInfo format)
    {
        string upper = str.ToUpper(format);
        if (upper.IndexOf('\u00df') >= 0)
            return upper.Replace("\u00df", "SS", StringComparison.Ordinal);
        return upper;
    }
    public static string ReplaceFirst(this string str, string val, string repl)
    {
        return new Matcher(new Regex(val), str).ReplaceFirst(repl);
    }
    public static string[] SplitRegex(this string str, string val)
    {
        var regex = new Regex(val);
        if (!regex.IsMatch(str))
            return [str];
        var parts = regex.Split(str);
        int end = parts.Length;
        while (end > 0 && parts[end - 1].Length == 0)
            end--;
        return end == parts.Length ? parts : parts[..end];
    }
    public static string[] SplitJava(this string str, string separator)
    {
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
        bool useBigEndian = !BitConverter.IsLittleEndian;
        Encoding utf32 = new UTF32Encoding(useBigEndian, false, true);
        byte[] octets = utf32.GetBytes(s);

        for (int i = 0; i < octets.Length; i += 4)
        {
            int codePoint = BitConverter.ToInt32(octets, i);
            yield return codePoint;
        }
    }
    public static void GetChars(this string str, int start, int end, char[] dest, int position)
    {
        if (start < 0)
            throw new IndexOutOfRangeException();
        if (end < 0)
            throw new IndexOutOfRangeException();
        if (start > end)
            throw new IndexOutOfRangeException();

        str.CopyTo(start, dest, position, end - start);
    }
    public static void GetChars(this StringBuilder str, int start, int end, char[] dest, int idx)
    {
        if (start < 0 || end < 0 || start > end || end > str.Length)
            throw new IndexOutOfRangeException();

        str.CopyTo(start, dest, idx, end - start);
    }
    public static IEnumerable<int> CodePoints(this ICharSequence str)
    {
        throw new NotImplementedException();
    }
    public static string SubstringFromTo(this string str,int start, int end)
    {
        return str.Substring(start, end - start);
    }
    public static string Strip(this string str)
    {
        return str.Trim();
    }
    public static bool IsBlank(this string str)
    {
        return string.IsNullOrWhiteSpace(str);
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
        var dst = new char[end - start];
        str.CopyTo(start,dst,0, dst.Length);
        return new string(dst);
    }
    public static string Repeat(this string str, int times)
    {
        return string.Join(string.Empty, Enumerable.Repeat(str, times));
    }
    public static void SetCharAt(this StringBuilder str, int pos, char ch)
    {
        str[pos] = ch;
    }
    public static void DeleteCharAt(this StringBuilder str, int pos)
    {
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
