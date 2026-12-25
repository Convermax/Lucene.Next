using Lucene.Analysis;
using Lucene.Queries.Intervals;
using Lucene.Search;
using System.Globalization;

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
    public FuzzyTerm(string term, int? maxEdits, int? maxExpansions)
    {
        this.term = term;
        this.maxEdits = maxEdits ?? FuzzyQuery.DefaultMaxEdits;
        this.maxExpansions = maxExpansions ?? Intervals.DefaultMaxExpansions;
    }

    public override IntervalsSource ToIntervalSource(string field, Analyzer analyzer)
    {
        return Intervals.FuzzyTerm(term, maxEdits, FuzzyQuery.DefaultPrefixLength, FuzzyQuery.DefaultTranspositions, maxExpansions);
    }

    public override string ToString()
    {
        return string.Format(CultureInfo.InvariantCulture, "fn:fuzzyTerm({0} {1}{2})", AnalyzedText.RequiresQuotes(term) ? '"' + term + '"' : term, maxEdits, maxExpansions);
    }
}
