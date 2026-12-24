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

public class NotContainedBy : IntervalFunction
{
    private readonly IntervalFunction small;
    private readonly IntervalFunction big;
    public NotContainedBy(IntervalFunction small, IntervalFunction big)
    {
        this.small = Objects.RequireNonNull(small);
        this.big = Objects.RequireNonNull(big);
    }

    public override IntervalsSource ToIntervalSource(string field, Analyzer analyzer)
    {
        return Intervals.NotContainedBy(small.ToIntervalSource(field, analyzer), big.ToIntervalSource(field, analyzer));
    }

    public override string ToString()
    {
        return String.Format(Locale.ROOT, "fn:notContainedBy({0} {1})", small, big);
    }
}
