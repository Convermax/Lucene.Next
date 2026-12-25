using Lucene.Analysis;
using Lucene.Queries.Intervals;
using System.Globalization;

namespace Lucene.QueryParsers.Flexible.Standard.Nodes.IntervalFn;

/// <summary>
/// Node that represents <c>Intervals.Unordered(IntervalsSource[])</c>.
/// </summary>
public class Unordered : IntervalFunction
{
    private readonly IList<IntervalFunction> sources;
    public Unordered(IList<IntervalFunction> sources)
    {
        this.sources = Objects.RequireNonNull(sources);
    }

    public override IntervalsSource ToIntervalSource(string field, Analyzer analyzer)
    {
        return Intervals.Unordered(sources.Select(intervalFunction => intervalFunction.ToIntervalSource(field, analyzer)).ToArray());
    }

    public override string ToString()
    {
        return string.Format(CultureInfo.InvariantCulture, "fn:unordered({0})", string.Join(" ", sources.Select(s => s.ToString())));
    }
}
