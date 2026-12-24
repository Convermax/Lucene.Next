using System.Text;
using static Lucene.Queries.Spans.FilterSpans;

namespace Lucene.Queries.Spans;

/// <summary>
/// <para>
/// Matches spans near the beginning of a field.
/// </para>
/// <para>
/// This class is a simple extension of <see cref="SpanPositionRangeQuery"/> in that it assumes the
/// start to be zero and only checks the end boundary.
/// </para>
/// </summary>
public class SpanFirstQuery : SpanPositionRangeQuery
{
    /// <summary>
    /// Construct a SpanFirstQuery matching spans in <c>match</c> whose end position is less than
    /// or equal to <c>end</c>.
    /// </summary>
    public SpanFirstQuery(SpanQuery match, int end) : base(match, 0, end)
    {
    }

    protected override AcceptStatus AcceptPosition(Spans spans)
    {
        if (Asserts.Enabled && !(spans.StartPosition() != spans.EndPosition()))
            throw new InvalidOperationException("start equals end: " + spans.StartPosition());
        if (spans.StartPosition() >= end)
            return AcceptStatus.NO_MORE_IN_CURRENT_DOC;
        else if (spans.EndPosition() <= end)
            return AcceptStatus.YES;
        else
            return AcceptStatus.NO;
    }

    public override string ToString(string field)
    {
        StringBuilder buffer = new StringBuilder();
        buffer.Append("spanFirst(");
        buffer.Append(match.ToString(field));
        buffer.Append(", ");
        buffer.Append(end);
        buffer.Append(")");
        return buffer.ToString();
    }
}
