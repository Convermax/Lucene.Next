using Lucene.Analysis;
using Lucene.Queries.Intervals;
using System.Globalization;

namespace Lucene.QueryParsers.Flexible.Standard.Nodes.IntervalFn;

/// <summary>
/// Node that represents <c>Intervals.Extend(IntervalsSource, int, int)</c>.
/// </summary>
public class Extend : IntervalFunction
{
    private readonly int before, after;
    private readonly IntervalFunction source;
    public Extend(IntervalFunction source, int before, int after)
    {
        this.source = Objects.RequireNonNull(source);
        this.before = before;
        this.after = after;
    }

    public override IntervalsSource ToIntervalSource(string field, Analyzer analyzer)
    {
        return Intervals.Extend(source.ToIntervalSource(field, analyzer), before, after);
    }

    public override string ToString()
    {
        return string.Format(CultureInfo.InvariantCulture, "fn:extend({0} {1} {2})", source, before, after);
    }
}
