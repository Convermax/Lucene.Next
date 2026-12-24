using Lucene.Analysis;
using Lucene.Queries.Intervals;
using J2N;
using J2N.IO;
using J2N.Collections;
using J2N.Numerics;
using J2N.Text;
using J2N.Threading.Atomic;
using J2N.Threading;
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
using Xunit;
using Xunit.Abstractions;

namespace Lucene.Queryparser.Flexible.Standard.Nodes.Intervalfn;

public class Extend : IntervalFunction
{
    private readonly int before, after;
    private readonly IntervalFunction source;
    public Extend(IntervalFunction source, int before, int after)
    {
        this.source = Objects.RequireNonNull(source);
        this.before = before;
        this.after = after;
    }

    public override IntervalsSource ToIntervalSource(string field, Analyzer analyzer)
    {
        return Intervals.Extend(source.ToIntervalSource(field, analyzer), before, after);
    }

    public override string ToString()
    {
        return String.Format(Locale.ROOT, "fn:extend({0} {1} {2})", source, before, after);
    }
}
