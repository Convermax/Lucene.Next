using Lucene.Analysis;
using Lucene.Queries.Intervals;
using System.Globalization;

namespace Lucene.QueryParsers.Flexible.Standard.Nodes.IntervalFn;

/// <summary>
/// Node that represents <c>Intervals.Maxwidth(int, IntervalsSource)</c>.
/// </summary>
public class MaxWidth : IntervalFunction
{
    private readonly int width;
    private readonly IntervalFunction source;
    public MaxWidth(int width, IntervalFunction source)
    {
        this.width = width;
        this.source = Objects.RequireNonNull(source);
    }

    public override IntervalsSource ToIntervalSource(string field, Analyzer analyzer)
    {
        return Intervals.Maxwidth(width, source.ToIntervalSource(field, analyzer));
    }

    public override string ToString()
    {
        return string.Format(CultureInfo.InvariantCulture, "fn:maxwidth({0} {1})", width, source);
    }
}
