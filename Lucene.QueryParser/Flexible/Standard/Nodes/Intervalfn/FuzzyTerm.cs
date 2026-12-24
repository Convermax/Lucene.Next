using Lucene.Analysis;
using Lucene.Queries.Intervals;
using Lucene.Search;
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

public class FuzzyTerm : IntervalFunction
{
    private readonly string term;
    private readonly int maxEdits;
    private readonly int maxExpansions;
    public FuzzyTerm(string term, int maxEdits, int maxExpansions)
    {
        this.term = term;
        this.maxEdits = maxEdits == null ? FuzzyQuery.defaultMaxEdits : maxEdits;
        this.maxExpansions = maxExpansions == null ? Intervals.DEFAULT_MAX_EXPANSIONS : maxExpansions;
    }

    public override IntervalsSource ToIntervalSource(string field, Analyzer analyzer)
    {
        return Intervals.FuzzyTerm(term, maxEdits, FuzzyQuery.defaultPrefixLength, FuzzyQuery.defaultTranspositions, maxExpansions);
    }

    public override string ToString()
    {
        return String.Format(Locale.ROOT, "fn:fuzzyTerm({0} {1}{2})", AnalyzedText.RequiresQuotes(term) ? '"' + term + '"' : term, maxEdits, maxExpansions);
    }
}
