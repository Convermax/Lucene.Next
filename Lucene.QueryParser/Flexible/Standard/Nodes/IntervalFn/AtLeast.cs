using Lucene.Analysis;
using Lucene.Queries.Intervals;
using System.Globalization;

namespace Lucene.QueryParsers.Flexible.Standard.Nodes.IntervalFn;

/// <summary>
/// Node that represents <c>Intervals.AtLeast(int, IntervalsSource[])</c>.
/// </summary>
public class AtLeast : IntervalFunction
{
    private readonly int minShouldMatch;
    private readonly IList<IntervalFunction> sources;
    public AtLeast(int minShouldMatch, IList<IntervalFunction> sources)
    {
        this.minShouldMatch = minShouldMatch;
        this.sources = Objects.RequireNonNull(sources);
    }

    public override IntervalsSource ToIntervalSource(string field, Analyzer analyzer)
    {
        return Intervals.AtLeast(minShouldMatch, sources.Select(intervalFunction => intervalFunction.ToIntervalSource(field, analyzer)).ToArray());
    }

    public override string ToString()
    {
        return string.Format(CultureInfo.InvariantCulture, "fn:atLeast({0} {1})", minShouldMatch, string.Join(" ", sources.Select(s => s.ToString())));
    }
}
