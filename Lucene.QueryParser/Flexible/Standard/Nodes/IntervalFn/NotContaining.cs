using Lucene.Analysis;
using Lucene.Queries.Intervals;
using System.Globalization;

namespace Lucene.QueryParsers.Flexible.Standard.Nodes.IntervalFn;

/// <summary>
/// Node that represents <c>Intervals.NotContaining(IntervalsSource, IntervalsSource)</c>.
/// </summary>
public class NotContaining : IntervalFunction
{
    private readonly IntervalFunction minuend;
    private readonly IntervalFunction subtrahend;
    public NotContaining(IntervalFunction minuend, IntervalFunction subtrahend)
    {
        this.minuend = Objects.RequireNonNull(minuend);
        this.subtrahend = Objects.RequireNonNull(subtrahend);
    }

    public override IntervalsSource ToIntervalSource(string field, Analyzer analyzer)
    {
        return Intervals.NotContaining(minuend.ToIntervalSource(field, analyzer), subtrahend.ToIntervalSource(field, analyzer));
    }

    public override string ToString()
    {
        return string.Format(CultureInfo.InvariantCulture, "fn:notContaining({0} {1})", minuend, subtrahend);
    }
}
