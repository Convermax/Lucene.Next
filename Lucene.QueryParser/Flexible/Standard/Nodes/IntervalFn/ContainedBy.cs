using Lucene.Analysis;
using Lucene.Queries.Intervals;
using System.Globalization;

namespace Lucene.QueryParsers.Flexible.Standard.Nodes.IntervalFn;

/// <summary>
/// Node that represents <c>Intervals.ContainedBy(IntervalsSource, IntervalsSource)</c>.
/// </summary>
public class ContainedBy : IntervalFunction
{
    private readonly IntervalFunction big;
    private readonly IntervalFunction small;
    public ContainedBy(IntervalFunction small, IntervalFunction big)
    {
        this.small = Objects.RequireNonNull(small);
        this.big = Objects.RequireNonNull(big);
    }

    public override IntervalsSource ToIntervalSource(string field, Analyzer analyzer)
    {
        return Intervals.ContainedBy(small.ToIntervalSource(field, analyzer), big.ToIntervalSource(field, analyzer));
    }

    public override string ToString()
    {
        return string.Format(CultureInfo.InvariantCulture, "fn:containedBy({0} {1})", small, big);
    }
}
