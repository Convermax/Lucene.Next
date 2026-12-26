namespace Lucene.Facet.Ranges;

/// <summary>
/// This implementation assumes the requested ranges <i>do not</i> overlap. With this assumption,
/// we're able to take a simpler approach to accumulating range counts by just binary searching for
/// the appropriate range and counting directly as each value comes in.
/// </summary>
internal class ExclusiveLongRangeCounter : LongRangeCounter
{
    /// <summary>
    /// elementary interval boundaries used for efficient counting (bsearch to find interval)
    /// </summary>
    private readonly long[] boundaries;

    /// <summary>
    /// original range number each elementary interval corresponds to (index into countBuffer)
    /// </summary>
    private readonly int[] rangeNums;

    /// <summary>
    /// number of counted documents that haven't matched any requested ranges
    /// </summary>
    private int missingCount;

    /// <summary>
    /// whether-or-not the multi-valued doc currently being counted has matched any ranges
    /// </summary>
    private bool multiValuedDocMatchedRange;

    internal ExclusiveLongRangeCounter(LongRange[] ranges, int[] countBuffer) : base(countBuffer)
    {
        // Create a copy of the requested ranges, sorted by min, and keeping track of the original
        // position:
        LongRangeAndPos[] sortedRanges = new LongRangeAndPos[ranges.Length];
        for (int i = 0; i < ranges.Length; i++)
        {
            sortedRanges[i] = new LongRangeAndPos(ranges[i], i);
        }

        Array.Sort(sortedRanges, Comparer<LongRangeAndPos>.Create((a, b) => a.Range.Min.CompareTo(b.Range.Min)));

        // Create elementary intervals, which include requested ranges and "gaps" in-between:
        IList<InclusiveRange> elementaryIntervals = BuildElementaryIntervals(sortedRanges);

        // Keep track of elementary interval boundary ends (for bsearching) along with the requested
        // range they map back to (and -1 when they map to a "gap" range):
        boundaries = new long[elementaryIntervals.Count];
        rangeNums = new int[elementaryIntervals.Count];
        Arrays.Fill(rangeNums, -1);
        int currRange = 0;
        for (int i = 0; i < boundaries.Length; i++)
        {
            boundaries[i] = elementaryIntervals[i].end;
            if (currRange < sortedRanges.Length)
            {
                LongRangeAndPos curr = sortedRanges[currRange];
                if (boundaries[i] == curr.Range.Max)
                {
                    rangeNums[i] = curr.Pos;
                    currRange++;
                }
            }
        }
    }

    internal override void StartMultiValuedDoc()
    {
        base.StartMultiValuedDoc();
        multiValuedDocMatchedRange = false;
    }

    internal override bool EndMultiValuedDoc()
    {
        return multiValuedDocMatchedRange;
    }

    internal override void AddSingleValued(long v)
    {
        if (RangeCount() == 0)
        {
            missingCount++;
            return;
        }

        base.AddSingleValued(v);
    }

    internal override void AddSingleValued(ReadOnlySpan<long> values)
    {
        if (RangeCount() == 0)
        {
            missingCount += values.Length;
            return;
        }

        base.AddSingleValued(values);
    }

    internal override int Finish()
    {
        // Nothing much to do in this case since we're able to count directly into the requested
        // ranges as we go in this implementation. Just report any missing count:
        return missingCount;
    }

    protected override long[] Boundaries()
    {
        return boundaries;
    }

    protected override void ProcessSingleValuedHit(int elementaryIntervalNum)
    {
        ProcessSingleValuedHits(elementaryIntervalNum, 1);
    }

    protected override void ProcessSingleValuedHits(int elementaryIntervalNum, int count)
    {
        int rangeNum = rangeNums[elementaryIntervalNum];
        if (rangeNum != -1)
        {
            // The elementary interval we matched against corresponds to a requested
            // range, so increment it:
            Increment(rangeNum, count);
        }
        else
        {
            // The matched elementary interval is a "gap" range, so the doc isn't
            // present in any requested ranges:
            missingCount += count;
        }
    }

    protected override void ProcessMultiValuedHit(int elementaryIntervalNum)
    {
        int rangeNum = rangeNums[elementaryIntervalNum];
        if (rangeNum != -1)
        {
            // The elementary interval we matched against corresponds to a requested
            // range, so increment it. We can do this without fear of double-counting
            // since we know the requested ranges don't overlap:
            Increment(rangeNum);
            multiValuedDocMatchedRange = true;
        }
    }

    /// <summary>
    /// Create elementary intervals, which include requested ranges and "gaps" in-between. This logic
    /// assumes no requested ranges overlap, and that the incoming ranges have already been sorted.
    /// </summary>
    private static IList<InclusiveRange> BuildElementaryIntervals(LongRangeAndPos[] sortedRanges)
    {
        IList<InclusiveRange> elementaryIntervals = new List<InclusiveRange>();
        long prev = long.MinValue;
        foreach (LongRangeAndPos range in sortedRanges)
        {
            if (range.Range.Min > prev)
            {
                // add a "gap" range preceding requested range if necessary:
                elementaryIntervals.Add(new InclusiveRange(prev, range.Range.Min - 1));
            }
            // add the requested range:
            elementaryIntervals.Add(new InclusiveRange(range.Range.Min, range.Range.Max));
            prev = range.Range.Max + 1;
        }

        if (elementaryIntervals.IsEmpty() == false)
        {
            long lastEnd = elementaryIntervals[elementaryIntervals.Count - 1].end;
            if (lastEnd < long.MaxValue)
            {
                elementaryIntervals.Add(new InclusiveRange(lastEnd + 1, long.MaxValue));
            }
        }
        else
        {
            // If no ranges were requested, create a single entry from MIN_VALUE to MAX_VALUE:
            elementaryIntervals.Add(new InclusiveRange(long.MinValue, long.MaxValue));
        }

        return elementaryIntervals;
    }

    /// <summary>
    /// Simple container for a requested range and its original position
    /// </summary>
    private record LongRangeAndPos(LongRange Range, int Pos)
    {
    }
}
