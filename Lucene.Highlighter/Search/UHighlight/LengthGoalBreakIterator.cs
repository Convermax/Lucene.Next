namespace Lucene.Search.UHighlight;

/// <summary>
/// <para>
/// Wraps another <see cref="BreakIterator"/> to skip past breaks that would result in passages that are
/// too short. It's still possible to get a short passage but only at the very end of the input text.
/// </para>
/// <para>
/// Important: This is not a general purpose <see cref="BreakIterator"/>; it's only designed to work in
/// a way compatible with the <see cref="UnifiedHighlighter"/>. Some assumptions are checked with Java
/// assertions.
/// </para>
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public class LengthGoalBreakIterator : BreakIterator
{
    private readonly BreakIterator baseIter;
    private readonly int lengthGoal;
    // how much text to align before match-fragment, valid in range [0, 1]
    private readonly float fragmentAlignment;
    // if false then is "closest to" length
    private readonly bool isMinimumLength;
    private int currentCache;

    /// <summary>
    /// Breaks will be at least <c>minLength</c> apart (to the extent possible), while trying to
    /// position the match inside the fragment according to <c>fragmentAlignment</c>.
    /// </summary>
    public static LengthGoalBreakIterator CreateMinLength(BreakIterator baseIter, int minLength, float fragmentAlignment)
    {
        return new LengthGoalBreakIterator(baseIter, minLength, fragmentAlignment, true, baseIter.Current);
    }

    /// <summary>
    /// Breaks will be on average <c>targetLength</c> apart; the closest break to this target (before
    /// or after) is chosen. The match will be positioned according to <c>fragmentAlignment</c> as
    /// much as possible.
    /// </summary>
    public static LengthGoalBreakIterator CreateClosestToLength(BreakIterator baseIter, int targetLength, float fragmentAlignment)
    {
        return new LengthGoalBreakIterator(baseIter, targetLength, fragmentAlignment, false, baseIter.Current);
    }

    private LengthGoalBreakIterator(BreakIterator baseIter, int lengthGoal, float fragmentAlignment, bool isMinimumLength, int currentCache)
    {
        this.baseIter = baseIter;
        this.currentCache = currentCache;
        this.lengthGoal = lengthGoal;
        if (fragmentAlignment < 0.0F || fragmentAlignment > 1.0F || !float.IsFinite(fragmentAlignment))
        {
            throw new ArgumentException("fragmentAlignment must be >= zero and <= one");
        }

        this.fragmentAlignment = fragmentAlignment;
        this.isMinimumLength = isMinimumLength;
    }

    // note: the only methods that will get called are setText(txt), getText(),
    // getSummaryPassagesNoHighlight: current(), first(), next()
    // highlightOffsetsEnums: preceding(int), and following(int)
    //   Nonetheless we make some attempt to implement the rest; mostly delegating.
    public override string ToString()
    {
        string goalDesc = isMinimumLength ? "minLen" : "targetLen";
        return GetType().GetSimpleName() + "{" + goalDesc + "=" + lengthGoal + ", fragAlign=" + JavaText.Format(fragmentAlignment) + ", baseIter=" + baseIter + "}";
    }

    public override object Clone()
    {
        return new LengthGoalBreakIterator((BreakIterator)baseIter.Clone(), lengthGoal, fragmentAlignment, isMinimumLength, currentCache);
    }

    public override CharacterIterator GetText()
    {
        return baseIter.GetText();
    }

    public override void SetText(string newText)
    {
        baseIter.SetText(newText);
        currentCache = baseIter.Current;
    }

    public override void SetText(CharacterIterator newText)
    {
        baseIter.SetText(newText);
        currentCache = baseIter.Current;
    }

    public override int Current => currentCache;

    public override int First()
    {
        return currentCache = baseIter.First();
    }

    public override int Last()
    {
        return currentCache = baseIter.Last();
    }

    public override int Next(int n)
    {
        if (Asserts.Enabled && !false)
            throw new InvalidOperationException("Not supported");
        return baseIter.Next(n); // probably wrong
    }

    // Called by getSummaryPassagesNoHighlight to generate default summary.
    public override int Next()
    {
        return Following(currentCache, currentCache + lengthGoal);
    }

    public override int Previous()
    {
        if (Asserts.Enabled && !false)
            throw new InvalidOperationException("Not supported");
        return baseIter.Previous();
    }

    public override int Following(int matchEndIndex)
    {
        return Following(matchEndIndex, (matchEndIndex + 1) + (int)(lengthGoal * (1.0F - fragmentAlignment)));
    }

    private int Following(int matchEndIndex, int targetIdx)
    {
        if (targetIdx >= GetText().EndIndex)
        {
            if (currentCache == baseIter.Last())
            {
                return Done;
            }

            return currentCache = baseIter.Last();
        }

        int afterIdx = baseIter.Following(targetIdx - 1);
        if (afterIdx == Done)
        {
            currentCache = baseIter.Last();
            return Done;
        }

        if (afterIdx == targetIdx)
        { // right on the money
            return currentCache = afterIdx;
        }

        if (isMinimumLength)
        { // thus never undershoot
            return currentCache = afterIdx;
        }

        // note: it is a shame that we invoke preceding() *one more time*; BI's are sometimes expensive.

        // Find closest break to target
        int beforeIdx = baseIter.Preceding(targetIdx);
        if (targetIdx - beforeIdx < afterIdx - targetIdx && beforeIdx > matchEndIndex)
        {
            return currentCache = beforeIdx;
        }

        return currentCache = afterIdx;
    }

    // called at start of new Passage given first word start offset
    public override int Preceding(int matchStartIndex)
    {
        int targetIdx = (matchStartIndex - 1) - (int)(lengthGoal * fragmentAlignment);
        if (targetIdx <= 0)
        {
            if (currentCache == baseIter.First())
            {
                return Done;
            }

            return currentCache = baseIter.First();
        }

        int beforeIdx = baseIter.Preceding(targetIdx + 1);
        if (beforeIdx == Done)
        {
            currentCache = baseIter.First();
            return Done;
        }

        if (beforeIdx == targetIdx)
        { // right on the money
            return currentCache = beforeIdx;
        }

        if (isMinimumLength)
        { // thus never undershoot
            return currentCache = beforeIdx;
        }

        // note: it is a shame that we invoke following() *one more time*; BI's are sometimes expensive.

        // Find closest break to target
        int afterIdx = baseIter.Following(targetIdx - 1);
        if (afterIdx - targetIdx < targetIdx - beforeIdx && afterIdx < matchStartIndex)
        {
            return currentCache = afterIdx;
        }

        return currentCache = beforeIdx;
    }

    public override bool IsBoundary(int offset)
    {
        if (Asserts.Enabled && !false)
            throw new InvalidOperationException("Not supported");
        return baseIter.IsBoundary(offset);
    }
}
