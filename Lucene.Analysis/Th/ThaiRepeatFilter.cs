using Lucene.Analysis;
using Lucene.Analysis.Tokenattributes;
using Lucene.Util;
using System;

namespace Lucene.Analysis.Th;

/// <summary>
/// A <see cref="TokenFilter"/> that handles Thai Maiyamok (ๆ, U+0E46), which denotes word repetition
/// (reduplication).
/// </summary>
public sealed class ThaiRepeatFilter : TokenFilter
{
    /// <summary>
    /// Thai Maiyamok character (ๆ)
    /// </summary>
    public const char MAIYAMOK = '\u0E46';

    private readonly CharTermAttribute termAtt;
    private readonly OffsetAttribute offsetAtt;
    private readonly PositionIncrementAttribute posIncAtt;

    private readonly CharsRefBuilder lastTerm = new CharsRefBuilder();
    private int pendingRepeats = 0;
    private int repeatIndex = 0;
    private int[] repeatStarts = new int[4];
    private int[] repeatEnds = new int[4];
    private State savedState;

    /// <summary>
    /// Creates a new ThaiRepeatFilter.
    /// </summary>
    /// <param name="input">the input <see cref="TokenStream"/></param>
    public ThaiRepeatFilter(TokenStream input) : base(input)
    {
        termAtt = AddAttribute<CharTermAttribute>(typeof(CharTermAttribute));
        offsetAtt = AddAttribute<OffsetAttribute>(typeof(OffsetAttribute));
        posIncAtt = AddAttribute<PositionIncrementAttribute>(typeof(PositionIncrementAttribute));
    }

    public override bool IncrementToken()
    {
        if (pendingRepeats > 0)
        {
            RestoreState(savedState);
            termAtt.CopyBuffer(lastTerm.Chars(), 0, lastTerm.Length());
            posIncAtt.SetPositionIncrement(1);
            offsetAtt.SetOffset(repeatStarts[repeatIndex], repeatEnds[repeatIndex]);
            repeatIndex++;
            pendingRepeats--;
            return true;
        }

        while (input.IncrementToken())
        {
            char[] buffer = termAtt.Buffer;
            int len = termAtt.Length;
            int origStart = offsetAtt.StartOffset();
            int origEnd = offsetAtt.EndOffset();

            // Case 1: Token consists entirely of Maiyamok characters (e.g. "ๆ" or "ๆๆ")
            if (IsAllMaiyamok(buffer, len))
            {
                if (lastTerm.Length() == 0)
                {
                    // No preceding token (dangling Maiyamok at stream start); discard
                    continue;
                }
                int count = len;
                termAtt.CopyBuffer(lastTerm.Chars(), 0, lastTerm.Length());
                if (count > 1)
                {
                    int firstEnd = Math.Min(origEnd, origStart + 1);
                    offsetAtt.SetOffset(origStart, firstEnd);
                    EnsureRepeatCapacity(count - 1);
                    for (int i = 0; i < count - 1; i++)
                    {
                        int s = Math.Min(origEnd, origStart + 1 + i);
                        int e = (i == count - 2) ? origEnd : Math.Min(origEnd, s + 1);
                        repeatStarts[i] = s;
                        repeatEnds[i] = e;
                    }
                    savedState = CaptureState();
                    pendingRepeats = count - 1;
                    repeatIndex = 0;
                }
                return true;
            }

            // Case 2: Token has trailing Maiyamok attached (e.g. "เร็วๆ")
            int maiyamokCount = 0;
            while (len - 1 - maiyamokCount >= 0 && buffer[len - 1 - maiyamokCount] == MAIYAMOK)
            {
                maiyamokCount++;
            }
            if (maiyamokCount > 0)
            {
                int baseLen = len - maiyamokCount;
                termAtt.SetLength(baseLen);
                lastTerm.CopyChars(termAtt.Buffer, 0, termAtt.Length);

                int baseEnd = Math.Max(origStart, origEnd - maiyamokCount);
                offsetAtt.SetOffset(origStart, baseEnd);

                EnsureRepeatCapacity(maiyamokCount);
                for (int i = 0; i < maiyamokCount; i++)
                {
                    int s = Math.Min(origEnd, baseEnd + i);
                    int e = (i == maiyamokCount - 1) ? origEnd : Math.Min(origEnd, s + 1);
                    repeatStarts[i] = s;
                    repeatEnds[i] = e;
                }

                savedState = CaptureState();
                pendingRepeats = maiyamokCount;
                repeatIndex = 0;
                return true;
            }

            // Normal token without Maiyamok
            lastTerm.CopyChars(buffer, 0, len);
            return true;
        }

        return false;
    }

    private void EnsureRepeatCapacity(int count)
    {
        if (count > repeatStarts.Length)
        {
            repeatStarts = new int[count];
            repeatEnds = new int[count];
        }
    }

    private static bool IsAllMaiyamok(char[] buffer, int len)
    {
        if (len == 0)
        {
            return false;
        }
        for (int i = 0; i < len; i++)
        {
            if (buffer[i] != MAIYAMOK)
            {
                return false;
            }
        }
        return true;
    }

    public override void Reset()
    {
        base.Reset();
        lastTerm.Clear();
        pendingRepeats = 0;
        repeatIndex = 0;
        savedState = null;
    }
}
