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

public class AtLeast : IntervalFunction
{
    private readonly int minShouldMatch;
    private readonly IList<IntervalFunction> sources;
    public AtLeast(int minShouldMatch, IList<IntervalFunction> sources)
    {
        this.minShouldMatch = minShouldMatch;
        this.sources = Objects.RequireNonNull(sources);
    }

    public override IntervalsSource ToIntervalSource(string field, Analyzer analyzer)
    {
        return Intervals.AtLeast(minShouldMatch, sources.Stream().Map(((intervalFunction) => intervalFunction.ToIntervalSource(field, analyzer))).ToArray<IntervalsSource[]>());
    }

    public override string ToString()
    {
        return String.Format(Locale.ROOT, "fn:atLeast({0} {1})", minShouldMatch, sources.Stream().Map(IntervalFunction.ToString()).Collect(Collectors.Joining(" ")));
    }
}
