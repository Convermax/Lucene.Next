using J2N;

namespace Lucene.Queries.Spans;

public class NearSpansOrdered : ConjunctionSpans
{
    protected int matchStart = -1;
    protected int matchEnd = -1;
    protected int matchWidth = -1;
    private readonly int allowedSlop;
    public NearSpansOrdered(int allowedSlop, IList<Spans> subSpans) : base(subSpans)
    {
        // -1 startPosition/endPosition also at doc -1
        this.atFirstInCurrentDoc = true;
        this.allowedSlop = allowedSlop;
    }

    internal override bool TwoPhaseCurrentDocMatches()
    {
        if (Asserts.Enabled && !(Unpositioned()))
            throw new InvalidOperationException("Unpositioned()");
        oneExhaustedInCurrentDoc = false;
        while (subSpans[0].NextStartPosition() != NO_MORE_POSITIONS && !oneExhaustedInCurrentDoc)
        {
            if (StretchToOrder() && matchWidth <= allowedSlop)
            {
                return atFirstInCurrentDoc = true;
            }
        }

        return false;
    }

    private bool Unpositioned()
    {
        foreach (Spans span in subSpans)
        {
            if (span.StartPosition() != -1)
                return false;
        }

        return true;
    }

    public override int NextStartPosition()
    {
        if (atFirstInCurrentDoc)
        {
            atFirstInCurrentDoc = false;
            return matchStart;
        }

        oneExhaustedInCurrentDoc = false;
        while (subSpans[0].NextStartPosition() != NO_MORE_POSITIONS && !oneExhaustedInCurrentDoc)
        {
            if (StretchToOrder() && matchWidth <= allowedSlop)
            {
                return matchStart;
            }
        }

        return matchStart = matchEnd = NO_MORE_POSITIONS;
    }

    /// <summary>
    /// Order the subSpans within the same document by using nextStartPosition on all subSpans after
    /// the first as little as necessary. Return true when the subSpans could be ordered in this way,
    /// otherwise at least one is exhausted in the current doc.
    /// </summary>
    private bool StretchToOrder()
    {
        Spans prevSpans = subSpans[0];
        matchStart = prevSpans.StartPosition();
        if (Asserts.Enabled && !(prevSpans.StartPosition() != NO_MORE_POSITIONS))
            throw new InvalidOperationException("prevSpans no start position " + prevSpans);
        if (Asserts.Enabled && !(prevSpans.EndPosition() != NO_MORE_POSITIONS))
            throw new InvalidOperationException("prevSpans.EndPosition()!=NO_MORE_POSITIONS");
        matchWidth = 0;
        for (int i = 1; i < subSpans.Length; i++)
        {
            Spans spans = subSpans[i];
            if (Asserts.Enabled && !(spans.StartPosition() != NO_MORE_POSITIONS))
                throw new InvalidOperationException("spans.StartPosition()!=NO_MORE_POSITIONS");
            if (Asserts.Enabled && !(spans.EndPosition() != NO_MORE_POSITIONS))
                throw new InvalidOperationException("spans.EndPosition()!=NO_MORE_POSITIONS");
            if (AdvancePosition(spans, prevSpans.EndPosition()) == NO_MORE_POSITIONS)
            {
                oneExhaustedInCurrentDoc = true;
                return false;
            }

            matchWidth += (spans.StartPosition() - prevSpans.EndPosition());
            prevSpans = spans;
        }

        matchEnd = subSpans[subSpans.Length - 1].EndPosition();
        // all subSpans ordered and non overlapping
        return true;
    }

    private static int AdvancePosition(Spans spans, int position)
    {
        if (spans is SpanNearQuery.GapSpans)
        {
            return ((SpanNearQuery.GapSpans)(spans)).SkipToPosition(position);
        }

        while (spans.StartPosition() < position)
        {
            spans.NextStartPosition();
        }

        return spans.StartPosition();
    }

    public override int StartPosition()
    {
        return atFirstInCurrentDoc ? -1 : matchStart;
    }

    public override int EndPosition()
    {
        return atFirstInCurrentDoc ? -1 : matchEnd;
    }

    public override int Width()
    {
        return matchWidth;
    }

    public override void Collect(SpanCollector collector)
    {
        foreach (Spans span in subSpans)
        {
            span.Collect(collector);
        }
    }
}
