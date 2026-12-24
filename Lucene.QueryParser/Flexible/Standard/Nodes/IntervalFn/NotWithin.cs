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
/// Node that represents <c>Intervals.NotWithin(IntervalsSource, int, IntervalsSource)</c>.
/// </summary>
public class NotWithin : IntervalFunction
{
    private readonly int positions;
    private readonly IntervalFunction minuend, subtrahend;
    public NotWithin(IntervalFunction minuend, int positions, IntervalFunction subtrahend)
    {
        this.positions = positions;
        this.minuend = Objects.RequireNonNull(minuend);
        this.subtrahend = Objects.RequireNonNull(subtrahend);
    }

    public override IntervalsSource ToIntervalSource(string field, Analyzer analyzer)
    {
        return Intervals.NotWithin(minuend.ToIntervalSource(field, analyzer), positions, subtrahend.ToIntervalSource(field, analyzer));
    }

    public override string ToString()
    {
        return String.Format(Locale.ROOT, "fn:notWithin({0} {1} {2})", minuend, positions, subtrahend);
    }
}
