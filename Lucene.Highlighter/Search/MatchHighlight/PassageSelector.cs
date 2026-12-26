using Lucene.Util;

namespace Lucene.Search.MatchHighlight;

/// <summary>
/// Selects fragments of text that score best for the given set of highlight markers.
/// </summary>
public class PassageSelector
{
    public static readonly IComparer<Passage> DefaultScorer = Comparer<Passage>.Create((a, b) =>
    {
        // Compare the number of highlights first.
        int v;
        v = a.Markers.Count.CompareTo(b.Markers.Count);
        if (v != 0)
        {
            return v;
        }

        // Total number of characters covered by the highlights.
        int len1 = 0, len2 = 0;
        foreach (OffsetRange o in a.Markers)
        {
            len1 += o.Length;
        }

        foreach (OffsetRange o in b.Markers)
        {
            len2 += o.Length;
        }

        if (len1 != len2)
        {
            return len1.CompareTo(len2);
        }

        return b.From.CompareTo(a.From);
    });

    private readonly IComparer<Passage> passageScorer;
    private readonly IPassageAdjuster passageAdjuster;

    public PassageSelector() : this(DefaultScorer, null)
    {
    }

    public PassageSelector(IComparer<Passage> passageScorer, IPassageAdjuster passageAdjuster)
    {
        this.passageScorer = passageScorer;
        this.passageAdjuster = passageAdjuster;
    }

    public virtual IList<Passage> PickBest(string value, IList<OffsetRange> markers, int maxPassageWindow, int maxPassages)
    {
        return PickBest(value, markers, maxPassageWindow, maxPassages, ListUtils.Of(new OffsetRange(0, value.Length)));
    }

    public virtual IList<Passage> PickBest(string value, IList<OffsetRange> markers, int maxPassageWindow, int maxPassages, IList<OffsetRange> permittedPassageRanges)
    {
        if (Asserts.Enabled && !SortedAndNonOverlapping(permittedPassageRanges))
            throw new InvalidOperationException("SortedAndNonOverlapping(permittedPassageRanges)");

        // Handle odd special cases early.
        if (value.Length == 0 || maxPassageWindow == 0)
        {
            return Collections.EmptyList<Passage>();
        }

        // minimum priority queue size of 16 so that small maxPassages values don't
        // return too few passages due to subsequent passage merges
        int pqSize = Math.Max(16, maxPassages);

        // Best passages so far.
        PriorityQueue<Passage> pq = PriorityQueue<Passage>.UsingComparator(pqSize, passageScorer);

        markers = SplitOrTruncateToWindows(markers, maxPassageWindow, permittedPassageRanges);

        // Sort markers by their start offset, shortest first.
        markers.Sort(Comparer<OffsetRange>.Create((a, b) =>
        {
            int cmp = a.From.CompareTo(b.From);
            return cmp != 0 ? cmp : a.To.CompareTo(b.To);
        }));
        int max = markers.Count;
        int markerIndex = 0;
        foreach (OffsetRange range in permittedPassageRanges)
        {
            int rangeTo = Math.Min(range.To, value.Length);

            // Skip ranges outside of the value window anyway.
            if (range.From >= rangeTo)
            {
                continue;
            }

            while (markerIndex < max)
            {
                OffsetRange m = markers[markerIndex];

                // Markers are sorted so if the current marker's start is past the range,
                // we can advance, but we need to check the same marker against the new range.
                if (m.From >= rangeTo)
                {
                    break;
                }

                // Check if current marker falls within the range and is smaller than the largest allowed
                // passage window.
                if (m.From >= range.From && m.To <= rangeTo && m.Length <= maxPassageWindow)
                {
                    // Adjust the window range to center the highlight marker.
                    int from = MathUtils.ToIntExact(((long)m.From + m.To - maxPassageWindow) / 2);
                    int to = MathUtils.ToIntExact(((long)m.From + m.To + maxPassageWindow) / 2);
                    if (from < range.From)
                    {
                        to += range.From - from;
                        from = range.From;
                    }

                    if (to > rangeTo)
                    {
                        from -= to - rangeTo;
                        to = rangeTo;
                        if (from < range.From)
                        {
                            from = range.From;
                        }
                    }

                    if (from < to && to <= value.Length)
                    {
                        // Find other markers that are completely inside the passage window.
                        List<OffsetRange> inside = new List<OffsetRange>();
                        int i = markerIndex;
                        while (i > 0 && markers[i - 1].From >= from)
                        {
                            i--;
                        }

                        OffsetRange c;
                        for (; i < max && (c = markers[i]).From < to; i++)
                        {
                            if (c.To <= to)
                            {
                                inside.Add(c);
                            }
                        }

                        if (!inside.IsEmpty())
                        {
                            pq.InsertWithOverflow(new Passage(from, to, inside));
                        }
                    }
                }

                // Advance to the next marker.
                markerIndex++;
            }
        }

        // Collect from the priority queue (reverse the order so that highest-scoring are first).
        Passage[] passages;
        if (pq.Count > 0)
        {
            passages = pq.DrainToArrayHighestFirst(n => new Passage[n]);
        }
        else
        {
            // Handle the default, no highlighting markers case.
            passages = PickDefaultPassage(value, maxPassageWindow, maxPassages, permittedPassageRanges);
        }

        // Correct passage boundaries from maxExclusive window. Typically shrink boundaries until we're
        // on a proper word/sentence boundary.
        if (passageAdjuster != null)
        {
            passageAdjuster.CurrentValue(value);
            for (int x = 0; x < passages.Length; x++)
            {
                Passage p = passages[x];
                OffsetRange newRange = passageAdjuster.Adjust(p);
                if (newRange.From != p.From || newRange.To != p.To)
                {
                    if (Asserts.Enabled && !(newRange.From >= p.From && newRange.To <= p.To))
                        throw new InvalidOperationException("Adjusters must not expand the passage's range: was " + p + " => changed to " + newRange);
                    passages[x] = new Passage(newRange.From, newRange.To, p.Markers);
                }
            }
        }

        // Ensure there are no overlaps on passages. In case of conflicts, better score wins.
        int last = 0;
        for (int i = 0; i < passages.Length; i++)
        {
            Passage a = passages[i];
            if (a != null && a.Length > 0)
            {
                passages[last++] = a;
                for (int j = i + 1; j < passages.Length; j++)
                {
                    Passage b = passages[j];
                    if (b != null)
                    {
                        if (AdjacentOrOverlapping(a, b))
                        {
                            passages[j] = null;
                        }
                    }
                }
            }
        }

        // Remove nullified slots.
        last = Math.Min(last, maxPassages);
        if (passages.Length != last)
        {
            passages = ArrayUtil.CopyOfSubArray(passages, 0, last);
        }

        // Sort in the offset order again.
        Arrays.Sort(passages, Comparer<Passage>.Create((a, b) => a.From.CompareTo(b.From)));

        return Arrays.AsList(passages);
    }

    /// <summary>
    /// Truncate or split highlight markers that cross permitted value boundaries.
    /// </summary>
    private IList<OffsetRange> SplitOrTruncateToWindows(IList<OffsetRange> markers, int maxPassageWindow, IList<OffsetRange> permittedPassageRanges)
    {
        // Process markers overlapping with each permitted window.
        List<OffsetRange> processedMarkers = new List<OffsetRange>(markers.Count);
        foreach (OffsetRange marker in markers)
        {
            foreach (OffsetRange permitted in permittedPassageRanges)
            {
                bool newSlice = false;

                int from = marker.From;
                if (from < permitted.From)
                {
                    from = permitted.From;
                    newSlice = true;
                }

                int to = marker.To;
                if (to > permitted.To)
                {
                    to = permitted.To;
                    newSlice = true;
                }

                if (from >= to)
                {
                    continue;
                }

                if (to - from > maxPassageWindow)
                {
                    to = from + maxPassageWindow;
                    newSlice = true;
                }

                processedMarkers.Add(newSlice ? marker.Slice(from, to) : marker);
            }
        }

        markers = processedMarkers;
        return markers;
    }

    internal static bool SortedAndNonOverlapping<T>(IList<T> permittedPassageRanges)
        where T : OffsetRange
    {
        for (int i = 1; i < permittedPassageRanges.Count; i++)
        {
            T previous = permittedPassageRanges[i - 1];
            T next = permittedPassageRanges[i];
            if (previous.To > next.From)
            {
                throw new InvalidOperationException("Ranges must be sorted and non-overlapping: " + JavaText.Format(permittedPassageRanges));
            }
        }

        return true;
    }

    /// <summary>
    /// Invoked when no passages could be selected (due to constraints or lack of highlight markers).
    /// </summary>
    protected virtual Passage[] PickDefaultPassage(string value, int maxCharacterWindow, int maxPassages, IList<OffsetRange> permittedPassageRanges)
    {
        // Search for the first range that is not empty.
        List<Passage> defaultPassages = new List<Passage>();
        foreach (OffsetRange o in permittedPassageRanges)
        {
            if (defaultPassages.Count >= maxPassages)
            {
                break;
            }

            int to = Math.Min(value.Length, o.To);
            if (o.From < to)
            {
                defaultPassages.Add(new Passage(o.From, o.From + Math.Min(maxCharacterWindow, o.Length), Collections.EmptyList<OffsetRange>()));
            }
        }

        return defaultPassages.ToArray();
    }

    private static bool AdjacentOrOverlapping(Passage a, Passage b)
    {
        if (a.From >= b.From)
        {
            return a.From <= b.To - 1;
        }
        else
        {
            return a.To - 1 >= b.From;
        }
    }
}
