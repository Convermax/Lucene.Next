using System.Text;
using Lucene.Search;
using static Lucene.Queries.Spans.FilterSpans;

namespace Lucene.Queries.Spans;

/// <summary>
/// <para>
/// Checks to see if the <c>GetMatch()</c> lies between a start and end position
/// </para>
/// <para>
/// See <see cref="SpanFirstQuery"/> for a derivation that is optimized for the case where start
/// position is 0.
/// </para>
/// </summary>
public class SpanPositionRangeQuery : SpanPositionCheckQuery
{
    protected int start;
    protected int end;
    public SpanPositionRangeQuery(SpanQuery match, int start, int end) : base(match)
    {
        this.start = start;
        this.end = end;
    }

    protected override AcceptStatus AcceptPosition(Spans spans)
    {
        if (Asserts.Enabled && !(spans.StartPosition() != spans.EndPosition()))
            throw new InvalidOperationException("spans.StartPosition()!=spans.EndPosition()");
        AcceptStatus res = (spans.StartPosition() >= end) ? AcceptStatus.NO_MORE_IN_CURRENT_DOC : (spans.StartPosition() >= start && spans.EndPosition() <= end) ? AcceptStatus.YES : AcceptStatus.NO;
        return res;
    }

    /// <summary>
    /// </summary>
    /// <returns>The minimum position permitted in a match</returns>
    public virtual int GetStart()
    {
        return start;
    }

    /// <summary>
    /// </summary>
    /// <returns>the maximum end position permitted in a match.</returns>
    public virtual int GetEnd()
    {
        return end;
    }

    public override string ToString(string field)
    {
        StringBuilder buffer = new StringBuilder();
        buffer.Append("spanPosRange(");
        buffer.Append(match.ToString(field));
        buffer.Append(", ").Append(start).Append(", ");
        buffer.Append(end);
        buffer.Append(")");
        return buffer.ToString();
    }

    public override bool Equals(Query o)
    {
        if (!base.Equals(o))
        {
            return false;
        }

        SpanPositionRangeQuery other = (SpanPositionRangeQuery)o;
        return this.end == other.end && this.start == other.start;
    }

    public override int GetHashCode()
    {
        int h = base.GetHashCode() ^ end;
        h = (h * 127) ^ start;
        return h;
    }
}
