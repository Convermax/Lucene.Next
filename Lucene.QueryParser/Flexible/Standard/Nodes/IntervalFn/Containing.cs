using Lucene.Analysis;
using Lucene.Queries.Intervals;
using System.Globalization;

namespace Lucene.QueryParsers.Flexible.Standard.Nodes.IntervalFn;

/// <summary>
/// Node that represents <c>Intervals.Containing(IntervalsSource, IntervalsSource)</c>.
/// </summary>
public class Containing : IntervalFunction
{
    private readonly IntervalFunction big;
    private readonly IntervalFunction small;
    public Containing(IntervalFunction big, IntervalFunction small)
    {
        this.big = Objects.RequireNonNull(big);
        this.small = Objects.RequireNonNull(small);
    }

    public override IntervalsSource ToIntervalSource(string field, Analyzer analyzer)
    {
        return Intervals.Containing(big.ToIntervalSource(field, analyzer), small.ToIntervalSource(field, analyzer));
    }

    public override string ToString()
    {
        return string.Format(CultureInfo.InvariantCulture, "fn:containing({0} {1})", big, small);
    }
}
