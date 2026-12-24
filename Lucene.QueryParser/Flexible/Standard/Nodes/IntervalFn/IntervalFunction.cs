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
/// Representation of an interval function that can be converted to <see cref="IntervalsSource"/>.
/// </summary>
public abstract class IntervalFunction
{
    public abstract IntervalsSource ToIntervalSource(string field, Analyzer analyzer);
    public abstract override string ToString();
}
