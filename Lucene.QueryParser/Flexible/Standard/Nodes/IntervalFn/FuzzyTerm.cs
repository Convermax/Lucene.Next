using Lucene.Analysis;
using Lucene.Queries.Intervals;
using Lucene.Search;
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
/// An interval function equivalent to <see cref="FuzzyQuery"/>. A fuzzy term expands to a disjunction of
/// intervals of terms that are within the specified <c>maxEdits</c> from the provided term. A limit
/// of <c>maxExpansions</c> prevents the internal implementation from blowing up on too many
/// potential candidate terms.
/// </summary>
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
