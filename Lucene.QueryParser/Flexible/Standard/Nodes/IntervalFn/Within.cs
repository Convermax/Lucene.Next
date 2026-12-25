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
        return String.Format(Locale.Root, "fn:within({0} {1} {2})", source, positions, reference);
    }
}
