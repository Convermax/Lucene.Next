namespace Lucene.Search.MatchHighlight;

/// <summary>
/// A <see cref="IPassageAdjuster"/> that adjusts the <see cref="Passage"/> range to word boundaries hinted by the
/// given <see cref="BreakIterator"/>.
/// </summary>
public class BreakIteratorShrinkingAdjuster : IPassageAdjuster
{
    private readonly BreakIterator bi;
    private string value;

    public BreakIteratorShrinkingAdjuster() : this(BreakIterator.GetWordInstance(Locale.Root))
    {
    }

    public BreakIteratorShrinkingAdjuster(BreakIterator bi)
    {
        this.bi = bi;
    }

    public virtual void CurrentValue(string value)
    {
        this.value = value;
        bi.SetText(new CharSequenceIterator(value));
    }

    public virtual OffsetRange Adjust(Passage passage)
    {
        int from = passage.From;
        if (from > 0)
        {
            while (!bi.IsBoundary(from) || (from < value.Length && Character.IsWhiteSpace(value.CharAt(from))))
            {
                from = bi.Following(from);
                if (from == BreakIterator.Done)
                {
                    from = passage.From;
                    break;
                }
            }

            if (from == value.Length)
            {
                from = passage.From;
            }
        }

        int to = passage.To;
        if (to != value.Length)
        {
            while (!bi.IsBoundary(to) || (to > 0 && Character.IsWhiteSpace(value.CharAt(to - 1))))
            {
                to = bi.Preceding(to);
                if (to == BreakIterator.Done)
                {
                    to = passage.To;
                    break;
                }
            }

            if (to == 0)
            {
                to = passage.To;
            }
        }

        foreach (OffsetRange r in passage.Markers)
        {
            from = Math.Min(from, r.From);
            to = Math.Max(to, r.To);
        }

        if (from > to)
        {
            from = to;
        }

        return new OffsetRange(from, to);
    }
}
