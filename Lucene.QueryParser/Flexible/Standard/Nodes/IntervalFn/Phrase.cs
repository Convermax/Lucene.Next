using Lucene.Analysis;
using Lucene.Queries.Intervals;
using System.Globalization;

namespace Lucene.QueryParsers.Flexible.Standard.Nodes.IntervalFn;

/// <summary>
/// Node that represents <c>Intervals.Phrase(string[])</c>.
/// </summary>
public class Phrase : IntervalFunction
{
    private readonly IList<IntervalFunction> sources;
    public Phrase(IList<IntervalFunction> sources)
    {
        this.sources = Objects.RequireNonNull(sources);
    }

    public override IntervalsSource ToIntervalSource(string field, Analyzer analyzer)
    {
        return Intervals.Phrase(sources.Select(intervalFunction => intervalFunction.ToIntervalSource(field, analyzer)).ToArray());
    }

    public override string ToString()
    {
        return string.Format(CultureInfo.InvariantCulture, "fn:phrase({0})", string.Join(" ", sources.Select(s => s.ToString())));
    }
}
