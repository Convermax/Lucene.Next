using Lucene.Analysis;
using Lucene.Queries.Intervals;
using Lucene.Util;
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
/// Node that represents <c>Intervals.Wildcard(BytesRef)</c>.
/// </summary>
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
        return String.Format(Locale.Root, "fn:wildcard({0}{1})", wildcard, maxExpansions == 0 ? "" : " maxExpansions:" + maxExpansions);
    }
}
