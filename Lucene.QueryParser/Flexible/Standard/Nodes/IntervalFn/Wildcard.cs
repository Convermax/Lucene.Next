using Lucene.Analysis;
using Lucene.Queries.Intervals;
using Lucene.Util;
using System.Globalization;

namespace Lucene.QueryParsers.Flexible.Standard.Nodes.IntervalFn;

/// <summary>
/// Node that represents <c>Intervals.Wildcard(BytesRef)</c>.
/// </summary>
public class Wildcard : IntervalFunction
{
    private readonly string wildcard;
    private readonly int maxExpansions;
    public Wildcard(string wildcard, int maxExpansions)
    {
        this.wildcard = wildcard;
        this.maxExpansions = maxExpansions;
    }

    public override IntervalsSource ToIntervalSource(string field, Analyzer analyzer)
    {
        if (maxExpansions == 0)
        {
            return Intervals.Wildcard(new BytesRef(wildcard));
        }
        else
        {
            return Intervals.Wildcard(new BytesRef(wildcard), maxExpansions);
        }
    }

    public override string ToString()
    {
        return string.Format(CultureInfo.InvariantCulture, "fn:wildcard({0}{1})", wildcard, maxExpansions == 0 ? "" : " maxExpansions:" + maxExpansions);
    }
}
