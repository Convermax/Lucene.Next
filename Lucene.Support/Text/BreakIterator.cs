// Clean-room implementation from public Java SE BreakIterator docs, Unicode UAX #29/#14, and black-box checks against JDK 25.
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text;

namespace Lucene.Support;

public abstract class BreakIterator : ICloneable
{
    public const int Done = -1;

    protected BreakIterator()
    {
    }

    public static BreakIterator GetWordInstance() => new WordBreakIterator();
    public static BreakIterator GetWordInstance(CultureInfo culture) => new WordBreakIterator();
    public static BreakIterator GetWordInstance(Locale locale) => new WordBreakIterator();

    public static BreakIterator GetSentenceInstance() => new SentenceBreakIterator();
    public static BreakIterator GetSentenceInstance(CultureInfo culture) => new SentenceBreakIterator();
    public static BreakIterator GetSentenceInstance(Locale locale) => new SentenceBreakIterator();

    public static BreakIterator GetLineInstance() => new LineBreakIterator();
    public static BreakIterator GetLineInstance(CultureInfo culture) => new LineBreakIterator();
    public static BreakIterator GetLineInstance(Locale locale) => new LineBreakIterator();

    public abstract int First();
    public abstract int Last();
    public abstract int Next(int n);
    public abstract int Next();
    public abstract int Previous();
    public abstract int Following(int offset);

    public virtual int Preceding(int offset)
    {
        int pos = Following(offset);
        while (pos >= offset && pos != Done)
            pos = Previous();
        return pos;
    }

    public virtual bool IsBoundary(int offset)
    {
        if (offset == 0)
        {
            First();
            return true;
        }
        int match = Following(offset - 1);
        if (match == Done)
            throw new ArgumentException($"offset out of bounds: {offset}");
        return match == offset;
    }

    public abstract int Current { get; }

    public abstract CharacterIterator GetText();

    public virtual void SetText(string newText)
    {
        ArgumentNullException.ThrowIfNull(newText);
        SetText(new StringCharacterIterator(newText));
    }

    public abstract void SetText(CharacterIterator newText);

    public virtual object Clone()
    {
        return MemberwiseClone();
    }

    private abstract class RuleBreakIterator : BreakIterator
    {
        protected CharacterIterator? textIter;
        protected string? rawString = string.Empty;
        protected char[]? rawChars;
        protected int begin;
        protected int end;
        protected int pos;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        protected ReadOnlySpan<char> GetSlice() =>
            rawString is not null
                ? rawString.AsSpan(begin, end - begin)
                : rawChars.AsSpan(0, end - begin);

        public override int Current => pos;

        public override CharacterIterator GetText()
        {
            if (textIter is null)
                textIter = new StringCharacterIterator(rawString!, begin, end, pos);
            else
                textIter.SetIndex(pos);
            return textIter;
        }

        public override void SetText(string newText)
        {
            ArgumentNullException.ThrowIfNull(newText);
            rawString = newText;
            rawChars = null;
            begin = 0;
            end = newText.Length;
            pos = 0;
            textIter = null;
        }

        public override void SetText(CharacterIterator newText)
        {
            ArgumentNullException.ThrowIfNull(newText);
            textIter = newText;
            begin = newText.BeginIndex;
            end = newText.EndIndex;
            int len = end - begin;
            if (newText is StringCharacterIterator sci)
            {
                rawString = sci.RawText;
                rawChars = null;
            }
            else if (len <= 0)
            {
                rawString = string.Empty;
                rawChars = null;
            }
            else
            {
                char[] buf = new char[len];
                char c = newText.First();
                for (int i = 0; i < len && c != CharacterIterator.Done; i++)
                {
                    buf[i] = c;
                    c = newText.Next();
                }
                rawString = null;
                rawChars = buf;
            }
            pos = begin;
            textIter.SetIndex(begin);
        }

        public override object Clone()
        {
            var copy = (RuleBreakIterator)MemberwiseClone();
            if (textIter is not null)
                copy.textIter = (CharacterIterator)textIter.Clone();
            return copy;
        }

        public override int First()
        {
            pos = begin;
            return pos;
        }

        public override int Last()
        {
            pos = end;
            return pos;
        }

        public override int Next(int n)
        {
            int result = Current;
            if (n > 0)
            {
                for (; n > 0 && result != Done; n--)
                    result = Next();
            }
            else if (n < 0)
            {
                for (; n < 0 && result != Done; n++)
                    result = Previous();
            }
            return result;
        }

        public override int Previous()
        {
            if (pos <= begin)
                return Done;
            pos = begin + PrevBreak(GetSlice(), pos - begin);
            return pos;
        }

        public override int Following(int offset)
        {
            if (offset < begin || offset > end)
                throw new ArgumentException($"offset out of bounds: {offset}");
            if (offset == end)
            {
                pos = end;
                return Done;
            }
            int rel = offset - begin;
            int curRel = pos - begin;
            ReadOnlySpan<char> s = GetSlice();
            // pos is always a valid boundary, so left-to-right Following can resume from pos.
            int p = rel >= curRel ? curRel : SafeSyncBefore(s, rel);
            while (p <= rel)
                p = NextBreak(s, p);
            pos = begin + p;
            return pos;
        }

        public override int Preceding(int offset)
        {
            if (offset < begin || offset > end)
                throw new ArgumentException($"offset out of bounds: {offset}");
            if (offset == begin)
            {
                pos = begin;
                return Done;
            }
            pos = begin + PrevBreak(GetSlice(), offset - begin);
            return pos;
        }

        public override bool IsBoundary(int offset)
        {
            if (offset < begin || offset > end)
                throw new ArgumentException($"offset out of bounds: {offset}");
            if (offset == begin)
            {
                pos = begin;
                return true;
            }
            return Following(offset - 1) == offset;
        }

        protected abstract int NextBreak(ReadOnlySpan<char> s, int start);
        protected abstract int SafeSyncBefore(ReadOnlySpan<char> s, int relPos);

        private int PrevBreak(ReadOnlySpan<char> s, int relPos)
        {
            int p = SafeSyncBefore(s, relPos - 1);
            while (true)
            {
                int next = NextBreak(s, p);
                if (next >= relPos)
                    return p;
                p = next;
            }
        }
    }

    // ---- Word BreakIterator ----
    private sealed class WordBreakIterator : RuleBreakIterator
    {
        private const byte WOther = 0;
        private const byte WLet = 1;
        private const byte WDig = 2;
        private const byte WMidLet = 3;      // - _ dashes
        private const byte WMidBoth = 4;     // " '
        private const byte WDot = 5;         // .
        private const byte WMidNum = 6;      // , U+066B
        private const byte WPreNum = 7;      // currency symbols, #
        private const byte WPostNum = 8;     // % & cent permille
        private const byte WExtend = 9;      // combining marks
        private const byte WKanaMark = 10;   // U+3099 U+309A
        private const byte WFormat = 11;     // Cf
        private const byte WSpace = 12;      // tab, space, nbsp, Unicode spaces
        private const byte WCR = 13;         // \r
        private const byte WLF = 14;         // \n \f U+2028 U+2029
        private const byte WKanji = 15;      // BMP CJK ideographs + U+3005
        private const byte WKata = 16;       // Katakana
        private const byte WHira = 17;       // Hiragana
        private const byte WKanaLong = 18;   // U+309B U+309C U+30FB U+30FC
        private const byte WDanda = 19;      // U+0964 U+0965
        private const byte WCtrl = 20;       // U+000B U+0085
        private const byte WSoftHyphen = 21; // U+00AD

        // BMP lookup table built once on first use; supplementary code points use Rune classification.
        private static readonly byte[] Table = BuildTable();

        private static byte[] BuildTable()
        {
            var t = new byte[65536];
            for (int i = 0; i < 65536; i++)
                t[i] = ClassifyBmp((char)i);
            return t;
        }

        private static byte ClassifyBmp(char c)
        {
            if (c == '\r') return WCR;
            if (c is '\n' or '\f' or '\u2028' or '\u2029') return WLF;
            if (c is '\u000B' or '\u0085') return WCtrl;
            if (c is '\t' or ' ' or '\u00A0' or '\u1680' or (>= '\u2000' and <= '\u200A') or '\u202F' or '\u205F' or '\u3000') return WSpace;
            if (c is '"' or '\'') return WMidBoth;
            if (c == '.') return WDot;
            if (c is ',' or '\u066B') return WMidNum;
            if (c is '\u0964' or '\u0965') return WDanda;
            if (c is '\u3099' or '\u309A') return WKanaMark;
            if (c is '\u309B' or '\u309C' or '\u30FB' or '\u30FC') return WKanaLong;
            if (c is '\u3005' or (>= '\u4E00' and <= '\u9FA5') or (>= '\uF900' and <= '\uFA2D')) return WKanji;
            if (c is (>= '\u30A1' and <= '\u30FA') or '\u30FD' or '\u30FE') return WKata;
            if (c is (>= '\u3041' and <= '\u3094') or '\u309D' or '\u309E') return WHira;
            if (c is '\u0023' or '\u0024' or '\u00A3' or '\u00A4' or '\u00A5' or '\u058F' or '\u060B' or '\u07FE' or '\u07FF'
                or '\u09F2' or '\u09F3' or '\u09FB' or '\u0AF1' or '\u0BF9' or '\u0E3F' or '\u17DB'
                or (>= '\u20A0' and <= '\u20C0') or '\uA838' or '\uFDFC' or '\uFE69' or '\uFF04'
                or '\uFFE0' or '\uFFE1' or '\uFFE5' or '\uFFE6') return WPreNum;
            if (c is '\u0025' or '\u0026' or '\u00A2' or '\u066A' or '\u2030' or '\u2031') return WPostNum;
            if (c is '\u002D' or '\u005F' or '\u058A' or '\u05BE' or '\u1400' or '\u1806'
                or (>= '\u2010' and <= '\u2015') or '\u2027' or '\u203F' or '\u2040' or '\u2054'
                or '\u2E17' or '\u2E1A' or '\u2E3A' or '\u2E3B' or '\u2E40' or '\u2E5D'
                or '\u301C' or '\u3030' or '\u30A0'
                or (>= '\uFE31' and <= '\uFE34') or (>= '\uFE4D' and <= '\uFE4F')
                or '\uFE58' or '\uFE63' or '\uFF0D' or '\uFF3F') return WMidLet;
            if (c == '\u00AD') return WSoftHyphen;
            if (char.IsSurrogate(c)) return WOther;

            UnicodeCategory cat = CharUnicodeInfo.GetUnicodeCategory(c);
            return cat switch
            {
                UnicodeCategory.NonSpacingMark or UnicodeCategory.SpacingCombiningMark or UnicodeCategory.EnclosingMark => WExtend,
                UnicodeCategory.Format => WFormat,
                UnicodeCategory.DecimalDigitNumber => WDig,
                UnicodeCategory.UppercaseLetter or UnicodeCategory.LowercaseLetter or UnicodeCategory.TitlecaseLetter
                    or UnicodeCategory.ModifierLetter or UnicodeCategory.OtherLetter
                    or UnicodeCategory.LetterNumber or UnicodeCategory.OtherNumber => WLet,
                _ => WOther,
            };
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static byte ClassAt(ReadOnlySpan<char> s, int i, out int step)
        {
            char c = s[i];
            if ((uint)(c - 0xD800) > 0x07FF)
            {
                step = 1;
                return Table[c];
            }
            return ClassSurrogate(s, i, c, out step);
        }

        private static byte ClassSurrogate(ReadOnlySpan<char> s, int i, char c, out int step)
        {
            if (char.IsHighSurrogate(c) && i + 1 < s.Length && char.IsLowSurrogate(s[i + 1]))
            {
                step = 2;
                UnicodeCategory cat = Rune.GetUnicodeCategory(new Rune(c, s[i + 1]));
                return cat switch
                {
                    UnicodeCategory.NonSpacingMark or UnicodeCategory.SpacingCombiningMark or UnicodeCategory.EnclosingMark => WExtend,
                    UnicodeCategory.Format => WFormat,
                    UnicodeCategory.DecimalDigitNumber => WDig,
                    UnicodeCategory.UppercaseLetter or UnicodeCategory.LowercaseLetter or UnicodeCategory.TitlecaseLetter
                        or UnicodeCategory.ModifierLetter or UnicodeCategory.OtherLetter
                        or UnicodeCategory.LetterNumber or UnicodeCategory.OtherNumber => WLet,
                    _ => WOther,
                };
            }
            step = 1;
            return WOther;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static int SkipExtendFormat(ReadOnlySpan<char> s, int i)
        {
            int len = s.Length;
            while (i < len)
            {
                char ch = s[i];
                if (ch < '\u00AD')
                    break;
                if ((uint)(ch - 0xD800) > 0x07FF)
                {
                    byte c = Table[ch];
                    if (c is WExtend or WKanaMark or WFormat)
                    {
                        i++;
                        continue;
                    }
                    break;
                }
                if (ClassSurrogate(s, i, ch, out int step) is WExtend or WKanaMark or WFormat)
                    i += step;
                else
                    break;
            }
            return i;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static int SkipFormatOnly(ReadOnlySpan<char> s, int i)
        {
            int len = s.Length;
            while (i < len)
            {
                char ch = s[i];
                if (ch < '\u0600')
                    break;
                if ((uint)(ch - 0xD800) > 0x07FF)
                {
                    if (Table[ch] == WFormat)
                    {
                        i++;
                        continue;
                    }
                    break;
                }
                if (ClassSurrogate(s, i, ch, out int step) == WFormat)
                    i += step;
                else
                    break;
            }
            return i;
        }

        public override int Next()
        {
            int p = pos;
            int e = end;
            if (p >= e)
                return Done;
            int b = begin;
            ReadOnlySpan<char> s = rawString is not null ? rawString.AsSpan(b, e - b) : rawChars.AsSpan(0, e - b);
            int nextRel = NextWord(s, p - b);
            pos = b + nextRel;
            return pos;
        }

        protected override int NextBreak(ReadOnlySpan<char> s, int start) => NextWord(s, start);

        protected override int SafeSyncBefore(ReadOnlySpan<char> s, int i)
        {
            if (i <= 0) return 0;
            if (i >= s.Length) i = s.Length - 1;
            while (i > 0)
            {
                if (char.IsLowSurrogate(s[i]) && char.IsHighSurrogate(s[i - 1]))
                {
                    i--;
                    if (i == 0) return 0;
                }
                int prevIdx = i >= 2 && char.IsLowSurrogate(s[i - 1]) && char.IsHighSurrogate(s[i - 2]) ? i - 2 : i - 1;
                byte prev = ClassAt(s, prevIdx, out _);
                byte cur = ClassAt(s, i, out _);
                if (prev is WOther or WLF && cur is not (WExtend or WKanaMark or WFormat))
                    return i;
                if (prev is WSpace && cur is WLet or WDig or WKanji or WKata or WHira or WPreNum or WDot)
                    return i;
                i--;
            }
            return 0;
        }

        private static int NextWord(ReadOnlySpan<char> s, int start)
        {
            int len = s.Length;
            if (start >= len) return len;
            byte[] table = Table;
            char ch0 = s[start];
            int i;
            byte c0;
            if ((uint)(ch0 - 0xD800) > 0x07FF)
            {
                c0 = table[ch0];
                i = start + 1;
            }
            else
            {
                c0 = ClassSurrogate(s, start, ch0, out int step0);
                i = start + step0;
            }

            if (c0 == WFormat)
            {
                int p = SkipFormatOnly(s, i);
                if (p >= len) return p;
                ch0 = s[p];
                if ((uint)(ch0 - 0xD800) > 0x07FF)
                {
                    c0 = table[ch0];
                    i = p + 1;
                }
                else
                {
                    c0 = ClassSurrogate(s, p, ch0, out int step0);
                    i = p + step0;
                }
            }

            switch (c0)
            {
                case WLet:
                    while (i < len)
                    {
                        char ch = s[i];
                        if (ch >= '\u0080')
                            break;
                        byte cw = table[ch];
                        if (cw == WLet)
                        {
                            i++;
                            continue;
                        }
                        if (cw is WSpace or WOther)
                            return i;
                        break;
                    }
                    return i < len ? ConsumeAlnum(s, i, WLet, table) : len;
                case WDig:
                    return ConsumeAlnum(s, i, WDig, table);
                case WSpace:
                    while (i < len)
                    {
                        char ch = s[i];
                        if (ch == ' ')
                        {
                            i++;
                            continue;
                        }
                        byte c = (uint)(ch - 0xD800) > 0x07FF ? table[ch] : ClassSurrogate(s, i, ch, out _);
                        int step = (uint)(ch - 0xD800) > 0x07FF ? 1 : (char.IsHighSurrogate(ch) && i + 1 < len && char.IsLowSurrogate(s[i + 1]) ? 2 : 1);
                        if (c is WSpace or WExtend or WKanaMark or WFormat)
                        {
                            i += step;
                            continue;
                        }
                        if (c == WCR)
                        {
                            int p = SkipFormatOnly(s, i + step);
                            if (p < len && ClassAt(s, p, out int s1) == WLF)
                                return SkipFormatOnly(s, p + s1);
                            return p;
                        }
                        if (c == WLF)
                            return SkipFormatOnly(s, i + step);
                        break;
                    }
                    return i;
                case WCR:
                    {
                        int p = SkipFormatOnly(s, i);
                        if (p < len && ClassAt(s, p, out int crStep) == WLF)
                            return SkipFormatOnly(s, p + crStep);
                        return p;
                    }
                case WLF:
                case WCtrl:
                case WExtend:
                case WSoftHyphen:
                    return SkipFormatOnly(s, i);
                case WPreNum:
                case WDot:
                    {
                        int p = SkipFormatOnly(s, i);
                        if (p < len && ClassAt(s, p, out int stepD) == WDig)
                            return ConsumeAlnum(s, p + stepD, WDig, table);
                        return SkipExtendFormat(s, p);
                    }
                case WKanji:
                case WKata:
                case WHira:
                case WKanaLong:
                    return ConsumeCjk(s, i, c0);
                case WKanaMark:
                    {
                        int p = SkipFormatOnly(s, i);
                        while (p < len)
                        {
                            byte nc = ClassAt(s, p, out int ns);
                            if (nc is WKanaMark or WFormat)
                            {
                                p += ns;
                                continue;
                            }
                            if (nc is WKata or WHira or WKanaLong)
                                return ConsumeCjk(s, p + ns, nc);
                            break;
                        }
                        return p;
                    }
                default:
                    return SkipExtendFormat(s, i);
            }
        }

        private static int ConsumeCjk(ReadOnlySpan<char> s, int i, byte kind)
        {
            int len = s.Length;
            bool startedWithKana = kind is WKata or WHira;
            bool lastWasKanaLong = false;
            while (i < len)
            {
                byte c = ClassAt(s, i, out int step);
                if (c is WExtend or WKanaMark or WFormat)
                {
                    if (c == WExtend)
                        return lastWasKanaLong ? i : SkipFormatOnly(s, i + step);
                    i += step;
                    continue;
                }
                if (c == WKanaLong)
                {
                    if (kind is WKata or WHira or WKanaLong)
                    {
                        lastWasKanaLong = startedWithKana;
                        i += step;
                        continue;
                    }
                    break;
                }
                if (c == kind || (kind == WKanaLong && c is WKata or WHira))
                {
                    kind = c;
                    startedWithKana |= c is WKata or WHira;
                    lastWasKanaLong = false;
                    i += step;
                    continue;
                }
                break;
            }
            return i;
        }

        private static int ConsumeAlnum(ReadOnlySpan<char> s, int i, byte lastCore, byte[] table)
        {
            int len = s.Length;
            while (i < len)
            {
                char ch = s[i];
                if (ch < '\u0080')
                {
                    byte c = table[ch];
                    if (c == WLet || c == WDig)
                    {
                        lastCore = c;
                        i++;
                        continue;
                    }
                    if (c == WSpace || c == WOther)
                        return i;
                    if (c == WMidLet)
                    {
                        if (lastCore == WLet && i + 1 < len)
                        {
                            char nextCh = s[i + 1];
                            if (nextCh < '\u0080' && table[nextCh] == WLet)
                            {
                                i += 2;
                                continue;
                            }
                            int p = SkipFormatOnly(s, i + 1);
                            if (p < len && ClassAt(s, p, out int ns) == WLet)
                            {
                                i = p + ns;
                                continue;
                            }
                        }
                        return i;
                    }
                    if (c == WMidBoth)
                    {
                        int p = SkipExtendFormat(s, i + 1);
                        if (p < len && ClassAt(s, p, out int ns) == lastCore)
                        {
                            i = p + ns;
                            continue;
                        }
                        return i;
                    }
                    if (c == WDot)
                    {
                        int p = SkipFormatOnly(s, i + 1);
                        if (p < len && ClassAt(s, p, out int ns) == lastCore)
                        {
                            i = p + ns;
                            continue;
                        }
                        return i;
                    }
                    if (c == WMidNum && lastCore == WDig)
                    {
                        int p = SkipExtendFormat(s, i + 1);
                        if (p < len && ClassAt(s, p, out int ns) == WDig)
                        {
                            i = p + ns;
                            continue;
                        }
                        return i;
                    }
                    if (c == WPostNum && lastCore == WDig)
                        return SkipFormatOnly(s, i + 1);
                    return i;
                }

                byte cu;
                int step;
                if ((uint)(ch - 0xD800) > 0x07FF)
                {
                    cu = table[ch];
                    step = 1;
                }
                else
                {
                    cu = ClassSurrogate(s, i, ch, out step);
                }

                if (cu == WLet || cu == WDig)
                {
                    lastCore = cu;
                    i += step;
                    continue;
                }
                if (cu is WExtend or WKanaMark or WFormat)
                {
                    i += step;
                    continue;
                }
                if (cu is WMidLet or WSoftHyphen && lastCore == WLet)
                {
                    int p = SkipFormatOnly(s, i + step);
                    if (p < len && ClassAt(s, p, out int ns) == WLet)
                    {
                        i = p + ns;
                        continue;
                    }
                    return i;
                }
                if (cu == WMidBoth)
                {
                    int p = SkipExtendFormat(s, i + step);
                    if (p < len && ClassAt(s, p, out int ns) == lastCore)
                    {
                        i = p + ns;
                        continue;
                    }
                    return i;
                }
                if (cu == WDot)
                {
                    int p = SkipFormatOnly(s, i + step);
                    if (p < len && ClassAt(s, p, out int ns) == lastCore)
                    {
                        i = p + ns;
                        continue;
                    }
                    return i;
                }
                if (cu == WMidNum && lastCore == WDig)
                {
                    int p = SkipExtendFormat(s, i + step);
                    if (p < len && ClassAt(s, p, out int ns) == WDig)
                    {
                        i = p + ns;
                        continue;
                    }
                    return i;
                }
                if (cu == WPostNum && lastCore == WDig)
                    return SkipFormatOnly(s, i + step);
                if (cu == WDanda && lastCore == WLet)
                {
                    int p = SkipExtendFormat(s, i + step);
                    if (p < len && ClassAt(s, p, out int ns) == WDig)
                    {
                        lastCore = WDig;
                        i = p + ns;
                        continue;
                    }
                    return SkipFormatOnly(s, i + step);
                }
                return i;
            }
            return i;
        }
    }

    // ---- Sentence BreakIterator ----
    private sealed class SentenceBreakIterator : RuleBreakIterator
    {
        private const byte SOther = 0;
        private const byte SParaSep = 1;  // U+2029
        private const byte SSTerm = 2;    // ! ? U+3002 U+FF01 U+FF1F
        private const byte SDanda = 3;    // U+0964 U+0965
        private const byte SATerm = 4;    // . U+FF0E
        private const byte SQuote = 5;    // " '
        private const byte SClose = 6;    // ) ] } closing quotes/parens
        private const byte SSp = 7;       // \t \n \f \r space nbsp U+2028 etc.
        private const byte SUpper = 8;    // Uppercase/Titlecase/OtherLetter
        private const byte SLower = 9;    // LowercaseLetter
        private const byte SDigit = 10;   // digits + comma
        private const byte SExtend = 11;  // Extend + Format + soft hyphen

        private static readonly byte[] Table = BuildTable();

        private static byte[] BuildTable()
        {
            var t = new byte[65536];
            for (int i = 0; i < 65536; i++)
                t[i] = ClassifyBmp((char)i);
            return t;
        }

        private static byte ClassifyBmp(char c)
        {
            if (c == '\u2029') return SParaSep;
            if (c is '!' or '?' or '\u3002' or '\uFF01' or '\uFF1F') return SSTerm;
            if (c is '\u0964' or '\u0965') return SDanda;
            if (c is '.' or '\uFF0E') return SATerm;
            if (c is '"' or '\'') return SQuote;
            if (c is '\t' or '\n' or '\f' or '\r' or ' ' or '\u00A0' or '\u1680'
                or (>= '\u2000' and <= '\u200A') or '\u2028' or '\u202F' or '\u205F' or '\u3000') return SSp;
            if (c is ',' or '\u00B2' or '\u00B3' or '\u00B9' or (>= '\u00BC' and <= '\u00BE')) return SDigit;
            if (c == '\u00AD') return SExtend;
            if (char.IsSurrogate(c) || c == '\uFFFF') return SOther;

            UnicodeCategory cat = CharUnicodeInfo.GetUnicodeCategory(c);
            return cat switch
            {
                UnicodeCategory.ClosePunctuation or UnicodeCategory.FinalQuotePunctuation => SClose,
                UnicodeCategory.NonSpacingMark or UnicodeCategory.SpacingCombiningMark
                    or UnicodeCategory.EnclosingMark or UnicodeCategory.Format => SExtend,
                UnicodeCategory.LowercaseLetter => SLower,
                UnicodeCategory.DecimalDigitNumber or UnicodeCategory.LetterNumber or UnicodeCategory.OtherNumber => SDigit,
                UnicodeCategory.UppercaseLetter or UnicodeCategory.TitlecaseLetter
                    or UnicodeCategory.ModifierLetter or UnicodeCategory.OtherLetter => SUpper,
                _ => SOther,
            };
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static byte ClassAt(ReadOnlySpan<char> s, int i, out int step)
        {
            char c = s[i];
            if ((uint)(c - 0xD800) > 0x07FF)
            {
                step = 1;
                return Table[c];
            }
            return ClassSurrogate(s, i, c, out step);
        }

        private static byte ClassSurrogate(ReadOnlySpan<char> s, int i, char c, out int step)
        {
            if (char.IsHighSurrogate(c) && i + 1 < s.Length && char.IsLowSurrogate(s[i + 1]))
            {
                step = 2;
                UnicodeCategory cat = Rune.GetUnicodeCategory(new Rune(c, s[i + 1]));
                return cat switch
                {
                    UnicodeCategory.ClosePunctuation or UnicodeCategory.FinalQuotePunctuation => SClose,
                    UnicodeCategory.NonSpacingMark or UnicodeCategory.SpacingCombiningMark
                        or UnicodeCategory.EnclosingMark or UnicodeCategory.Format => SExtend,
                    UnicodeCategory.LowercaseLetter => SLower,
                    UnicodeCategory.DecimalDigitNumber or UnicodeCategory.LetterNumber or UnicodeCategory.OtherNumber => SDigit,
                    UnicodeCategory.UppercaseLetter or UnicodeCategory.TitlecaseLetter
                        or UnicodeCategory.ModifierLetter or UnicodeCategory.OtherLetter => SUpper,
                    _ => SOther,
                };
            }
            step = 1;
            return SOther;
        }

        public override int Next()
        {
            int p = pos;
            int e = end;
            if (p >= e)
                return Done;
            int b = begin;
            ReadOnlySpan<char> s = rawString is not null ? rawString.AsSpan(b, e - b) : rawChars.AsSpan(0, e - b);
            pos = b + NextSentence(s, p - b);
            return pos;
        }

        protected override int NextBreak(ReadOnlySpan<char> s, int start) => NextSentence(s, start);

        protected override int SafeSyncBefore(ReadOnlySpan<char> s, int i)
        {
            if (i <= 0) return 0;
            if (i >= s.Length) i = s.Length - 1;
            while (i > 0)
            {
                if (char.IsLowSurrogate(s[i]) && char.IsHighSurrogate(s[i - 1]))
                {
                    i--;
                    if (i == 0) return 0;
                }
                int prevIdx = i >= 2 && char.IsLowSurrogate(s[i - 1]) && char.IsHighSurrogate(s[i - 2]) ? i - 2 : i - 1;
                if (ClassAt(s, prevIdx, out _) == SParaSep && ClassAt(s, i, out _) != SExtend)
                    return i;
                i--;
            }
            return 0;
        }

        private static int NextSentence(ReadOnlySpan<char> s, int start)
        {
            byte[] table = Table;
            int len = s.Length;
            int i = start;
            int firstDotStart = -1;
            int firstAfterDot = -1;
            while (i < len)
            {
                char ch = s[i];
                byte c;
                int step;
                if ((uint)(ch - 0xD800) > 0x07FF)
                {
                    c = table[ch];
                    step = 1;
                }
                else
                {
                    c = ClassSurrogate(s, i, ch, out step);
                }

                if (c < SParaSep || c > SATerm)
                {
                    i += step;
                    continue;
                }

                if (c == SParaSep)
                {
                    int p = i + step;
                    while (p < len && ClassAt(s, p, out int ns) == SExtend)
                        p += ns;
                    return p;
                }

                if (c == SDanda)
                {
                    int p = i + step;
                    while (p < len && ClassAt(s, p, out int ns) is SDanda or SExtend)
                        p += ns;
                    while (p < len && ClassAt(s, p, out int ns) is SSp or SExtend)
                        p += ns;
                    return p;
                }

                if (c == SSTerm)
                    return ConsumeSTermTail(s, i + step);

                // c == SATerm
                int dotStart = i;
                int afterDot = i + step;
                int pDot = afterDot;
                while (pDot < len && ClassAt(s, pDot, out int ns) == SExtend)
                    pDot += ns;

                if (pDot < len)
                {
                    byte nc = ClassAt(s, pDot, out int ns);
                    if (nc == SATerm)
                    {
                        if (firstDotStart < 0)
                        {
                            firstDotStart = dotStart;
                            firstAfterDot = afterDot;
                        }
                        i = pDot;
                        continue;
                    }
                    if (nc == SSTerm)
                        return ConsumeSTermTail(s, pDot + ns);
                    if (nc == SDanda)
                    {
                        int afterDanda = pDot + ns;
                        while (afterDanda < len && ClassAt(s, afterDanda, out int ds) == SExtend)
                            afterDanda += ds;
                        if (afterDanda < len)
                        {
                            byte dc = ClassAt(s, afterDanda, out _);
                            if (dc == SUpper)
                                return afterDot;
                            if (dc is SDigit or SOther or SSp)
                            {
                                i = afterDanda;
                                continue;
                            }
                        }
                        return dotStart > start ? dotStart : afterDot;
                    }
                }

                bool sawQuote = false;
                int afterClose = pDot;
                while (afterClose < len)
                {
                    byte nc = ClassAt(s, afterClose, out int ns);
                    if (nc == SClose)
                    {
                        sawQuote = false;
                        afterClose += ns;
                        continue;
                    }
                    if (nc == SExtend)
                    {
                        afterClose += ns;
                        continue;
                    }
                    if (nc == SQuote)
                    {
                        sawQuote = true;
                        afterClose += ns;
                        continue;
                    }
                    break;
                }

                int spCount = 0;
                int afterSp = afterClose;
                while (afterSp < len)
                {
                    byte nc = ClassAt(s, afterSp, out int ns);
                    if (nc == SSp)
                    {
                        spCount++;
                        afterSp += ns;
                        continue;
                    }
                    if (nc == SExtend && spCount > 0)
                    {
                        afterSp += ns;
                        continue;
                    }
                    break;
                }

                if (afterSp >= len)
                    return afterSp;

                byte next = ClassAt(s, afterSp, out int nextStep);
                if (next == SSTerm)
                    return ConsumeSTermTail(s, afterSp + nextStep);
                if (next == SATerm && spCount >= 2)
                {
                    i = afterSp;
                    continue;
                }
                if (spCount >= 2 && next is SUpper or SLower)
                    return afterSp;
                if (next == SUpper && (sawQuote || spCount >= 1))
                    return afterSp;
                if (next == SLower && sawQuote && spCount == 0)
                    return afterSp;

                if (next is SOther or SQuote or SClose)
                {
                    int q = afterSp;
                    while (q < len)
                    {
                        byte qc = ClassAt(s, q, out int qs);
                        if (qc is SOther or SQuote or SExtend)
                        {
                            q += qs;
                            continue;
                        }
                        if (qc == SUpper || (qc == SLower && next is SOther or SQuote))
                            return afterSp;
                        if (qc == SDanda)
                        {
                            int ad = q + qs;
                            while (ad < len && ClassAt(s, ad, out int ds) == SExtend)
                                ad += ds;
                            if (ad < len)
                            {
                                byte dc = ClassAt(s, ad, out int ss);
                                if (dc == SSTerm)
                                    return ConsumeSTermTail(s, ad + ss);
                                if (dc is SDigit or SClose or SOther or SSp)
                                {
                                    i = ad;
                                    break;
                                }
                            }
                            return afterSp;
                        }
                        break;
                    }
                    int failDot = firstDotStart >= 0 ? firstDotStart : dotStart;
                    int failAfter = firstAfterDot >= 0 ? firstAfterDot : afterDot;
                    if (next == SDanda && spCount >= 2)
                        return failDot > start ? failDot : failAfter;
                    if (q >= len && next is SOther or SQuote)
                        return failDot > start ? failDot : failAfter;
                    if (sawQuote && spCount == 0 && next is SOther)
                        return failDot > start ? failDot : failAfter;
                    int aq = afterSp + nextStep;
                    if (spCount >= 2 && (next == SOther || (next == SQuote && aq < len && ClassAt(s, aq, out _) is SATerm or SDigit)))
                        return failDot > start ? failDot : failAfter;
                }

                firstDotStart = -1;
                firstAfterDot = -1;
                if (i == pDot || i < pDot)
                    i = pDot;
            }
            return len;
        }

        private static int ConsumeSTermTail(ReadOnlySpan<char> s, int p)
        {
            int len = s.Length;
            while (p < len)
            {
                byte nc = ClassAt(s, p, out int ns);
                if (nc == SParaSep)
                {
                    p += ns;
                    while (p < len && ClassAt(s, p, out int ns2) == SExtend)
                        p += ns2;
                    return p;
                }
                if (nc is SClose or SQuote or SExtend or SSTerm or SATerm)
                {
                    p += ns;
                    continue;
                }
                break;
            }
            int spCount = 0;
            while (p < len)
            {
                byte nc = ClassAt(s, p, out int ns);
                if (nc == SParaSep)
                {
                    p += ns;
                    while (p < len && ClassAt(s, p, out int ns2) == SExtend)
                        p += ns2;
                    return p;
                }
                if (nc == SSp)
                {
                    spCount++;
                    p += ns;
                    continue;
                }
                if (nc == SExtend && spCount > 0)
                {
                    p += ns;
                    continue;
                }
                break;
            }
            return p;
        }
    }

    // ---- Line BreakIterator ----
    private sealed class LineBreakIterator : RuleBreakIterator
    {
        private const byte LOther = 0;       // general word/symbol characters (except /)
        private const byte LCjk = 1;         // breakable CJK/Hangul
        private const byte LOpen = 2;        // ( [ { currency opening quotes
        private const byte LSpace = 3;       // space, control, ZW-non-glue
        private const byte LBreak = 4;       // \t \n \f U+0003 U+000B U+0085 U+2028 U+2029
        private const byte LCR = 5;          // \r
        private const byte LClose = 6;       // ) ] } closing punct
        private const byte LHyphen = 7;      // - U+2010..U+2015 U+00AD dashes/hyphens
        private const byte LSmallKana = 8;   // small kana, iteration marks, prolonged sound
        private const byte LQuote = 9;       // "
        private const byte LKanaMark = 10;   // U+3099 U+309A
        private const byte LDotComma = 11;   // , .
        private const byte LDollarApos = 12; // $ '
        private const byte LExtend = 13;     // combining marks
        private const byte LFormat = 14;     // Cf
        private const byte LGlue = 15;       // U+00A0 U+0F0C U+2007 U+2011 U+202F U+FEFF
        private const byte LDanda = 16;      // U+0964 U+0965
        private const byte LSlash = 17;      // /
        private const byte LDigit = 18;      // 0..9
        private const int ClassCount = 20;

        private static readonly byte[] Table = BuildTable();
        // Flat pair table for the common non-special transition check: index = prev * ClassCount + cur.
        private static readonly bool[] BreakPair = BuildBreakPair();

        private static byte[] BuildTable()
        {
            var t = new byte[65536];
            for (int i = 0; i < 65536; i++)
                t[i] = ClassifyBmp((char)i);
            return t;
        }

        private static bool[] BuildBreakPair()
        {
            var b = new bool[ClassCount * ClassCount];
            for (int prev = 0; prev < ClassCount; prev++)
            {
                for (int cur = 0; cur < ClassCount; cur++)
                {
                    if (cur is LSpace or LBreak or LCR or LExtend or LFormat or LKanaMark or LGlue)
                        continue;
                    if (cur == LDanda || prev == LDanda)
                    {
                        b[prev * ClassCount + cur] = true;
                        continue;
                    }
                    bool isCloseLike = cur is LClose or LHyphen or LSmallKana or LDotComma or LQuote or LDollarApos;
                    b[prev * ClassCount + cur] = prev switch
                    {
                        LOpen or LFormat => false,
                        LClose => cur is not (LClose or LSmallKana or LDotComma or LQuote or LDollarApos),
                        LHyphen => cur is not (LHyphen or LDollarApos),
                        LSmallKana => cur is not (LClose or LSmallKana or LDotComma or LQuote or LDollarApos),
                        LKanaMark => cur is not (LClose or LSmallKana or LDotComma or LQuote or LDollarApos),
                        LQuote => cur is not (LClose or LSmallKana or LDotComma or LQuote or LDollarApos),
                        LDotComma => cur is not (LClose or LSmallKana or LDotComma or LQuote or LDollarApos),
                        LCjk => !isCloseLike,
                        LDollarApos => false,
                        _ => cur is LOpen or LCjk,
                    };
                }
            }
            return b;
        }

        private static byte ClassifyBmp(char c)
        {
            if (c == '\r') return LCR;
            if (c is '\u0003' or '\t' or '\n' or '\f' or '\u2028' or '\u2029') return LBreak;
            if (c is '\u00A0' or '\u0F0C' or '\u2007' or '\u2011' or '\u202F' or '\uFEFF') return LGlue;
            if (c is '\u0964' or '\u0965') return LDanda;
            if (c is ',' or '.') return LDotComma;
            if (c is '$' or '\'') return LDollarApos;
            if (c == '"') return LQuote;
            if (c == '/') return LSlash;
            if (c is >= '0' and <= '9') return LDigit;
            if (c is '\u3099' or '\u309A') return LKanaMark;
            if (c is (<= '\u0002') or (>= '\u0004' and <= '\u0008') or '\u000B' or (>= '\u000E' and <= '\u0020')
                or (>= '\u007F' and <= '\u009F') or '\u1680' or (>= '\u2000' and <= '\u2006')
                or (>= '\u2008' and <= '\u200A') or '\u205F' or '\u3000') return LSpace;

            if (c is '\u3005' or '\u301C' or '\u3030' or '\u3041' or '\u3043' or '\u3045'
                or '\u3047' or '\u3049' or '\u3063' or '\u3083' or '\u3085' or '\u3087' or '\u308E'
                or (>= '\u309B' and <= '\u309E') or '\u30A0' or '\u30A1' or '\u30A3' or '\u30A5' or '\u30A7'
                or '\u30A9' or '\u30C3' or '\u30E3' or '\u30E5' or '\u30E7' or '\u30EE' or '\u30F5' or '\u30F6'
                or '\u30FC' or '\u30FD' or '\u30FE') return LSmallKana;

            if (c is (>= '\u3042' and <= '\u3094') or (>= '\u30A2' and <= '\u30FA')
                or (>= '\u4E00' and <= '\u9FA5') or (>= '\uAC00' and <= '\uD7A3')
                or (>= '\uF900' and <= '\uFA2D') or (>= '\uFA30' and <= '\uFA6A')) return LCjk;

            if (c is '-' or '\u00AD' or '\u058A' or '\u05BE' or '\u1400' or '\u1806'
                or '\u2010' or (>= '\u2012' and <= '\u2015')
                or '\u2E17' or '\u2E1A' or '\u2E3A' or '\u2E3B' or '\u2E40' or '\u2E5D'
                or '\uFE31' or '\uFE32' or '\uFE58' or '\uFE63' or '\uFF0D') return LHyphen;

            if (c is '!' or '%' or ')' or ':' or ';' or '?' or ']' or '}' or '\u00A2'
                or '\u00B0' or '\u00BB' or '\u066A' or '\u169C' or '\u2019' or '\u201D'
                or (>= '\u2030' and <= '\u2034') or '\u203A' or '\u2103' or '\u2105' or '\u2109'
                or '\u3001' or '\u3002' or '\uFF01' or '\uFF05' or '\uFF09' or '\uFF0C'
                or '\uFF0E' or '\uFF1A' or '\uFF1B' or '\uFF1F' or '\uFF3D' or '\uFF5D') return LClose;

            if (c is '\u00A3' or '\u00A4' or '\u00A5' or '\u058F' or '\u060B' or '\u07FE' or '\u07FF'
                or '\u09F2' or '\u09F3' or '\u09FB' or '\u0AF1' or '\u0BF9' or '\u0E3F' or '\u17DB'
                or (>= '\u20A0' and <= '\u20C0') or '\uA838' or '\uFDFC' or '\uFE69' or '\uFF04'
                or '\uFFE0' or '\uFFE1' or '\uFFE5' or '\uFFE6') return LOpen;

            if (char.IsSurrogate(c)) return LOther;
            UnicodeCategory cat = CharUnicodeInfo.GetUnicodeCategory(c);
            return cat switch
            {
                UnicodeCategory.OpenPunctuation or UnicodeCategory.InitialQuotePunctuation => LOpen,
                UnicodeCategory.ClosePunctuation or UnicodeCategory.FinalQuotePunctuation => LClose,
                UnicodeCategory.NonSpacingMark or UnicodeCategory.SpacingCombiningMark or UnicodeCategory.EnclosingMark => LExtend,
                UnicodeCategory.Format => LFormat,
                _ => LOther,
            };
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static byte ClassAt(ReadOnlySpan<char> s, int i, out int step)
        {
            char c = s[i];
            if ((uint)(c - 0xD800) > 0x07FF)
            {
                step = 1;
                return Table[c];
            }
            return ClassSurrogate(s, i, c, out step);
        }

        private static byte ClassSurrogate(ReadOnlySpan<char> s, int i, char c, out int step)
        {
            if (char.IsHighSurrogate(c) && i + 1 < s.Length && char.IsLowSurrogate(s[i + 1]))
            {
                step = 2;
                UnicodeCategory cat = Rune.GetUnicodeCategory(new Rune(c, s[i + 1]));
                return cat switch
                {
                    UnicodeCategory.OpenPunctuation or UnicodeCategory.InitialQuotePunctuation => LOpen,
                    UnicodeCategory.ClosePunctuation or UnicodeCategory.FinalQuotePunctuation => LClose,
                    UnicodeCategory.NonSpacingMark or UnicodeCategory.SpacingCombiningMark or UnicodeCategory.EnclosingMark => LExtend,
                    UnicodeCategory.Format => LFormat,
                    UnicodeCategory.DecimalDigitNumber => LDigit,
                    _ => LOther,
                };
            }
            step = 1;
            return LOther;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static int SkipFormatOnly(ReadOnlySpan<char> s, int i)
        {
            int len = s.Length;
            while (i < len)
            {
                char ch = s[i];
                if (ch < '\u0600')
                    break;
                if ((uint)(ch - 0xD800) > 0x07FF)
                {
                    if (Table[ch] == LFormat)
                    {
                        i++;
                        continue;
                    }
                    break;
                }
                if (ClassSurrogate(s, i, ch, out int step) == LFormat)
                    i += step;
                else
                    break;
            }
            return i;
        }

        public override int Next()
        {
            int p = pos;
            int e = end;
            if (p >= e)
                return Done;
            int b = begin;
            ReadOnlySpan<char> s = rawString is not null ? rawString.AsSpan(b, e - b) : rawChars.AsSpan(0, e - b);
            pos = b + NextLine(s, p - b);
            return pos;
        }

        protected override int NextBreak(ReadOnlySpan<char> s, int start) => NextLine(s, start);

        protected override int SafeSyncBefore(ReadOnlySpan<char> s, int i)
        {
            if (i <= 0) return 0;
            if (i >= s.Length) i = s.Length - 1;
            while (i > 0)
            {
                if (char.IsLowSurrogate(s[i]) && char.IsHighSurrogate(s[i - 1]))
                {
                    i--;
                    if (i == 0) return 0;
                }
                int prevIdx = i >= 2 && char.IsLowSurrogate(s[i - 1]) && char.IsHighSurrogate(s[i - 2]) ? i - 2 : i - 1;
                byte prev = ClassAt(s, prevIdx, out _);
                byte cur = ClassAt(s, i, out _);
                if (prev == LBreak && cur is not (LExtend or LFormat or LKanaMark))
                    return i;
                if (prev == LSpace && cur is not (LSpace or LBreak or LCR or LExtend or LFormat or LKanaMark or LGlue))
                    return i;
                i--;
            }
            return 0;
        }

        private static int NextLine(ReadOnlySpan<char> s, int start)
        {
            byte[] table = Table;
            bool[] breakPair = BreakPair;
            int len = s.Length;
            int i = start;

            char ch0 = s[i];
            byte c0;
            int step0;
            if ((uint)(ch0 - 0xD800) > 0x07FF)
            {
                c0 = table[ch0];
                step0 = 1;
            }
            else
            {
                c0 = ClassSurrogate(s, i, ch0, out step0);
            }
            i += step0;

            if (c0 == LCR)
            {
                int p = SkipFormatOnly(s, i);
                if (p < len && ClassAt(s, p, out int ns) == LBreak)
                    return SkipFormatOnly(s, p + ns);
                return p;
            }
            if (c0 == LBreak)
                return SkipFormatOnly(s, i);
            if (c0 == LDanda)
                return i;
            if (c0 == LSpace)
            {
                bool leadNel = ch0 is '\u000B' or '\u0085';
                while (i < len)
                {
                    char ch = s[i];
                    if (ch == ' ')
                    {
                        leadNel = false;
                        i++;
                        continue;
                    }
                    byte c;
                    int step;
                    if ((uint)(ch - 0xD800) > 0x07FF)
                    {
                        c = table[ch];
                        step = 1;
                    }
                    else
                    {
                        c = ClassSurrogate(s, i, ch, out step);
                    }
                    if (c == LKanaMark && leadNel)
                        return i + step;
                    if (c is LSpace or LExtend or LFormat or LKanaMark)
                    {
                        if (c == LSpace)
                            leadNel = ch is '\u000B' or '\u0085';
                        i += step;
                        continue;
                    }
                    if (c == LCR)
                    {
                        int p = SkipFormatOnly(s, i + step);
                        if (p < len && ClassAt(s, p, out int ns) == LBreak)
                            return SkipFormatOnly(s, p + ns);
                        return p;
                    }
                    if (c == LBreak)
                        return SkipFormatOnly(s, i + step);
                    if (c == LGlue)
                    {
                        c0 = LGlue;
                        i += step;
                        goto loopStart;
                    }
                    return i;
                }
                return len;
            }

            if (c0 == LOther)
            {
                while (i < len)
                {
                    char ch = s[i];
                    if (ch >= '\u0080')
                        break;
                    byte ca = table[ch];
                    if (ca == LOther)
                    {
                        i++;
                        continue;
                    }
                    if (ch == ' ')
                    {
                        int j = i + 1;
                        while (j < len && s[j] == ' ')
                            j++;
                        if (j >= len)
                            return len;
                        char nxt = s[j];
                        if (nxt < '\u0080')
                        {
                            byte na = table[nxt];
                            if (na != LSpace && na != LBreak && na != LCR)
                                return j;
                        }
                    }
                    break;
                }
                if (i >= len)
                    return len;
            }

        loopStart:
            byte lastBase = c0;
            bool afterSpace = false;
            bool afterGlue = c0 == LGlue;
            bool inPureNum = c0 == LDigit;
            bool numHasDotComma = false;
            bool openQuote = c0 == LQuote;
            bool hyphenAfterOpenOrSpace = c0 == LHyphen;
            bool prevWasOpenOrSpace = c0 is LOpen or LGlue or LFormat or LQuote or LDollarApos;
            bool breakAfterHyphenDigit = false;
            bool breakAfterExtend = false;
            bool hyphenBeforeKana = c0 == LHyphen;
            bool spaceWasNel = false;

            while (i < len)
            {
                char ch = s[i];
                if (ch < '\u0080')
                {
                    byte ca = table[ch];
                    // Fast path for ordinary ASCII word runs.
                    if (ca == LOther && !afterSpace && !afterGlue && !numHasDotComma && !breakAfterHyphenDigit && !breakAfterExtend && lastBase is LOther or LDigit or LSlash or LDollarApos or LOpen)
                    {
                        openQuote = false;
                        hyphenAfterOpenOrSpace = false;
                        inPureNum = false;
                        prevWasOpenOrSpace = false;
                        lastBase = LOther;
                        i++;
                        continue;
                    }
                    if (ca == LSpace && !afterGlue && !breakAfterExtend && ch != '\u000B')
                    {
                        afterSpace = true;
                        inPureNum = false;
                        numHasDotComma = false;
                        openQuote = false;
                        hyphenAfterOpenOrSpace = false;
                        breakAfterHyphenDigit = false;
                        prevWasOpenOrSpace = true;
                        lastBase = LSpace;
                        i++;
                        continue;
                    }
                    if (afterSpace && ca != LSpace && ca != LBreak && ca != LCR)
                        return i;
                }

                byte c;
                int step;
                if ((uint)(ch - 0xD800) > 0x07FF)
                {
                    c = table[ch];
                    step = 1;
                }
                else
                {
                    c = ClassSurrogate(s, i, ch, out step);
                }

                if (lastBase == LDanda)
                    return i;

                if (c is LExtend or LFormat)
                {
                    if (c == LExtend)
                    {
                        if (lastBase is LClose or LCjk or LSmallKana or LDotComma || (lastBase == LQuote && !openQuote) || breakAfterHyphenDigit || numHasDotComma)
                            breakAfterExtend = true;
                        inPureNum = false;
                        numHasDotComma = false;
                        prevWasOpenOrSpace = false;
                        hyphenBeforeKana = false;
                    }
                    else if (ch == '\u200B' && hyphenBeforeKana)
                    {
                        int np = SkipFormatOnly(s, i + step);
                        if (np < len && ClassAt(s, np, out _) is not (LCR or LBreak or LHyphen))
                            breakAfterExtend = true;
                    }
                    i += step;
                    continue;
                }
                if (c == LKanaMark)
                {
                    if (lastBase is not (LCjk or LSmallKana or LHyphen))
                    {
                        if (spaceWasNel)
                            return i + step;
                        lastBase = LKanaMark;
                        afterSpace = false;
                        afterGlue = false;
                    }
                    i += step;
                    continue;
                }

                if (c == LCR)
                {
                    int p = SkipFormatOnly(s, i + step);
                    if (p < len && ClassAt(s, p, out int ns) == LBreak)
                        return SkipFormatOnly(s, p + ns);
                    return p;
                }
                if (c == LBreak)
                    return SkipFormatOnly(s, i + step);
                if (breakAfterExtend)
                    return i;

                if (c == LSpace)
                {
                    if (afterGlue)
                    {
                        prevWasOpenOrSpace = true;
                        i += step;
                        continue;
                    }
                    afterSpace = true;
                    spaceWasNel = ch is '\u000B' or '\u0085';
                    inPureNum = false;
                    numHasDotComma = false;
                    openQuote = false;
                    hyphenAfterOpenOrSpace = false;
                    breakAfterHyphenDigit = false;
                    hyphenBeforeKana = false;
                    prevWasOpenOrSpace = true;
                    lastBase = LSpace;
                    i += step;
                    continue;
                }

                spaceWasNel = false;
                if (afterSpace)
                {
                    if (c == LGlue)
                    {
                        afterSpace = false;
                        afterGlue = true;
                        lastBase = LGlue;
                        prevWasOpenOrSpace = true;
                        hyphenBeforeKana = false;
                        i += step;
                        continue;
                    }
                    return i;
                }

                if (afterGlue || c == LGlue)
                {
                    if (c == LGlue)
                    {
                        afterGlue = true;
                        breakAfterHyphenDigit = false;
                        prevWasOpenOrSpace = true;
                        hyphenBeforeKana = false;
                    }
                    else
                    {
                        if (c == LDanda)
                            return i;
                        afterGlue = false;
                        breakAfterHyphenDigit = false;
                        openQuote = c == LQuote && (prevWasOpenOrSpace || lastBase == LDollarApos);
                        inPureNum = c == LDigit;
                        numHasDotComma = false;
                        hyphenAfterOpenOrSpace = c == LHyphen && prevWasOpenOrSpace;
                        hyphenBeforeKana = c == LHyphen;
                        prevWasOpenOrSpace = c == LOpen || (c is LQuote or LDollarApos && prevWasOpenOrSpace);
                    }
                    lastBase = c;
                    i += step;
                    continue;
                }

                if (breakAfterHyphenDigit && c is LOther or LSlash)
                    return i;

                if (openQuote)
                {
                    openQuote = false;
                    breakAfterHyphenDigit = false;
                    if (c == LDigit)
                        inPureNum = true;
                    else if (c == LHyphen)
                        prevWasOpenOrSpace = true;
                }
                else if (hyphenAfterOpenOrSpace && c == LDigit)
                {
                    hyphenAfterOpenOrSpace = false;
                    breakAfterHyphenDigit = true;
                    inPureNum = true;
                    lastBase = LDigit;
                    prevWasOpenOrSpace = false;
                    hyphenBeforeKana = false;
                    i += step;
                    continue;
                }
                else if (hyphenAfterOpenOrSpace && c == LOpen && ch is '\u00A3' or '\u00A4' or '\u00A5' or '\u20AC')
                {
                    int np = SkipFormatOnly(s, i + step);
                    if (np < len && ClassAt(s, np, out int ns) == LDigit)
                    {
                        hyphenAfterOpenOrSpace = false;
                        breakAfterHyphenDigit = true;
                        inPureNum = true;
                        lastBase = LDigit;
                        prevWasOpenOrSpace = false;
                        hyphenBeforeKana = false;
                        i = np + ns;
                        continue;
                    }
                    return i;
                }
                else if (ch == '(' && i + 1 < len && s[i + 1] == ')')
                {
                    openQuote = false;
                    hyphenAfterOpenOrSpace = false;
                    breakAfterHyphenDigit = false;
                    inPureNum = false;
                    numHasDotComma = false;
                    prevWasOpenOrSpace = false;
                    hyphenBeforeKana = false;
                    lastBase = LClose;
                    i += 2;
                    continue;
                }
                else if (lastBase == LDotComma)
                {
                    if (inPureNum && c == LDigit)
                        numHasDotComma = true;
                    else if (breakPair[LDotComma * ClassCount + c])
                        return i;
                }
                else if (i > 0 && s[i - 1] is '\u3099' or '\u309A' && c == LHyphen && i + step < len && ClassAt(s, i + step, out _) == LDigit)
                {
                    return i;
                }
                else if (breakPair[lastBase * ClassCount + c] || (numHasDotComma && c is LOther or LSlash))
                {
                    return i;
                }
                else if (c == LDollarApos && ch == '\'' && i + 1 < len && s[i + 1] == '-')
                {
                    openQuote = false;
                    hyphenAfterOpenOrSpace = false;
                    breakAfterHyphenDigit = false;
                    inPureNum = false;
                    numHasDotComma = false;
                    prevWasOpenOrSpace = true;
                    hyphenBeforeKana = false;
                    lastBase = LDollarApos;
                    i += step;
                    continue;
                }
                else if (c != LDigit && !(c == LDotComma && inPureNum))
                {
                    breakAfterHyphenDigit = false;
                }

                openQuote = c == LQuote && (prevWasOpenOrSpace || lastBase == LDollarApos);
                hyphenAfterOpenOrSpace = c == LHyphen && (prevWasOpenOrSpace || (hyphenAfterOpenOrSpace && ch == '\u00AD'));

                if (c == LDigit)
                {
                    if (prevWasOpenOrSpace || lastBase == LDollarApos || inPureNum)
                        inPureNum = true;
                }
                else if (c != LDotComma || !inPureNum)
                {
                    inPureNum = false;
                    numHasDotComma = false;
                }

                prevWasOpenOrSpace = c == LOpen || (c is LQuote or LDollarApos && prevWasOpenOrSpace);
                hyphenBeforeKana = c == LHyphen;
                lastBase = c;
                i += step;
            }
            return len;
        }
    }
}
