using System.Runtime.Intrinsics;

namespace Lucene.Facet.Ranges;

/// <summary>
/// <para>
/// Counter for numeric ranges. Works for both single- and multi-valued cases (assuming you use it
/// correctly).
/// </para>
/// <para>
/// Usage notes: When counting a document field that only has a single value, callers should call
/// addSingleValued() with the value. Whenever a document field has multiple values, callers should
/// call startMultiValuedDoc() at the beginning of processing the document, followed by
/// addMultiValued() with each value before finally calling endMultiValuedDoc() at the end of
/// processing the document. The call to endMultiValuedDoc() will respond with a boolean indicating
/// whether-or-not the specific document matched against at least one of the ranges being counted.
/// Finally, after processing all documents, the caller should call finish(). This final call will
/// ensure the contents of the user-provided <c>countBuffer</c> contains accurate counts (each index
/// corresponding to the provided <c>LongRange</c> in <c>ranges</c>). The final call to finish()
/// will also report how many additional documents did not match against any ranges. The combination
/// of the endMultiValuedDoc() boolean responses and the number reported by finish() communicates the
/// total number of missing documents. Note that the call to finish() will not report any documents
/// already reported missing by endMultiValuedDoc().
/// </para>
/// </summary>
internal abstract class LongRangeCounter
{
    /// <summary>
    /// accumulated counts for all of the ranges
    /// </summary>
    private readonly int[] countBuffer;

    /// <summary>
    /// for multi-value docs, we keep track of the last elementary interval we've counted so we can use
    /// that as a lower-bound when counting subsequent values. this takes advantage of the fact that
    /// values within a given doc are sorted.
    /// </summary>
    protected int multiValuedDocLastSeenElementaryInterval;

    internal static LongRangeCounter Create(LongRange[] ranges, int[] countBuffer)
    {
        if (HasOverlappingRanges(ranges))
        {
            return new OverlappingLongRangeCounter(ranges, countBuffer);
        }
        else
        {
            return new ExclusiveLongRangeCounter(ranges, countBuffer);
        }
    }

    protected LongRangeCounter(int[] countBuffer)
    {
        // We'll populate the user-provided count buffer with range counts:
        this.countBuffer = countBuffer;
    }

    /// <summary>
    /// Start processing a new doc. It's unnecessary to call this for single-value cases.
    /// </summary>
    internal virtual void StartMultiValuedDoc()
    {
        multiValuedDocLastSeenElementaryInterval = -1;
    }

    /// <summary>
    /// Finish processing a new doc. Returns whether-or-not the document contributed a count to at
    /// least one range. It's unnecessary to call this for single-value cases.
    /// </summary>
    internal abstract bool EndMultiValuedDoc();

    /// <summary>
    /// Count a single valued doc
    /// </summary>
    internal virtual void AddSingleValued(long v)
    {
        // NOTE: this works too, but it's ~6% slower on a simple
        // test with a high-freq TermQuery w/ range faceting on
        // wikimediumall:
        /*
        int index = Arrays.binarySearch(boundaries, v);
        if (index < 0) {
        index = -index-1;
        }
        leafCounts[index]++;
        */

        // Binary search to find matched elementary range; we
        // are guaranteed to find a match because the last
        // boundary is Long.MAX_VALUE:
        long[] boundaries = Boundaries();

        int lo = 0;
        int hi = boundaries.Length - 1;
        while (true)
        {
            int mid = (lo + hi) >>> 1;
            if (v <= boundaries[mid])
            {
                if (mid == 0)
                {
                    ProcessSingleValuedHit(mid);
                    return;
                }
                else
                {
                    hi = mid - 1;
                }
            }
            else if (v > boundaries[mid + 1])
            {
                lo = mid + 1;
            }
            else
            {
                ProcessSingleValuedHit(mid + 1);
                return;
            }
        }
    }

    /// <summary>
    /// Counts many single values at once. The boundaries are few, so each value is compared with all of them, and no branch depends on it.
    /// </summary>
    internal virtual void AddSingleValued(ReadOnlySpan<long> values)
    {
        long[] boundaries = Boundaries();
        if (boundaries.Length > MostToCompare)
        {
            foreach (long value in values)
            {
                AddSingleValued(value);
            }

            return;
        }

        // the last boundary is Long.MAX_VALUE, nothing is beyond it
        ReadOnlySpan<long> compared = boundaries.AsSpan(0, boundaries.Length - 1);
        Span<int> counts = stackalloc int[MostToCompare];
        int i = 0;
        for (; i <= values.Length - Vector256<long>.Count; i += Vector256<long>.Count)
        {
            Vector256<long> some = Vector256.Create(values.Slice(i));
            Vector256<long> interval = Vector256<long>.Zero;
            foreach (long boundary in compared)
            {
                // a lane is -1 where the value is beyond the boundary
                interval -= Vector256.GreaterThan(some, Vector256.Create(boundary));
            }

            counts[(int)interval[0]]++;
            counts[(int)interval[1]]++;
            counts[(int)interval[2]]++;
            counts[(int)interval[3]]++;
        }

        for (; i < values.Length; i++)
        {
            int interval = 0;
            foreach (long boundary in compared)
            {
                interval += values[i] > boundary ? 1 : 0;
            }

            counts[interval]++;
        }

        for (int interval = 0; interval < boundaries.Length; interval++)
        {
            if (counts[interval] != 0)
            {
                ProcessSingleValuedHits(interval, counts[interval]);
            }
        }
    }

    // beyond that a search is quicker
    private const int MostToCompare = 32;

    /// <summary>
    /// Count a multi-valued doc value
    /// </summary>
    internal virtual void AddMultiValued(long v)
    {
        if (RangeCount() == 0)
        {
            return; // don't bother if there aren't any requested ranges
        }

        long[] boundaries = Boundaries();

        // First check if we've "advanced" beyond the last elementary interval we counted for this doc.
        // If we haven't, there's no sense doing anything else:
        if (multiValuedDocLastSeenElementaryInterval != -1 && v <= boundaries[multiValuedDocLastSeenElementaryInterval])
        {
            return;
        }

        // Also check if we've already counted the last elementary interval. If so, there's nothing
        // else to count for this doc:
        int nextCandidateElementaryInterval = multiValuedDocLastSeenElementaryInterval + 1;
        if (nextCandidateElementaryInterval == boundaries.Length)
        {
            return;
        }

        // Binary search in the range of the next candidate interval up to the last interval:
        int lo = nextCandidateElementaryInterval;
        int hi = boundaries.Length - 1;
        while (true)
        {
            int mid = (lo + hi) >>> 1;
            if (v <= boundaries[mid])
            {
                if (mid == nextCandidateElementaryInterval)
                {
                    ProcessMultiValuedHit(mid);
                    multiValuedDocLastSeenElementaryInterval = mid;
                    return;
                }
                else
                {
                    hi = mid - 1;
                }
            }
            else if (v > boundaries[mid + 1])
            {
                lo = mid + 1;
            }
            else
            {
                int idx = mid + 1;
                ProcessMultiValuedHit(idx);
                multiValuedDocLastSeenElementaryInterval = idx;
                return;
            }
        }
    }

    /// <summary>
    /// Finish processing all documents. This will return the number of docs that didn't contribute to
    /// any ranges (that weren't already reported when calling endMultiValuedDoc()).
    /// </summary>
    internal abstract int Finish();

    /// <summary>
    /// Provide boundary information for elementary intervals (max inclusive value per interval)
    /// </summary>
    protected abstract long[] Boundaries();

    /// <summary>
    /// Process a single-value "hit" against an elementary interval.
    /// </summary>
    protected abstract void ProcessSingleValuedHit(int elementaryIntervalNum);

    /// <summary>
    /// The same for several documents
    /// </summary>
    protected abstract void ProcessSingleValuedHits(int elementaryIntervalNum, int count);

    /// <summary>
    /// Process a multi-value "hit" against an elementary interval.
    /// </summary>
    protected abstract void ProcessMultiValuedHit(int elementaryIntervalNum);

    /// <summary>
    /// Increment the specified range by one.
    /// </summary>
    protected void Increment(int rangeNum)
    {
        countBuffer[rangeNum]++;
    }

    /// <summary>
    /// Increment the specified range by the specified count.
    /// </summary>
    protected void Increment(int rangeNum, int count)
    {
        countBuffer[rangeNum] += count;
    }

    /// <summary>
    /// Number of ranges requested by the caller.
    /// </summary>
    protected int RangeCount()
    {
        return countBuffer.Length;
    }

    /// <summary>
    /// Determine whether-or-not any requested ranges overlap
    /// </summary>
    private static bool HasOverlappingRanges(LongRange[] ranges)
    {
        if (ranges.Length == 0)
        {
            return false;
        }

        // Copy before sorting so we don't mess with the caller's original ranges:
        LongRange[] sortedRanges = new LongRange[ranges.Length];
        Array.Copy(ranges, 0, sortedRanges, 0, ranges.Length);
        Array.Sort(sortedRanges, Comparer<LongRange>.Create((a, b) => a.Min.CompareTo(b.Min)));

        long previousMax = sortedRanges[0].Max;
        for (int i = 1; i < sortedRanges.Length; i++)
        {
            // Ranges overlap if the next min is <= the previous max (note that LongRange models
            // closed ranges, so equal limit points are considered overlapping):
            if (sortedRanges[i].Min <= previousMax)
            {
                return true;
            }

            previousMax = sortedRanges[i].Max;
        }

        return false;
    }

    protected internal sealed class InclusiveRange
    {
        internal readonly long start;
        internal readonly long end;

        internal InclusiveRange(long start, long end)
        {
            if (Asserts.Enabled && !(end >= start))
                throw new InvalidOperationException("end>=start");
            this.start = start;
            this.end = end;
        }

        public override string ToString()
        {
            return start + " to " + end;
        }
    }
}
