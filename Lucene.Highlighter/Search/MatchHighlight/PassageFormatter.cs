using System.Text;

namespace Lucene.Search.MatchHighlight;

/// <summary>
/// <para>
/// Formats a collection of <see cref="Passage">passages</see> over a given string, cleaning up and
/// resolving restrictions concerning overlaps, allowed sub-ranges over the input string and length
/// restrictions.
/// </para>
/// <para>
/// Passages are demarcated with constructor-provided ellipsis and start/end marker sequences.
/// </para>
/// </summary>
public class PassageFormatter
{
    private readonly string ellipsis;
    private readonly Func<OffsetRange, string> markerStart;
    private readonly Func<OffsetRange, string> markerEnd;

    private readonly List<OffsetRange> markerStack = new List<OffsetRange>();

    public PassageFormatter(string ellipsis, string markerStart, string markerEnd) : this(ellipsis, _ => markerStart, _ => markerEnd)
    {
    }

    public PassageFormatter(string ellipsis, Func<OffsetRange, string> markerStart, Func<OffsetRange, string> markerEnd)
    {
        this.ellipsis = ellipsis;
        this.markerStart = markerStart;
        this.markerEnd = markerEnd;
    }

    public virtual IList<string> Format(string value, IList<Passage> passages, IList<OffsetRange> ranges)
    {
        if (Asserts.Enabled && !PassageSelector.SortedAndNonOverlapping(passages))
            throw new InvalidOperationException("PassageSelector.SortedAndNonOverlapping(passages)");
        if (Asserts.Enabled && !PassageSelector.SortedAndNonOverlapping(ranges))
            throw new InvalidOperationException("PassageSelector.SortedAndNonOverlapping(ranges)");
        if (Asserts.Enabled && !WithinRange(new OffsetRange(0, value.Length), passages))
            throw new InvalidOperationException("WithinRange(newOffsetRange(0,value.Length),passages)");

        if (ranges.IsEmpty())
        {
            return Collections.EmptyList<string>();
        }

        List<string> result = new List<string>();
        StringBuilder buf = new StringBuilder();

        int rangeIndex = 0;
        OffsetRange range = ranges[rangeIndex];
        bool done = false;
        foreach (Passage passage in passages)
        {
            // Move to the range of the current passage.
            while (passage.From >= range.To)
            {
                if (++rangeIndex == ranges.Count)
                {
                    done = true;
                    break;
                }

                range = ranges[rangeIndex];
            }

            if (done)
            {
                break;
            }

            if (Asserts.Enabled && !(range.From <= passage.From && range.To >= passage.To))
                throw new InvalidOperationException(range + " ? " + passage);

            buf.SetLength(0);
            if (range.From < passage.From)
            {
                buf.Append(ellipsis);
            }

            Format(buf, value, passage);
            if (range.To > passage.To)
            {
                buf.Append(ellipsis);
            }

            result.Add(buf.ToString());
        }

        return result;
    }

    private bool WithinRange<T>(OffsetRange limits, IList<T> contained)
        where T : OffsetRange
    {
        contained.ForEach(r =>
        {
            if (r.From < limits.From || r.To > limits.To)
            {
                throw new InvalidOperationException(string.Format(Locale.Root, "Range outside of the permitted limit (limit = {0}): {1}", limits, r));
            }
        });
        return true;
    }

    public virtual StringBuilder Format(StringBuilder buf, string value, Passage passage)
    {
        switch (passage.Markers.Count)
        {
            case 0:
                // No markers, full passage appended.
                buf.AppendFromTo(value, passage.From, passage.To);
                break;

            case 1:
                // One marker, trivial and frequent case so it's handled separately.
                OffsetRange m = passage.Markers[0];
                buf.AppendFromTo(value, passage.From, m.From);
                buf.Append(markerStart(m));
                buf.AppendFromTo(value, m.From, m.To);
                buf.Append(markerEnd(m));
                buf.AppendFromTo(value, m.To, passage.To);
                break;

            default:
                // Multiple markers, possibly overlapping or nested.
                markerStack.Clear();
                MultipleMarkers(value, passage, buf, markerStack);
                break;
        }

        return buf;
    }

    /// <summary>
    /// Handle multiple markers, possibly overlapping or nested.
    /// </summary>
    private void MultipleMarkers(string value, Passage p, StringBuilder b, List<OffsetRange> markerStack)
    {
        int at = p.From;
        int max = p.To;
        SlicePoint[] slicePoints = SlicePoints(p);
        foreach (SlicePoint slicePoint in slicePoints)
        {
            b.AppendFromTo(value, at, slicePoint.Offset);
            OffsetRange currentMarker = slicePoint.Marker;
            switch (slicePoint.Type)
            {
                case SlicePointType.Start:
                    markerStack.Add(currentMarker);
                    b.Append(markerStart(currentMarker));
                    break;

                case SlicePointType.End:
                    int markerIndex = markerStack.LastIndexOf(currentMarker);
                    for (int k = markerIndex; k < markerStack.Count; k++)
                    {
                        b.Append(markerEnd(markerStack[k]));
                    }

                    markerStack.RemoveAt(markerIndex);
                    for (int k = markerIndex; k < markerStack.Count; k++)
                    {
                        b.Append(markerStart(markerStack[k]));
                    }

                    break;

                default:
                    throw new Exception();
            }

            at = slicePoint.Offset;
        }

        if (at < max)
        {
            b.AppendFromTo(value, at, max);
        }
    }

    private static SlicePoint[] SlicePoints(Passage p)
    {
        SlicePoint[] slicePoints = new SlicePoint[p.Markers.Count * 2];
        int x = 0;
        foreach (OffsetRange m in p.Markers)
        {
            slicePoints[x++] = new SlicePoint(SlicePointType.Start, m.From, m);
            slicePoints[x++] = new SlicePoint(SlicePointType.End, m.To, m);
        }

        // Order slice points by their offset
        IComparer<SlicePoint> c = Comparer<SlicePoint>.Create((a, b) =>
        {
            int cmp = a.Offset.CompareTo(b.Offset);
            if (cmp != 0) return cmp;
            cmp = Ordering(a.Type).CompareTo(Ordering(b.Type));
            if (cmp != 0) return cmp;
            if (a.Type == SlicePointType.Start)
            {
                // Longer start slice points come first.
                return b.Marker.To.CompareTo(a.Marker.To);
            }
            else
            {
                // Shorter end slice points come first.
                return b.Marker.From.CompareTo(a.Marker.From);
            }
        });

        Arrays.Sort(slicePoints, c);

        return slicePoints;
    }

    private static int Ordering(SlicePointType t) => t == SlicePointType.Start ? 2 : 1;

    internal enum SlicePointType
    {
        Start, End
    }

    internal class SlicePoint
    {
        public readonly int Offset;
        public readonly SlicePointType Type;
        public readonly OffsetRange Marker;

        public SlicePoint(SlicePointType t, int offset, OffsetRange m)
        {
            this.Type = t;
            this.Offset = offset;
            this.Marker = m;
        }

        public override string ToString()
        {
            return "(" + Type + ", " + Marker + ")";
        }
    }
}
