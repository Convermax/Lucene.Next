using Lucene.Analysis;
using Lucene.Index;
using Lucene.Search;
using Lucene.Util;
using Lucene.Util.Automaton;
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

namespace Lucene.Queries.Intervals;
public sealed class Intervals
{
    /// <summary>
    /// The default number of expansions in:
    /// 
    /// <ul>
    ///   <li>{@link #multiterm(CompiledAutomaton, String)}
    /// </ul>
    /// </summary>
    public static readonly int DEFAULT_MAX_EXPANSIONS = 128;
    private Intervals()
    {
    }

    /// <summary>
    /// Return an {@link IntervalsSource} exposing intervals for a term
    /// </summary>
    public static IntervalsSource Term(BytesRef term)
    {
        return new TermIntervalsSource(term);
    }

    /// <summary>
    /// Return an {@link IntervalsSource} exposing intervals for a term
    /// </summary>
    public static IntervalsSource Term(string term)
    {
        return new TermIntervalsSource(new BytesRef(term));
    }

    /// <summary>
    /// Return an {@link IntervalsSource} exposing intervals for a term, filtered by the value of the
    /// term's payload at each position
    /// </summary>
    public static IntervalsSource Term(string term, Predicate<BytesRef> payloadFilter)
    {
        return Term(new BytesRef(term), payloadFilter);
    }

    /// <summary>
    /// Return an {@link IntervalsSource} exposing intervals for a term, filtered by the value of the
    /// term's payload at each position
    /// </summary>
    public static IntervalsSource Term(BytesRef term, Predicate<BytesRef> payloadFilter)
    {
        return new PayloadFilteredTermIntervalsSource(term, payloadFilter);
    }

    /// <summary>
    /// Return an {@link IntervalsSource} exposing intervals for a phrase consisting of a list of terms
    /// </summary>
    public static IntervalsSource Phrase(params string[] terms)
    {
        if (terms.Length == 1)
        {
            return Intervals.Term(terms[0]);
        }

        IntervalsSource[] sources = new IntervalsSource[terms.Length];
        int i = 0;
        foreach (string term in terms)
        {
            sources[i] = Term(term);
            i++;
        }

        return Phrase(sources);
    }

    /// <summary>
    /// Return an {@link IntervalsSource} exposing intervals for a phrase consisting of a list of
    /// {@link IntervalsSource interval sources}
    /// </summary>
    public static IntervalsSource Phrase(params IntervalsSource[] subSources)
    {
        return BlockIntervalsSource.Build(DummyArrays.AsList(subSources));
    }

    /// <summary>
    /// Return an {@link IntervalsSource} over the disjunction of a set of sub-sources
    /// 
    /// <p>Automatically rewrites if wrapped by an interval source that is sensitive to internal gaps
    /// </summary>
    public static IntervalsSource Or(params IntervalsSource[] subSources)
    {
        return Or(true, DummyArrays.AsList(subSources));
    }

    /// <summary>
    /// Return an {@link IntervalsSource} over the disjunction of a set of sub-sources
    /// </summary>
    /// <param name = "rewrite">if {@code false}, do not rewrite intervals that are sensitive to internal gaps;
    ///     this may run more efficiently, but can miss valid hits due to minimization</param>
    /// <param name = "subSources">the sources to combine</param>
    public static IntervalsSource Or(bool rewrite, params IntervalsSource[] subSources)
    {
        return Or(rewrite, DummyArrays.AsList(subSources));
    }

    /// <summary>
    /// Return an {@link IntervalsSource} over the disjunction of a set of sub-sources
    /// </summary>
    public static IntervalsSource Or(IList<IntervalsSource> subSources)
    {
        return Or(true, subSources);
    }

    /// <summary>
    /// Return an {@link IntervalsSource} over the disjunction of a set of sub-sources
    /// </summary>
    /// <param name = "rewrite">if {@code false}, do not rewrite intervals that are sensitive to internal gaps;
    ///     this may run more efficiently, but can miss valid hits due to minimization</param>
    /// <param name = "subSources">the sources to combine</param>
    public static IntervalsSource Or(bool rewrite, IList<IntervalsSource> subSources)
    {
        return DisjunctionIntervalsSource.Create(subSources, rewrite);
    }

    /// <summary>
    /// Return an {@link IntervalsSource} over the disjunction of all terms that begin with a prefix
    /// </summary>
    /// <exception cref = "IndexSearcher.TooManyClauses">if the prefix expands to more than {@link
    ///     #DEFAULT_MAX_EXPANSIONS} terms</exception>
    public static IntervalsSource Prefix(BytesRef prefix)
    {
        return Prefix(prefix, DEFAULT_MAX_EXPANSIONS);
    }

    /// <summary>
    /// Expert: Return an {@link IntervalsSource} over the disjunction of all terms that begin with a
    /// prefix
    /// 
    /// <p>WARNING: Setting {@code maxExpansions} to higher than the default value of {@link
    /// #DEFAULT_MAX_EXPANSIONS} can be both slow and memory-intensive
    /// </summary>
    /// <param name = "prefix">the prefix to expand</param>
    /// <param name = "maxExpansions">the maximum number of terms to expand to</param>
    /// <exception cref = "IndexSearcher.TooManyClauses">if the prefix expands to more than {@code maxExpansions} terms</exception>
    public static IntervalsSource Prefix(BytesRef prefix, int maxExpansions)
    {
        CompiledAutomaton ca = new CompiledAutomaton(PrefixQuery.ToAutomaton(prefix), false, true, true);
        return new MultiTermIntervalsSource(ca, maxExpansions, prefix.Utf8ToString() + "*");
    }

    /// <summary>
    /// Return an {@link IntervalsSource} over the disjunction of all terms that match a wildcard glob
    /// </summary>
    /// <exception cref = "IndexSearcher.TooManyClauses">if the wildcard glob expands to more than {@link
    ///     #DEFAULT_MAX_EXPANSIONS} terms</exception>
    /// <remarks>@seeWildcardQuery for glob format</remarks>
    public static IntervalsSource Wildcard(BytesRef wildcard)
    {
        return Wildcard(wildcard, DEFAULT_MAX_EXPANSIONS);
    }

    /// <summary>
    /// Expert: Return an {@link IntervalsSource} over the disjunction of all terms that match a
    /// wildcard glob
    /// 
    /// <p>WARNING: Setting {@code maxExpansions} to higher than the default value of {@link
    /// #DEFAULT_MAX_EXPANSIONS} can be both slow and memory-intensive
    /// </summary>
    /// <param name = "wildcard">the glob to expand</param>
    /// <param name = "maxExpansions">the maximum number of terms to expand to</param>
    /// <exception cref = "IndexSearcher.TooManyClauses">if the wildcard glob expands to more than {@code maxExpansions}
    ///     terms</exception>
    /// <remarks>@seeWildcardQuery for glob format</remarks>
    public static IntervalsSource Wildcard(BytesRef wildcard, int maxExpansions)
    {
        CompiledAutomaton ca = new CompiledAutomaton(WildcardQuery.ToAutomaton(new Term("", wildcard)));
        return new MultiTermIntervalsSource(ca, maxExpansions, wildcard.Utf8ToString());
    }

    /// <summary>
    /// Return an {@link IntervalsSource} over the disjunction of all terms that match a regular
    /// expression
    /// </summary>
    /// <param name = "regexp">regular expression</param>
    /// <exception cref = "IndexSearcher.TooManyClauses">if the regex expands to more than {@link #DEFAULT_MAX_EXPANSIONS}
    ///     terms</exception>
    /// <remarks>@seeRegexpQuery for regexp format</remarks>
    public static IntervalsSource Regexp(BytesRef regexp)
    {
        return Regexp(regexp, DEFAULT_MAX_EXPANSIONS);
    }

    /// <summary>
    /// Expert: Return an {@link IntervalsSource} over the disjunction of all terms that match a
    /// regular expression
    /// 
    /// <p>WARNING: Setting {@code maxExpansions} to higher than the default value of {@link
    /// #DEFAULT_MAX_EXPANSIONS} can be both slow and memory-intensive
    /// </summary>
    /// <param name = "regexp">regular expression</param>
    /// <param name = "maxExpansions">the maximum number of terms to expand to</param>
    /// <exception cref = "IndexSearcher.TooManyClauses">if the regex expands to more than {@link #DEFAULT_MAX_EXPANSIONS}
    ///     terms</exception>
    /// <remarks>@seeRegexpQuery for regexp format</remarks>
    public static IntervalsSource Regexp(BytesRef regexp, int maxExpansions)
    {
        Lucene.Util.Automaton.Automaton automaton = new RegExp(new Term("", regexp).Text()).ToAutomaton();
        automaton = Operations.Determinize(automaton, Operations.DEFAULT_DETERMINIZE_WORK_LIMIT);
        CompiledAutomaton ca = new CompiledAutomaton(automaton, false, true, false);
        return new MultiTermIntervalsSource(ca, maxExpansions, regexp.Utf8ToString());
    }

    /// <summary>
    /// Return an {@link IntervalsSource} over the disjunction of all terms that fall within the given
    /// range
    /// </summary>
    /// <param name = "lowerTerm">The term text at the lower end of the range; can be {@code null} to indicate
    ///     an open-ended range at this end</param>
    /// <param name = "upperTerm">The term text at the upper end of the range; can be {@code null} to indicate
    ///     an open-ended range at this end</param>
    /// <param name = "includeLower">If true, the <code>lowerTerm</code> is included in the range</param>
    /// <param name = "includeUpper">If true, the <code>upperTerm</code> is included in the range</param>
    /// <exception cref = "IndexSearcher.TooManyClauses">if the range expands to more than {@link #DEFAULT_MAX_EXPANSIONS}
    ///     terms</exception>
    public static IntervalsSource Range(BytesRef lowerTerm, BytesRef upperTerm, bool includeLower, bool includeUpper)
    {
        return Range(lowerTerm, upperTerm, includeLower, includeUpper, DEFAULT_MAX_EXPANSIONS);
    }

    /// <summary>
    /// Expert: Return an {@link IntervalsSource} over the disjunction of all terms that fall within
    /// the given range
    /// 
    /// <p>WARNING: Setting {@code maxExpansions} to higher than the default value of {@link
    /// #DEFAULT_MAX_EXPANSIONS} can be both slow and memory-intensive
    /// </summary>
    /// <param name = "lowerTerm">The term text at the lower end of the range; can be {@code null} to indicate
    ///     an open-ended range at this end</param>
    /// <param name = "upperTerm">The term text at the upper end of the range; can be {@code null} to indicate
    ///     an open-ended range at this end</param>
    /// <param name = "includeLower">If true, the <code>lowerTerm</code> is included in the range</param>
    /// <param name = "includeUpper">If true, the <code>upperTerm</code> is included in the range</param>
    /// <param name = "maxExpansions">the maximum number of terms to expand to</param>
    /// <exception cref = "IndexSearcher.TooManyClauses">if the wildcard glob expands to more than {@code maxExpansions}
    ///     terms</exception>
    public static IntervalsSource Range(BytesRef lowerTerm, BytesRef upperTerm, bool includeLower, bool includeUpper, int maxExpansions)
    {
        Lucene.Util.Automaton.Automaton automaton = TermRangeQuery.ToAutomaton(lowerTerm, upperTerm, includeLower, includeUpper);
        CompiledAutomaton ca = new CompiledAutomaton(automaton, false, true, true);
        StringBuilder buffer = new StringBuilder();
        buffer.Append("{");
        buffer.Append(lowerTerm == null ? "* " : lowerTerm.Utf8ToString());
        buffer.Append(",");
        buffer.Append(upperTerm == null ? "*" : upperTerm.Utf8ToString());
        buffer.Append("}");
        return new MultiTermIntervalsSource(ca, maxExpansions, buffer.ToString());
    }

    /// <summary>
    /// A fuzzy term {@link IntervalsSource} matches the disjunction of intervals of terms that are
    /// within the specified {@code maxEdits} from the provided term.
    /// </summary>
    /// <param name = "term">the term to search for</param>
    /// <param name = "maxEdits">must be {@code >= 0} and {@code <  =  } { @ link  ///LevenshteinAutomata # MAXIMUM_SUPPORTED_DISTANCE } , use { @ link  FuzzyQuery # defaultMaxEdits } for  ///the  default , if  needed. </param>
    /// <remarks>@see#fuzzyTerm(String, int, int, boolean, int)</remarks>
    public static IntervalsSource FuzzyTerm(string term, int maxEdits)
    {
        return FuzzyTerm(term, maxEdits, FuzzyQuery.defaultPrefixLength, FuzzyQuery.defaultTranspositions, DEFAULT_MAX_EXPANSIONS);
    }

    /// <summary>
    /// A fuzzy term {@link IntervalsSource} matches the disjunction of intervals of terms that are
    /// within the specified {@code maxEdits} from the provided term.
    /// 
    /// <p>The implementation is delegated to a {@link #multiterm(CompiledAutomaton, int, String)}
    /// interval source, with an automaton sourced from {@link org.apache.lucene.search.FuzzyQuery}.
    /// </summary>
    /// <param name = "term">the term to search for</param>
    /// <param name = "maxEdits">must be {@code >= 0} and {@code <  =  } { @ link  ///LevenshteinAutomata # MAXIMUM_SUPPORTED_DISTANCE } , use { @ link  FuzzyQuery # defaultMaxEdits } for  ///the  default , if  needed. </param>
    /// <param name = "prefixLength">length of common (non-fuzzy) prefix</param>
    /// <param name = "maxExpansions">the maximum number of terms to match. Setting {@code maxExpansions} to
    ///     higher than the default value of {@link #DEFAULT_MAX_EXPANSIONS} can be both slow and
    ///     memory-intensive</param>
    /// <param name = "transpositions">true if transpositions should be treated as a primitive edit operation.
    ///     If this is false, comparisons will implement the classic Levenshtein algorithm.</param>
    public static IntervalsSource FuzzyTerm(string term, int maxEdits, int prefixLength, bool transpositions, int maxExpansions)
    {
        return Intervals.Multiterm(FuzzyQuery.GetFuzzyAutomaton(term, maxEdits, prefixLength, transpositions), maxExpansions, term + "~" + maxEdits);
    }

    /// <summary>
    /// Expert: Return an {@link IntervalsSource} over the disjunction of all terms that are accepted
    /// by the given automaton
    /// </summary>
    /// <param name = "ca">an automaton accepting matching terms</param>
    /// <param name = "pattern">string representation of the given automaton, mostly used in exception messages</param>
    /// <exception cref = "IndexSearcher.TooManyClauses">if the automaton accepts more than {@link
    ///     #DEFAULT_MAX_EXPANSIONS} terms</exception>
    public static IntervalsSource Multiterm(CompiledAutomaton ca, string pattern)
    {
        return Multiterm(ca, DEFAULT_MAX_EXPANSIONS, pattern);
    }

    /// <summary>
    /// Expert: Return an {@link IntervalsSource} over the disjunction of all terms that are accepted
    /// by the given automaton
    /// 
    /// <p>WARNING: Setting {@code maxExpansions} to higher than the default value of {@link
    /// #DEFAULT_MAX_EXPANSIONS} can be both slow and memory-intensive
    /// </summary>
    /// <param name = "ca">an automaton accepting matching terms</param>
    /// <param name = "maxExpansions">the maximum number of terms to expand to</param>
    /// <param name = "pattern">string representation of the given automaton, mostly used in exception messages</param>
    /// <exception cref = "IndexSearcher.TooManyClauses">if the automaton accepts more than {@code maxExpansions} terms</exception>
    public static IntervalsSource Multiterm(CompiledAutomaton ca, int maxExpansions, string pattern)
    {
        return new MultiTermIntervalsSource(ca, maxExpansions, pattern);
    }

    /// <summary>
    /// Create an {@link IntervalsSource} that filters a sub-source by the width of its intervals
    /// </summary>
    /// <param name = "width">the maximum width of intervals in the sub-source to filter</param>
    /// <param name = "subSource">the sub-source to filter</param>
    public static IntervalsSource Maxwidth(int width, IntervalsSource subSource)
    {
        return FilteredIntervalsSource.MaxWidth(subSource, width);
    }

    /// <summary>
    /// Create an {@link IntervalsSource} that filters a sub-source by its gaps
    /// </summary>
    /// <param name = "gaps">the maximum number of gaps in the sub-source to filter</param>
    /// <param name = "subSource">the sub-source to filter</param>
    public static IntervalsSource Maxgaps(int gaps, IntervalsSource subSource)
    {
        return FilteredIntervalsSource.MaxGaps(subSource, gaps);
    }

    /// <summary>
    /// Create an {@link IntervalsSource} that wraps another source, extending its intervals by a
    /// number of positions before and after.
    /// 
    /// <p>This can be useful for adding defined gaps in a block query; for example, to find 'a b [2
    /// arbitrary terms] c', you can call:
    /// 
    /// <pre>
    ///   Intervals.phrase(Intervals.term("a"), Intervals.extend(Intervals.term("b"), 0, 2), Intervals.term("c"));
    /// </pre>
    /// 
    /// Note that calling {@link IntervalIterator#gaps()} on iterators returned by this source
    /// delegates directly to the wrapped iterator, and does not include the extensions.
    /// </summary>
    /// <param name = "source">the source to extend</param>
    /// <param name = "before">how many positions to extend before the delegated interval</param>
    /// <param name = "after">how many positions to extend after the delegated interval</param>
    public static IntervalsSource Extend(IntervalsSource source, int before, int after)
    {
        return new ExtendedIntervalsSource(source, before, after);
    }

    /// <summary>
    /// Create an ordered {@link IntervalsSource}
    /// 
    /// <p>Returns intervals in which the subsources all appear in the given order
    /// </summary>
    /// <param name = "subSources">an ordered set of {@link IntervalsSource} objects</param>
    public static IntervalsSource Ordered(params IntervalsSource[] subSources)
    {
        return OrderedIntervalsSource.Build(DummyArrays.AsList(subSources));
    }

    /// <summary>
    /// Create an unordered {@link IntervalsSource}. Note that if there are multiple intervals ends at
    /// the same position are eligible, only the narrowest one will be returned. For example if asking
    /// for <code>unordered(term("apple"), term("banana"))</code> on field of "apple wolf apple orange
    /// banana", only the "apple orange banana" will be returned.
    /// 
    /// <p>Returns intervals in which all the subsources appear. The subsources may overlap
    /// </summary>
    /// <param name = "subSources">an unordered set of {@link IntervalsSource}s</param>
    public static IntervalsSource Unordered(params IntervalsSource[] subSources)
    {
        return UnorderedIntervalsSource.Build(DummyArrays.AsList(subSources));
    }

    /// <summary>
    /// Create an unordered {@link IntervalsSource} allowing no overlaps between subsources
    /// 
    /// <p>Returns intervals in which both the subsources appear and do not overlap.
    /// </summary>
    public static IntervalsSource UnorderedNoOverlaps(IntervalsSource a, IntervalsSource b)
    {
        return Intervals.Or(Intervals.Ordered(a, b), Intervals.Ordered(b, a));
    }

    /// <summary>
    /// Create an {@link IntervalsSource} that always returns intervals from a specific field
    /// 
    /// <p>This is useful for comparing intervals across multiple fields, for example fields that have
    /// been analyzed differently, allowing you to search for stemmed terms near unstemmed terms, etc.
    /// </summary>
    public static IntervalsSource FixField(string field, IntervalsSource source)
    {
        return new FixedFieldIntervalsSource(field, source);
    }

    /// <summary>
    /// Create a non-overlapping IntervalsSource
    /// 
    /// <p>Returns intervals of the minuend that do not overlap with intervals from the subtrahend
    /// </summary>
    /// <param name = "minuend">the {@link IntervalsSource} to filter</param>
    /// <param name = "subtrahend">the {@link IntervalsSource} to filter by</param>
    public static IntervalsSource NonOverlapping(IntervalsSource minuend, IntervalsSource subtrahend)
    {
        return new NonOverlappingIntervalsSource(minuend, subtrahend);
    }

    /// <summary>
    /// Returns intervals from a source that overlap with intervals from another source
    /// </summary>
    /// <param name = "source">the source to filter</param>
    /// <param name = "reference">the source to filter by</param>
    public static IntervalsSource Overlapping(IntervalsSource source, IntervalsSource reference)
    {
        return OverlappingIntervalsSource.Build(source, reference);
    }

    /// <summary>
    /// Create a not-within {@link IntervalsSource}
    /// 
    /// <p>Returns intervals of the minuend that do not appear within a set number of positions of
    /// intervals from the subtrahend query
    /// </summary>
    /// <param name = "minuend">the {@link IntervalsSource} to filter</param>
    /// <param name = "positions">the minimum distance that intervals from the minuend may occur from intervals
    ///     of the subtrahend</param>
    /// <param name = "subtrahend">the {@link IntervalsSource} to filter by</param>
    public static IntervalsSource NotWithin(IntervalsSource minuend, int positions, IntervalsSource subtrahend)
    {
        return new NonOverlappingIntervalsSource(minuend, Intervals.Extend(subtrahend, positions, positions));
    }

    /// <summary>
    /// Returns intervals of the source that appear within a set number of positions of intervals from
    /// the reference
    /// </summary>
    /// <param name = "source">the {@link IntervalsSource} to filter</param>
    /// <param name = "positions">the maximum distance that intervals of the source may occur from intervals of
    ///     the reference</param>
    /// <param name = "reference">the {@link IntervalsSource} to filter by</param>
    public static IntervalsSource Within(IntervalsSource source, int positions, IntervalsSource reference)
    {
        return ContainedBy(source, Intervals.Extend(reference, positions, positions));
    }

    /// <summary>
    /// Create a not-containing {@link IntervalsSource}
    /// 
    /// <p>Returns intervals from the minuend that do not contain intervals of the subtrahend
    /// </summary>
    /// <param name = "minuend">the {@link IntervalsSource} to filter</param>
    /// <param name = "subtrahend">the {@link IntervalsSource} to filter by</param>
    public static IntervalsSource NotContaining(IntervalsSource minuend, IntervalsSource subtrahend)
    {
        return NotContainingIntervalsSource.Build(minuend, subtrahend);
    }

    /// <summary>
    /// Create a containing {@link IntervalsSource}
    /// 
    /// <p>Returns intervals from the big source that contain one or more intervals from the small
    /// source
    /// </summary>
    /// <param name = "big">the {@link IntervalsSource} to filter</param>
    /// <param name = "small">the {@link IntervalsSource} to filter by</param>
    public static IntervalsSource Containing(IntervalsSource big, IntervalsSource small)
    {
        return ContainingIntervalsSource.Build(big, small);
    }

    /// <summary>
    /// Create a not-contained-by {@link IntervalsSource}
    /// 
    /// <p>Returns intervals from the small {@link IntervalsSource} that do not appear within intervals
    /// from the big {@link IntervalsSource}.
    /// </summary>
    /// <param name = "small">the {@link IntervalsSource} to filter</param>
    /// <param name = "big">the {@link IntervalsSource} to filter by</param>
    public static IntervalsSource NotContainedBy(IntervalsSource small, IntervalsSource big)
    {
        return NotContainedByIntervalsSource.Build(small, big);
    }

    /// <summary>
    /// Create a contained-by {@link IntervalsSource}
    /// 
    /// <p>Returns intervals from the small query that appear within intervals of the big query
    /// </summary>
    /// <param name = "small">the {@link IntervalsSource} to filter</param>
    /// <param name = "big">the {@link IntervalsSource} to filter by</param>
    public static IntervalsSource ContainedBy(IntervalsSource small, IntervalsSource big)
    {
        return ContainedByIntervalsSource.Build(small, big);
    }

    /// <summary>
    /// Return intervals that span combinations of intervals from {@code minShouldMatch} of the sources
    /// </summary>
    public static IntervalsSource AtLeast(int minShouldMatch, params IntervalsSource[] sources)
    {
        if (minShouldMatch == sources.Length)
        {
            return Unordered(sources);
        }

        if (minShouldMatch > sources.Length)
        {
            return new NoMatchIntervalsSource("Too few sources to match minimum of [" + minShouldMatch + "]: " + DummyArrays.ToString(sources));
        }

        return new MinimumShouldMatchIntervalsSource(sources, minShouldMatch);
    }

    /// <summary>
    /// Returns intervals from the source that appear before intervals from the reference
    /// </summary>
    public static IntervalsSource Before(IntervalsSource source, IntervalsSource reference)
    {
        return ContainedByIntervalsSource.Build(source, Intervals.Extend(new OffsetIntervalsSource(reference, true), int.MaxValue, 0));
    }

    /// <summary>
    /// Returns intervals from the source that appear after intervals from the reference
    /// </summary>
    public static IntervalsSource After(IntervalsSource source, IntervalsSource reference)
    {
        return ContainedByIntervalsSource.Build(source, Intervals.Extend(new OffsetIntervalsSource(reference, false), 0, int.MaxValue));
    }

    /// <summary>
    /// Returns a source that produces no intervals
    /// </summary>
    /// <param name = "reason">A reason string that will appear in the toString output of this source</param>
    public static IntervalsSource NoIntervals(string reason)
    {
        return new NoMatchIntervalsSource(reason);
    }

    /// <summary>
    /// Returns intervals that correspond to tokens from a {@link TokenStream} returned for {@code
    /// text} by applying the provided {@link Analyzer} as if {@code text} was the content of the given
    /// {@code field}. The intervals can be ordered or unordered and can have optional gaps inside.
    /// </summary>
    /// <param name = "text">The text to analyze.</param>
    /// <param name = "analyzer">The {@link Analyzer} to use to acquire a {@link TokenStream} which is then
    ///     converted into intervals.</param>
    /// <param name = "field">The field {@code text} should be parsed as.</param>
    /// <param name = "maxGaps">Maximum number of allowed gaps between sub-intervals resulting from tokens.</param>
    /// <param name = "ordered">Whether sub-intervals should enforce token ordering or not.</param>
    /// <returns>Returns an {@link IntervalsSource} that matches tokens acquired from analysis of {@code
    ///     text}. Possibly an empty interval source, never {@code null}.</returns>
    /// <exception cref = "IOException">If an I/O exception occurs.</exception>
    public static IntervalsSource AnalyzedText(string text, Analyzer analyzer, string field, int maxGaps, bool ordered)
    {
        TokenStream ts = analyzer.TokenStream(field, text);
        IntervalsSource result;
        try
        {
            result = AnalyzedText(ts, maxGaps, ordered);
        }
        catch (Exception t)
        {
            IOUtils.CloseWhileSuppressingExceptions(t, ts);
            throw;
        }

        ts.Dispose();
        return result;
    }

    /// <summary>
    /// Returns intervals that correspond to tokens from the provided {@link TokenStream}. This is a
    /// low-level counterpart to {@link #analyzedText(String, Analyzer, String, int, boolean)}. The
    /// intervals can be ordered or unordered and can have optional gaps inside.
    /// </summary>
    /// <param name = "tokenStream">The token stream to produce intervals for. The token stream may be fully or
    ///     partially consumed after returning from this method.</param>
    /// <param name = "maxGaps">Maximum number of allowed gaps between sub-intervals resulting from tokens.</param>
    /// <param name = "ordered">Whether sub-intervals should enforce token ordering or not.</param>
    /// <returns>Returns an {@link IntervalsSource} that matches tokens acquired from analysis of {@code
    ///     text}. Possibly an empty interval source, never {@code null}.</returns>
    /// <exception cref = "IOException">If an I/O exception occurs.</exception>
    public static IntervalsSource AnalyzedText(TokenStream tokenStream, int maxGaps, bool ordered)
    {
        CachingTokenFilter stream = tokenStream is CachingTokenFilter ? (CachingTokenFilter)(tokenStream) : new CachingTokenFilter(tokenStream);
        return IntervalBuilder.AnalyzeText(stream, maxGaps, ordered);
    }
}