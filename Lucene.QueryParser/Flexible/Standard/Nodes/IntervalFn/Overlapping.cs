using Lucene.Analysis;
using Lucene.Queries.Intervals;
using System.Globalization;

namespace Lucene.QueryParsers.Flexible.Standard.Nodes.IntervalFn;

/// <summary>
/// Node that represents <c>Intervals.Overlapping(IntervalsSource, IntervalsSource)</c>.
/// </summary>
public class Overlapping : IntervalFunction
{
    private readonly IntervalFunction source;
    private readonly IntervalFunction reference;
    public Overlapping(IntervalFunction source, IntervalFunction reference)
    {
        this.source = Objects.RequireNonNull(source);
        this.reference = Objects.RequireNonNull(reference);
    }

    public override IntervalsSource ToIntervalSource(string field, Analyzer analyzer)
    {
        return Intervals.Overlapping(source.ToIntervalSource(field, analyzer), reference.ToIntervalSource(field, analyzer));
    }

    public override string ToString()
    {
        return string.Format(CultureInfo.InvariantCulture, "fn:overlapping({0} {1})", source, reference);
    }
}
