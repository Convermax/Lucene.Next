namespace Lucene.Search.UHighlight;

/// <summary>
/// Virtually slices the text on both sides of every occurrence of the specified character. If the
/// slice is 0-length which happens for adjacent slice characters or when they are at the beginning
/// or end, that character is reported as a boundary. For every slice between the specified
/// characters, it is further processed with a specified BreakIterator. A consequence is that the
/// enclosed BreakIterator will never "see" the splitting character. <br/>
/// <i>Note: <see cref="SetText(CharacterIterator)"/> is unsupported. Use the string version.</i>
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public class SplittingBreakIterator : BreakIterator
{
    private readonly BreakIterator baseIter;
    private readonly char sliceChar;

    private string text;
    private int sliceStartIdx;
    private int sliceEndIdx;
    private int current;

    public SplittingBreakIterator(BreakIterator baseIter, char sliceChar)
    {
        this.baseIter = baseIter;
        this.sliceChar = sliceChar;
    }

    public override void SetText(CharacterIterator newText)
    {
        throw new NotSupportedException("unexpected");
    }

    public override void SetText(string newText)
    {
        this.text = newText;
        First();
    }

    public override CharacterIterator GetText()
    {
        StringCharacterIterator charIter = new StringCharacterIterator(text);
        // API doesn't say what the state should be but it should probably be at the current index.
        charIter.SetIndex(Current);
        return charIter;
    }

    public override int Current
    {
        get
        {
            if (Asserts.Enabled && !(current != Done))
                throw new InvalidOperationException("current!=Done");
            return current; // MUST be updated by the other methods when result isn't DONE.
        }
    }

    public override int First()
    {
        sliceStartIdx = 0;
        sliceEndIdx = text.IndexOf(sliceChar);
        if (sliceEndIdx == -1)
        {
            sliceEndIdx = text.Length;
        }

        if (sliceStartIdx == sliceEndIdx)
        {
            return current = sliceStartIdx;
        }

        baseIter.SetText(text.SubstringFromTo(sliceStartIdx, sliceEndIdx));
        // since setText() sets to first(), just grab current()
        return current = sliceStartIdx + baseIter.Current;
    }

    public override int Last()
    {
        sliceEndIdx = text.Length;
        sliceStartIdx = text.LastIndexOf(sliceChar);
        if (sliceStartIdx == -1)
        {
            sliceStartIdx = 0;
        }
        else
        {
            sliceStartIdx++; // past sliceChar
        }

        if (sliceEndIdx == sliceStartIdx)
        {
            return current = sliceEndIdx;
        }

        baseIter.SetText(text.SubstringFromTo(sliceStartIdx, sliceEndIdx));
        return current = sliceStartIdx + baseIter.Last();
    }

    public override int Next()
    {
        int prevCurrent = current;
        current = sliceStartIdx == sliceEndIdx ? Done : baseIter.Next();
        if (current != Done)
        {
            return current = current + sliceStartIdx;
        }

        if (sliceEndIdx >= text.Length)
        {
            current = prevCurrent; // keep current where it is
            return Done;
        }

        sliceStartIdx = sliceEndIdx + 1;
        sliceEndIdx = IndexOf(text, sliceChar, sliceStartIdx);
        if (sliceEndIdx == -1)
        {
            sliceEndIdx = text.Length;
        }

        if (sliceStartIdx == sliceEndIdx)
        {
            return current = sliceStartIdx;
        }

        baseIter.SetText(text.SubstringFromTo(sliceStartIdx, sliceEndIdx));
        return current = sliceStartIdx + baseIter.Current; // use current() since at first() already
    }

    public override int Previous()
    { // note: closely follows next() but reversed
        int prevCurrent = current;
        current = sliceStartIdx == sliceEndIdx ? Done : baseIter.Previous();
        if (current != Done)
        {
            return current = current + sliceStartIdx;
        }

        if (sliceStartIdx == 0)
        {
            current = prevCurrent; // keep current where it is
            return Done;
        }

        sliceEndIdx = sliceStartIdx - 1;
        sliceStartIdx = LastIndexOf(text, sliceChar, sliceEndIdx - 1);
        if (sliceStartIdx == -1)
        {
            sliceStartIdx = 0;
        }
        else
        {
            sliceStartIdx++; // past sliceChar
        }

        if (sliceStartIdx == sliceEndIdx)
        {
            return current = sliceStartIdx;
        }

        baseIter.SetText(text.SubstringFromTo(sliceStartIdx, sliceEndIdx));
        return current = sliceStartIdx + baseIter.Last();
    }

    public override int Following(int offset)
    {
        // if the offset is not in this slice, update the slice
        if (offset + 1 < sliceStartIdx || offset + 1 > sliceEndIdx)
        {
            if (offset == text.Length)
            { // DONE condition
                Last(); // because https://bugs.openjdk.java.net/browse/JDK-8015110
                return Done;
            }

            sliceStartIdx = LastIndexOf(text, sliceChar, offset); // no +1
            if (sliceStartIdx == -1)
            {
                sliceStartIdx = 0;
            }
            else
            {
                sliceStartIdx++; // move past separator
            }

            sliceEndIdx = IndexOf(text, sliceChar, Math.Max(offset + 1, sliceStartIdx));
            if (sliceEndIdx == -1)
            {
                sliceEndIdx = text.Length;
            }

            if (sliceStartIdx != sliceEndIdx)
            { // otherwise, adjacent separator or separator at end
                baseIter.SetText(text.SubstringFromTo(sliceStartIdx, sliceEndIdx));
            }
        }

        // lookup following() in this slice:
        if (sliceStartIdx == sliceEndIdx)
        {
            return current = offset + 1;
        }
        else
        {
            // note: following() can never be first() if the first character is a boundary (it usually
            // is).
            //   So we have to check if we should call first() instead of following():
            if (offset == sliceStartIdx - 1)
            {
                // the first boundary following this offset is the very first boundary in this slice
                return current = sliceStartIdx + baseIter.First();
            }
            else
            {
                return current = sliceStartIdx + baseIter.Following(offset - sliceStartIdx);
            }
        }
    }

    public override int Preceding(int offset)
    { // note: closely follows following() but reversed
        if (offset - 1 < sliceStartIdx || offset - 1 > sliceEndIdx)
        {
            if (offset == 0)
            { // DONE condition
                First(); // because https://bugs.openjdk.java.net/browse/JDK-8015110
                return Done;
            }

            sliceEndIdx = IndexOf(text, sliceChar, offset); // no -1
            if (sliceEndIdx == -1)
            {
                sliceEndIdx = text.Length;
            }

            sliceStartIdx = LastIndexOf(text, sliceChar, offset - 1);
            if (sliceStartIdx == -1)
            {
                sliceStartIdx = 0;
            }
            else
            {
                sliceStartIdx = Math.Min(sliceStartIdx + 1, sliceEndIdx);
            }

            if (sliceStartIdx != sliceEndIdx)
            { // otherwise, adjacent separator or separator at end
                baseIter.SetText(text.SubstringFromTo(sliceStartIdx, sliceEndIdx));
            }
        }
        // lookup preceding() in this slice:
        if (sliceStartIdx == sliceEndIdx)
        {
            return current = offset - 1;
        }
        else
        {
            // note: preceding() can never be last() if the last character is a boundary (it usually is).
            //   So we have to check if we should call last() instead of preceding():
            if (offset == sliceEndIdx + 1)
            {
                // the last boundary preceding this offset is the very last boundary in this slice
                return current = sliceStartIdx + baseIter.Last();
            }
            else
            {
                return current = sliceStartIdx + baseIter.Preceding(offset - sliceStartIdx);
            }
        }
    }

    public override int Next(int n)
    {
        if (n < 0)
        {
            for (int i = 0; i < -n; i++)
            {
                if (Previous() == Done)
                {
                    return Done;
                }
            }
        }
        else
        {
            for (int i = 0; i < n; i++)
            {
                if (Next() == Done)
                {
                    return Done;
                }
            }
        }

        return Current;
    }

    private static int LastIndexOf(string s, char c, int fromIndex) => fromIndex < 0 || s.Length == 0 ? -1 : s.LastIndexOf(c, Math.Min(fromIndex, s.Length - 1));

    private static int IndexOf(string s, char c, int fromIndex) => fromIndex >= s.Length ? -1 : s.IndexOf(c, Math.Max(0, fromIndex));
}
