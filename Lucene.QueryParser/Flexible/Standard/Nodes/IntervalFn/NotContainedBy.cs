using Lucene.Analysis;
using Lucene.Queries.Intervals;
using System.Globalization;

namespace Lucene.QueryParsers.Flexible.Standard.Nodes.IntervalFn;

/// <summary>
/// Node that represents <c>Intervals.NotContainedBy(IntervalsSource, IntervalsSource)</c>.
/// </summary>
public class NotContainedBy : IntervalFunction
{
    private readonly IntervalFunction small;
    private readonly IntervalFunction big;
    public NotContainedBy(IntervalFunction small, IntervalFunction big)
    {
        this.small = Objects.RequireNonNull(small);
        this.big = Objects.RequireNonNull(big);
    }

    public override IntervalsSource ToIntervalSource(string field, Analyzer analyzer)
    {
        return Intervals.NotContainedBy(small.ToIntervalSource(field, analyzer), big.ToIntervalSource(field, analyzer));
    }

    public override string ToString()
    {
        return string.Format(CultureInfo.InvariantCulture, "fn:notContainedBy({0} {1})", small, big);
    }
}
