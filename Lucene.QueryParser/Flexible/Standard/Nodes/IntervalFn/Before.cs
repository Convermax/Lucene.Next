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
/// Node that represents <c>Intervals.Before(IntervalsSource, IntervalsSource)</c>.
/// </summary>
public class Before : IntervalFunction
{
    private readonly IntervalFunction source;
    private readonly IntervalFunction reference;
    public Before(IntervalFunction source, IntervalFunction reference)
    {
        this.source = Objects.RequireNonNull(source);
        this.reference = Objects.RequireNonNull(reference);
    }

    public override IntervalsSource ToIntervalSource(string field, Analyzer analyzer)
    {
        return Intervals.Before(source.ToIntervalSource(field, analyzer), reference.ToIntervalSource(field, analyzer));
    }

    public override string ToString()
    {
        return String.Format(Locale.ROOT, "fn:before({0} {1})", source, reference);
    }
}
