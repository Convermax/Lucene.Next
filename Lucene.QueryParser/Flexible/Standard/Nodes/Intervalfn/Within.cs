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
        return String.Format(Locale.ROOT, "fn:within({0} {1} {2})", source, positions, reference);
    }
}
