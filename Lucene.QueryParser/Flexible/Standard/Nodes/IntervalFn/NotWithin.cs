using Lucene.Analysis;
using Lucene.Queries.Intervals;
using System.Globalization;

namespace Lucene.QueryParsers.Flexible.Standard.Nodes.IntervalFn;

/// <summary>
/// Node that represents <c>Intervals.NotWithin(IntervalsSource, int, IntervalsSource)</c>.
/// </summary>
public class NotWithin : IntervalFunction
{
    private readonly int positions;
    private readonly IntervalFunction minuend, subtrahend;
    public NotWithin(IntervalFunction minuend, int positions, IntervalFunction subtrahend)
    {
        this.positions = positions;
        this.minuend = Objects.RequireNonNull(minuend);
        this.subtrahend = Objects.RequireNonNull(subtrahend);
    }

    public override IntervalsSource ToIntervalSource(string field, Analyzer analyzer)
    {
        return Intervals.NotWithin(minuend.ToIntervalSource(field, analyzer), positions, subtrahend.ToIntervalSource(field, analyzer));
    }

    public override string ToString()
    {
        return string.Format(CultureInfo.InvariantCulture, "fn:notWithin({0} {1} {2})", minuend, positions, subtrahend);
    }
}
