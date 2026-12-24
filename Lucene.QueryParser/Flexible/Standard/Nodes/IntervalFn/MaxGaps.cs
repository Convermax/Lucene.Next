using Lucene.Analysis;
using Lucene.Queries.Intervals;
using System;
using System.Collections.Generic;
using System.Numerics;
using System.Net;
using System.Collections.ObjectModel;
using System.Collections.Concurrent;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Diagnostics;

namespace Lucene.QueryParsers.Flexible.Standard.Nodes.IntervalFn;

/// <summary>
/// Node that represents <c>Intervals.Maxgaps(int, IntervalsSource)</c>.
/// </summary>
public class MaxGaps : IntervalFunction
{
    private readonly int maxGaps;
    private readonly IntervalFunction source;
    public MaxGaps(int maxGaps, IntervalFunction source)
    {
        this.maxGaps = maxGaps;
        this.source = Objects.RequireNonNull(source);
    }

    public override IntervalsSource ToIntervalSource(string field, Analyzer analyzer)
    {
        return Intervals.Maxgaps(maxGaps, source.ToIntervalSource(field, analyzer));
    }

    public override string ToString()
    {
        return String.Format(Locale.ROOT, "fn:maxgaps({0} {1})", maxGaps, source);
    }
}
