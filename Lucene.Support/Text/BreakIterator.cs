using System.Globalization;
using System.Text;

namespace Lucene.Support;

public abstract class BreakIterator : ICloneable
{
    public static int Done => -1;

    private string text = string.Empty;
    private int[] boundaries = new[] { 0 };
    private int pos;

    public static BreakIterator GetSentenceInstance(CultureInfo culture)
    {
        return new SentenceBreakIterator();
    }

    public static BreakIterator GetSentenceInstance(Locale locale)
    {
        return new SentenceBreakIterator();
    }

    public static BreakIterator GetWordInstance(Locale locale)
    {
        return new WordBreakIterator();
    }

    public virtual object Clone()
    {
        return MemberwiseClone();
    }

    public int Current()
    {
        return pos < 0 || pos >= boundaries.Length ? Done : boundaries[pos];
    }

    public bool IsBoundary(int offset)
    {
        if (offset < 0 || offset > text.Length)
            throw new ArgumentException($"offset out of bounds: {offset}");
        int idx = Array.BinarySearch(boundaries, offset);
        if (idx >= 0)
        {
            pos = idx;
            return true;
        }
        pos = ~idx;
        return false;
    }

    public int Next()
    {
        if (pos + 1 >= boundaries.Length)
        {
            pos = boundaries.Length - 1;
            return Done;
        }
        return boundaries[++pos];
    }

    public int Last()
    {
        pos = boundaries.Length - 1;
        return boundaries[pos];
    }

    public int Following(int offset)
    {
        if (offset < 0 || offset > text.Length)
            throw new ArgumentException($"offset out of bounds: {offset}");
        int idx = Array.BinarySearch(boundaries, offset);
        int nextIdx = idx >= 0 ? idx + 1 : ~idx;
        if (nextIdx >= boundaries.Length)
        {
            pos = boundaries.Length - 1;
            return Done;
        }
        pos = nextIdx;
        return boundaries[pos];
    }

    public void SetText(string newText)
    {
        ArgumentNullException.ThrowIfNull(newText);
        text = newText;
        boundaries = ComputeBoundaries(text);
        pos = 0;
    }

    public void SetText(CharacterIterator newText)
    {
        ArgumentNullException.ThrowIfNull(newText);
        int length = Math.Max(0, newText.GetEndIndex() - newText.GetBeginIndex());
        if (length == 0)
        {
            SetText(string.Empty);
            return;
        }
        var sb = new StringBuilder(length);
        for (char c = newText.First(); c != CharacterIterator.Done; c = newText.Next())
            sb.Append(c);
        SetText(sb.ToString());
    }

    protected abstract int[] ComputeBoundaries(string s);

    private static bool IsLineSep(char c) =>
        c is '\n' or '\r' or '\u0085' or '\u2028' or '\u2029';

    private static bool IsATerm(char c) =>
        c is '.' or '\u2024' or '\uFE52' or '\uFF0E';

    private static bool IsSTerm(char c) =>
        c is '!' or '?' or '\u0589' or '\u061F' or '\u06D4' or '\u0700' or '\u0701' or '\u0702'
            or '\u1362' or '\u166E' or '\u1803' or '\u1809' or '\u2CF9' or '\u2CFE' or '\u3002'
            or '\uFE56' or '\uFE57' or '\uFF01' or '\uFF1F' or '\uFF61';

    private static bool IsClose(char c)
    {
        if (c is '"' or '\'')
            return true;
        var cat = CharUnicodeInfo.GetUnicodeCategory(c);
        return cat is UnicodeCategory.OpenPunctuation
            or UnicodeCategory.ClosePunctuation
            or UnicodeCategory.InitialQuotePunctuation
            or UnicodeCategory.FinalQuotePunctuation;
    }

    private static bool IsSp(char c) =>
        !IsLineSep(c) && char.IsWhiteSpace(c);

    private static bool IsSContinue(char c) =>
        c is ',' or ':' or ';' or '-' or '\u2013' or '\u2014' or '\u055D' or '\u060C' or '\u060D';

    private static bool IsExtendOrFormat(int cp)
    {
        var cat = Rune.GetUnicodeCategory(new Rune(cp));
        return cat is UnicodeCategory.NonSpacingMark
            or UnicodeCategory.SpacingCombiningMark
            or UnicodeCategory.Format;
    }

    private static int NextRune(string s, int index, out int step)
    {
        if (char.IsHighSurrogate(s[index]) && index + 1 < s.Length && char.IsLowSurrogate(s[index + 1]))
        {
            step = 2;
            return char.ConvertToUtf32(s[index], s[index + 1]);
        }
        step = 1;
        return s[index];
    }

    private sealed class SentenceBreakIterator : BreakIterator
    {
        protected override int[] ComputeBoundaries(string s)
        {
            if (s.Length == 0)
                return new[] { 0 };

            var result = new List<int> { 0 };
            int i = 0;
            while (i < s.Length)
            {
                char c = s[i];
                if (IsLineSep(c))
                {
                    if (c == '\r' && i + 1 < s.Length && s[i + 1] == '\n')
                        i += 2;
                    else
                        i += 1;
                    AddBoundary(result, i);
                    continue;
                }

                bool aTerm = IsATerm(c);
                bool sTerm = !aTerm && IsSTerm(c);
                if (aTerm || sTerm)
                {
                    int j = i + 1;
                    while (j < s.Length && IsClose(s[j]))
                        j++;
                    bool sawSp = false;
                    while (j < s.Length && IsSp(s[j]))
                    {
                        sawSp = true;
                        j++;
                    }
                    if (j >= s.Length)
                    {
                        AddBoundary(result, s.Length);
                        break;
                    }
                    if (IsLineSep(s[j]))
                    {
                        i = j;
                        continue;
                    }
                    if (IsATerm(s[j]) || IsSTerm(s[j]) || IsSContinue(s[j]))
                    {
                        i = j;
                        continue;
                    }
                    if (aTerm)
                    {
                        char next = s[j];
                        var cat = CharUnicodeInfo.GetUnicodeCategory(next);
                        bool startsSentence = sawSp && (cat is UnicodeCategory.UppercaseLetter
                            or UnicodeCategory.TitlecaseLetter
                            or UnicodeCategory.OtherLetter);
                        if (startsSentence)
                            AddBoundary(result, j);
                        i = j;
                        continue;
                    }
                    AddBoundary(result, j);
                    i = j;
                    continue;
                }

                i += char.IsHighSurrogate(c) && i + 1 < s.Length && char.IsLowSurrogate(s[i + 1]) ? 2 : 1;
            }
            AddBoundary(result, s.Length);
            return result.ToArray();
        }
    }

    private sealed class WordBreakIterator : BreakIterator
    {
        private enum WordClass { Other, Letter, Digit, Mid }

        private static WordClass Classify(int cp)
        {
            if (cp <= 0xFFFF && char.IsSurrogate((char)cp))
                return WordClass.Other;
            var rune = new Rune(cp);
            if (Rune.IsLetter(rune))
                return WordClass.Letter;
            if (Rune.IsDigit(rune))
                return WordClass.Digit;
            return WordClass.Other;
        }

        protected override int[] ComputeBoundaries(string s)
        {
            if (s.Length == 0)
                return new[] { 0 };

            var result = new List<int> { 0 };
            int i = 0;
            WordClass prev = WordClass.Other;
            bool first = true;
            while (i < s.Length)
            {
                int cp = NextRune(s, i, out int step);
                if (!first && cp <= 0x10FFFF && !(cp <= 0xFFFF && char.IsSurrogate((char)cp)) && IsExtendOrFormat(cp))
                {
                    i += step;
                    continue;
                }
                WordClass cur = Classify(cp);
                if (!first)
                {
                    bool sameWord = (cur == WordClass.Letter || cur == WordClass.Digit)
                        && (prev == WordClass.Letter || prev == WordClass.Digit);
                    bool crlf = s[i - 1] == '\r' && cp == '\n';
                    if (!sameWord && !crlf)
                        AddBoundary(result, i);
                }
                prev = cur;
                first = false;
                i += step;
            }
            AddBoundary(result, s.Length);
            return result.ToArray();
        }
    }

    private static void AddBoundary(List<int> list, int offset)
    {
        if (list[list.Count - 1] != offset)
            list.Add(offset);
    }
}
