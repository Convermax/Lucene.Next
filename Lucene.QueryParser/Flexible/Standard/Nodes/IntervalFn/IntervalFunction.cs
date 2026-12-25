using Lucene.Analysis;
using Lucene.Queries.Intervals;

namespace Lucene.QueryParsers.Flexible.Standard.Nodes.IntervalFn;

/// <summary>
/// Representation of an interval function that can be converted to <see cref="IntervalsSource"/>.
/// </summary>
public abstract class IntervalFunction
{
    public abstract IntervalsSource ToIntervalSource(string field, Analyzer analyzer);
    public abstract override string ToString();
}
