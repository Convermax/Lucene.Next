using Lucene.Analysis;
using Lucene.Queries.Intervals;
using System.Globalization;

namespace Lucene.QueryParsers.Flexible.Standard.Nodes.IntervalFn;

/// <summary>
/// Node that represents <c>Intervals.NonOverlapping(IntervalsSource, IntervalsSource)</c> .
/// </summary>
public class NonOverlapping : IntervalFunction
{
    private readonly IntervalFunction minuend;
    private readonly IntervalFunction subtrahend;
    public NonOverlapping(IntervalFunction minuend, IntervalFunction subtrahend)
    {
        this.minuend = Objects.RequireNonNull(minuend);
        this.subtrahend = Objects.RequireNonNull(subtrahend);
    }

    public override IntervalsSource ToIntervalSource(string field, Analyzer analyzer)
    {
        return Intervals.NonOverlapping(minuend.ToIntervalSource(field, analyzer), subtrahend.ToIntervalSource(field, analyzer));
    }

    public override string ToString()
    {
        return string.Format(CultureInfo.InvariantCulture, "fn:nonOverlapping({0} {1})", minuend, subtrahend);
    }
}
