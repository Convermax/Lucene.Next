using Lucene.Analysis.Charfilter;
using System;

namespace Lucene.Analysis.Th;

/// <summary>
/// A <see cref="CharFilter"/> that normalizes Thai text at the character stream level before tokenization.
/// </summary>
/// <remarks>@since 10.6.0</remarks>
public class ThaiCharFilter : BaseCharFilter
{
    private readonly char[] inputBuffer = new char[8];
    private int inBufLen = 0;
    private bool eof = false;

    private int outputOff = 0;
    private int cumulativeDiff = 0;
    private char prevChar = (char)0;
    private char pendingOutputChar = (char)0;

    /// <summary>
    /// Creates a new ThaiCharFilter wrapping the given <see cref="System.IO.TextReader"/>.
    /// </summary>
    /// <param name="in">the input reader</param>
    public ThaiCharFilter(System.IO.TextReader @in) : base(@in)
    {
    }

    public override int Read()
    {
        if (pendingOutputChar != 0)
        {
            char c = pendingOutputChar;
            pendingOutputChar = (char)0;
            prevChar = c;
            outputOff++;
            return c;
        }

        while (true)
        {
            FillBuffer();

            if (inBufLen == 0)
            {
                return -1;
            }

            char c0 = inputBuffer[0];

            // 1. Zero-width character removal (U+200B, U+200C, U+200D, U+FEFF)
            if (c0 == '\u200B' || c0 == '\u200C' || c0 == '\u200D' || c0 == '\uFEFF')
            {
                ShiftBuffer(1);
                cumulativeDiff++;
                AddOffCorrectMap(outputOff, cumulativeDiff);
                continue;
            }

            // 2. Deduplicate consecutive identical diacritics / tone marks
            if (IsThaiDiacritic(c0) && c0 == prevChar)
            {
                ShiftBuffer(1);
                cumulativeDiff++;
                AddOffCorrectMap(outputOff, cumulativeDiff);
                continue;
            }

            // 3. Double Sara E (เ + เ -> แ)
            if (c0 == '\u0E40' && inBufLen >= 2 && inputBuffer[1] == '\u0E40')
            {
                ShiftBuffer(2);
                cumulativeDiff++;
                AddOffCorrectMap(outputOff + 1, cumulativeDiff);
                prevChar = '\u0E41';
                outputOff++;
                return '\u0E41';
            }

            // 4. Sara Am recomposition
            if (c0 == '\u0E4D')
            {
                // Subcase 4A: Nikhahit + Sara Aa (ํ + า -> ำ)
                if (inBufLen >= 2 && inputBuffer[1] == '\u0E32')
                {
                    ShiftBuffer(2);
                    cumulativeDiff++;
                    AddOffCorrectMap(outputOff + 1, cumulativeDiff);
                    prevChar = '\u0E33';
                    outputOff++;
                    return '\u0E33';
                }
                // Subcase 4B: Nikhahit + Tone + Sara Aa (ํ + tone + า -> tone + ำ)
                if (inBufLen >= 3 && IsThaiTone(inputBuffer[1]) && inputBuffer[2] == '\u0E32')
                {
                    char tone = inputBuffer[1];
                    ShiftBuffer(3);
                    pendingOutputChar = '\u0E33';
                    cumulativeDiff++;
                    AddOffCorrectMap(outputOff + 2, cumulativeDiff);
                    prevChar = tone;
                    outputOff++;
                    return tone;
                }
            }

            // 5. Misplaced tone mark before above/below vowel: swap to canonical order
            if (IsThaiTone(c0) && inBufLen >= 2 && IsThaiAboveBelowVowel(inputBuffer[1]))
            {
                char vowel = inputBuffer[1];
                char tone = c0;
                inputBuffer[0] = vowel;
                inputBuffer[1] = tone;
                continue;
            }

            // 6. Lakkhangyao (ๅ, U+0E45) -> Sara Aa (า, U+0E32) unless preceded by Ru (ฤ) or Lu (ฦ)
            if (c0 == '\u0E45')
            {
                if (prevChar != '\u0E24' && prevChar != '\u0E26')
                {
                    c0 = '\u0E32';
                }
            }

            // Default: emit character c0
            ShiftBuffer(1);
            prevChar = c0;
            outputOff++;
            return c0;
        }
    }

    public override int Read(char[] cbuf, int off, int len)
    {
        if (len <= 0)
        {
            return 0;
        }
        int numRead = 0;
        for (int i = off; i < off + len; i++)
        {
            int c = Read();
            if (c == -1)
            {
                break;
            }
            cbuf[i] = (char)c;
            numRead++;
        }
        return numRead;
    }

    private void FillBuffer()
    {
        while (!eof && inBufLen < 4)
        {
            int ch = input.Read();
            if (ch == -1)
            {
                eof = true;
                break;
            }
            inputBuffer[inBufLen++] = (char)ch;
        }
    }

    private void ShiftBuffer(int count)
    {
        int remaining = inBufLen - count;
        if (remaining > 0)
        {
            Array.Copy(inputBuffer, count, inputBuffer, 0, remaining);
        }
        inBufLen = remaining;
    }

    private static bool IsThaiDiacritic(char c)
    {
        return c == '\u0E31' || (c >= '\u0E34' && c <= '\u0E3A') || (c >= '\u0E47' && c <= '\u0E4E');
    }

    private static bool IsThaiTone(char c)
    {
        return (c >= '\u0E48' && c <= '\u0E4B') || c == '\u0E4C';
    }

    private static bool IsThaiAboveBelowVowel(char c)
    {
        return c == '\u0E31' || (c >= '\u0E34' && c <= '\u0E3A') || c == '\u0E47';
    }
}
