using Lucene.Analysis;
using Lucene.Queries.Intervals;
using System.Globalization;

namespace Lucene.QueryParsers.Flexible.Standard.Nodes.IntervalFn;

/// <summary>
/// Node that represents <c>Intervals.Or(IntervalsSource[])</c>.
/// </summary>
public class Or : IntervalFunction
{
    private readonly IList<IntervalFunction> sources;
    public Or(IList<IntervalFunction> sources)
    {
        this.sources = Objects.RequireNonNull(sources);
    }

    public override IntervalsSource ToIntervalSource(string field, Analyzer analyzer)
    {
        return Intervals.Or(sources.Select(intervalFunction => intervalFunction.ToIntervalSource(field, analyzer)).ToArray());
    }

    public override string ToString()
    {
        return string.Format(CultureInfo.InvariantCulture, "fn:or({0})", string.Join(" ", sources.Select(s => s.ToString())));
    }
}
