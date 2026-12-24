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
/// Node that represents <c>Intervals.Containing(IntervalsSource, IntervalsSource)</c>.
/// </summary>
public class Containing : IntervalFunction
{
    private readonly IntervalFunction big;
    private readonly IntervalFunction small;
    public Containing(IntervalFunction big, IntervalFunction small)
    {
        this.big = Objects.RequireNonNull(big);
        this.small = Objects.RequireNonNull(small);
    }

    public override IntervalsSource ToIntervalSource(string field, Analyzer analyzer)
    {
        return Intervals.Containing(big.ToIntervalSource(field, analyzer), small.ToIntervalSource(field, analyzer));
    }

    public override string ToString()
    {
        return String.Format(Locale.ROOT, "fn:containing({0} {1})", big, small);
    }
}
