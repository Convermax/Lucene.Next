using Lucene.Analysis.CharFilters;

namespace Lucene.Analysis.Cjk;

/// <summary>
/// <para>
/// A <c>Lucene.Analysis.CharFilter</c> that normalizes CJK width differences:
/// </para>
/// <list type="bullet">
/// <item><description>Folds fullwidth ASCII variants into the equivalent basic latin</description></item>
/// <item><description>Folds halfwidth Katakana variants into the equivalent kana</description></item>
/// </list>
/// <para>
/// NOTE: this char filter is the exact counterpart of <see cref="CJKWidthFilter"/>.
/// </para>
/// </summary>
public class CJKWidthCharFilter : BaseCharFilter
{
    /* halfwidth kana mappings: 0xFF65-0xFF9D
     *
     * note: 0xFF9C and 0xFF9D are only mapped to 0x3099 and 0x309A
     * as a fallback when they cannot properly combine with a preceding
     * character into a composed form.
     */
    private static readonly char[] KANA_NORM = new char[]
    {
        (char)0x30fb,
        (char)0x30f2,
        (char)0x30a1,
        (char)0x30a3,
        (char)0x30a5,
        (char)0x30a7,
        (char)0x30a9,
        (char)0x30e3,
        (char)0x30e5,
        (char)0x30e7,
        (char)0x30c3,
        (char)0x30fc,
        (char)0x30a2,
        (char)0x30a4,
        (char)0x30a6,
        (char)0x30a8,
        (char)0x30aa,
        (char)0x30ab,
        (char)0x30ad,
        (char)0x30af,
        (char)0x30b1,
        (char)0x30b3,
        (char)0x30b5,
        (char)0x30b7,
        (char)0x30b9,
        (char)0x30bb,
        (char)0x30bd,
        (char)0x30bf,
        (char)0x30c1,
        (char)0x30c4,
        (char)0x30c6,
        (char)0x30c8,
        (char)0x30ca,
        (char)0x30cb,
        (char)0x30cc,
        (char)0x30cd,
        (char)0x30ce,
        (char)0x30cf,
        (char)0x30d2,
        (char)0x30d5,
        (char)0x30d8,
        (char)0x30db,
        (char)0x30de,
        (char)0x30df,
        (char)0x30e0,
        (char)0x30e1,
        (char)0x30e2,
        (char)0x30e4,
        (char)0x30e6,
        (char)0x30e8,
        (char)0x30e9,
        (char)0x30ea,
        (char)0x30eb,
        (char)0x30ec,
        (char)0x30ed,
        (char)0x30ef,
        (char)0x30f3,
        (char)0x3099,
        (char)0x309A
    };
    /* kana combining diffs: 0x30A6-0x30FD */
    private static readonly byte[] KANA_COMBINE_VOICED = new byte[]
    {
        78,
        0,
        0,
        0,
        0,
        1,
        0,
        1,
        0,
        1,
        0,
        1,
        0,
        1,
        0,
        1,
        0,
        1,
        0,
        1,
        0,
        1,
        0,
        1,
        0,
        1,
        0,
        1,
        0,
        0,
        1,
        0,
        1,
        0,
        1,
        0,
        0,
        0,
        0,
        0,
        0,
        1,
        0,
        0,
        1,
        0,
        0,
        1,
        0,
        0,
        1,
        0,
        0,
        1,
        0,
        0,
        0,
        0,
        0,
        0,
        0,
        0,
        0,
        0,
        0,
        0,
        0,
        0,
        0,
        0,
        0,
        0,
        0,
        8,
        8,
        8,
        8,
        0,
        0,
        0,
        0,
        0,
        0,
        0,
        0,
        0,
        0,
        1
    };
    private static readonly byte[] KANA_COMBINE_SEMI_VOICED = new byte[]
    {
        0,
        0,
        0,
        0,
        0,
        0,
        0,
        0,
        0,
        0,
        0,
        0,
        0,
        0,
        0,
        0,
        0,
        0,
        0,
        0,
        0,
        0,
        0,
        0,
        0,
        0,
        0,
        0,
        0,
        0,
        0,
        0,
        0,
        0,
        0,
        0,
        0,
        0,
        0,
        0,
        0,
        2,
        0,
        0,
        2,
        0,
        0,
        2,
        0,
        0,
        2,
        0,
        0,
        2,
        0,
        0,
        0,
        0,
        0,
        0,
        0,
        0,
        0,
        0,
        0,
        0,
        0,
        0,
        0,
        0,
        0,
        0,
        0,
        0,
        0,
        0,
        0,
        0,
        0,
        0,
        0,
        0,
        0,
        0,
        0,
        0,
        0,
        0
    };
    private static readonly int HW_KATAKANA_VOICED_MARK = 0xFF9E;
    private static readonly int HW_KATAKANA_SEMI_VOICED_MARK = 0xFF9F;
    private int prevChar = -1;
    private int inputOff = 0;
    /// <summary>
    /// Default constructor that takes a <see cref="TextReader"/>.
    /// </summary>
    public CJKWidthCharFilter(TextReader @in) : base(@in)
    {
    }

    public override int Read()
    {
        while (true)
        {
            int ch = input.Read();
            if (ch == -1)
            {
                // reached end of the input
                int sret = prevChar;
                prevChar = ch;
                return sret;
            }

            inputOff++;
            int ret = -1;
            // if the current char is a voice mark, then try to combine it with the previous char.
            if (ch == HW_KATAKANA_SEMI_VOICED_MARK || ch == HW_KATAKANA_VOICED_MARK)
            {
                int combinedChar = CombineVoiceMark(prevChar, ch);
                if (prevChar != combinedChar)
                {
                    // successfully combined. returns the combined char immediately
                    prevChar = -1;
                    // offset needs to be corrected
                    int prevCumulativeDiff = GetLastCumulativeDiff();
                    AddOffCorrectMap(inputOff - 1 - prevCumulativeDiff, prevCumulativeDiff + 1);
                    return combinedChar;
                }
            }

            if (prevChar != -1)
            {
                ret = prevChar;
            }

            if (ch >= 0xFF01 && ch <= 0xFF5E)
            {
                // Fullwidth ASCII variants
                prevChar = ch - 0xFEE0;
            }
            else if (ch >= 0xFF65 && ch <= 0xFF9F)
            {
                // Halfwidth Katakana variants
                prevChar = KANA_NORM[ch - 0xFF65];
            }
            else
            {
                // no need to normalize
                prevChar = ch;
            }

            if (ret != -1)
            {
                return ret;
            }
        }
    }

    /// <summary>
    /// returns combined char if we successfully combined the voice mark, otherwise original char
    /// </summary>
    private int CombineVoiceMark(int ch, int voiceMark)
    {
        if (Asserts.Enabled && !(voiceMark == HW_KATAKANA_SEMI_VOICED_MARK || voiceMark == HW_KATAKANA_VOICED_MARK))
            throw new InvalidOperationException("voiceMark==HW_KATAKANA_SEMI_VOICED_MARK||voiceMark==HW_KATAKANA_VOICED_MARK");
        if (ch >= 0x30A6 && ch <= 0x30FD)
        {
            ch += (voiceMark == HW_KATAKANA_SEMI_VOICED_MARK) ? KANA_COMBINE_SEMI_VOICED[prevChar - 0x30A6] : KANA_COMBINE_VOICED[prevChar - 0x30A6];
        }

        return ch;
    }

    public override int Read(char[] cbuf, int off, int len)
    {
        int numRead = 0;
        for (int i = off; i < off + len; i++)
        {
            int c = Read();
            if (c == -1)
                break;
            cbuf[i] = (char)c;
            numRead++;
        }

        return numRead;
    }
}
