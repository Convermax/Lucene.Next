using Lucene.Analysis;
using Lucene.Queries.Intervals;
using Lucene.Util;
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
        return String.Format(Locale.ROOT, "fn:wildcard({0}{1})", wildcard, maxExpansions == 0 ? "" : " maxExpansions:" + maxExpansions);
    }
}
