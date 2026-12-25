using Lucene.Analysis;
using Lucene.Queries.Intervals;
using System.Globalization;

namespace Lucene.QueryParsers.Flexible.Standard.Nodes.IntervalFn;

/// <summary>
/// Node that represents <c>Intervals.Within(IntervalsSource, int, IntervalsSource)</c>.
/// </summary>
public class Within : IntervalFunction
{
    private readonly int positions;
    private readonly IntervalFunction source, reference;
    public Within(IntervalFunction source, int positions, IntervalFunction reference)
    {
        this.positions = positions;
        this.source = Objects.RequireNonNull(source);
        this.reference = Objects.RequireNonNull(reference);
    }

    public override IntervalsSource ToIntervalSource(string field, Analyzer analyzer)
    {
        return Intervals.Within(source.ToIntervalSource(field, analyzer), positions, reference.ToIntervalSource(field, analyzer));
    }

    public override string ToString()
    {
        return string.Format(CultureInfo.InvariantCulture, "fn:within({0} {1} {2})", source, positions, reference);
    }
}
