using Lucene.Analysis;
using Lucene.Queries.Intervals;
using System.Globalization;

namespace Lucene.QueryParsers.Flexible.Standard.Nodes.IntervalFn;

/// <summary>
/// Node that represents <c>Intervals.Ordered(IntervalsSource[])</c>.
/// </summary>
public class Ordered : IntervalFunction
{
    private readonly IList<IntervalFunction> sources;
    public Ordered(IList<IntervalFunction> sources)
    {
        this.sources = Objects.RequireNonNull(sources);
    }

    public override IntervalsSource ToIntervalSource(string field, Analyzer analyzer)
    {
        return Intervals.Ordered(sources.Select(intervalFunction => intervalFunction.ToIntervalSource(field, analyzer)).ToArray());
    }

    public override string ToString()
    {
        return string.Format(CultureInfo.InvariantCulture, "fn:ordered({0})", string.Join(" ", sources.Select(s => s.ToString())));
    }
}
