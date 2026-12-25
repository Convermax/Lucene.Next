using Lucene.Analysis;
using Lucene.Queries.Intervals;
using System.Globalization;

namespace Lucene.QueryParsers.Flexible.Standard.Nodes.IntervalFn;

/// <summary>
/// Node that represents <c>Intervals.After(IntervalsSource, IntervalsSource)</c>.
/// </summary>
public class After : IntervalFunction
{
    private readonly IntervalFunction source;
    private readonly IntervalFunction reference;
    public After(IntervalFunction source, IntervalFunction reference)
    {
        this.source = Objects.RequireNonNull(source);
        this.reference = Objects.RequireNonNull(reference);
    }

    public override IntervalsSource ToIntervalSource(string field, Analyzer analyzer)
    {
        return Intervals.After(source.ToIntervalSource(field, analyzer), reference.ToIntervalSource(field, analyzer));
    }

    public override string ToString()
    {
        return string.Format(CultureInfo.InvariantCulture, "fn:after({0} {1})", source, reference);
    }
}
