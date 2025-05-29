using Org.Apache.Lucene.Index;
using Org.Apache.Lucene.Util;
using Org.Apache.Lucene.Util.Automaton;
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

namespace Org.Apache.Lucene.Search;
public class FuzzyQuery : MultiTermQuery
{
    public static readonly int defaultMaxEdits = LevenshteinAutomata.MAXIMUM_SUPPORTED_DISTANCE;
    public static readonly int defaultPrefixLength = 0;
    public static readonly int defaultMaxExpansions = 50;
    public static readonly bool defaultTranspositions = true;
    /// <summary>
    /// Creates a default top-terms blended frequency scoring rewrite with the given max expansions
    /// </summary>
    public static Org.Apache.Lucene.Search.MultiTermQuery.RewriteMethod DefaultRewriteMethod(int maxExpansions)
    {
        return new MultiTermQuery.TopTermsBlendedFreqScoringRewrite(maxExpansions);
    }

    private readonly int maxEdits;
    private readonly int maxExpansions;
    private readonly bool transpositions;
    private readonly int prefixLength;
    private readonly Term term;
    /// <summary>
    /// Create a new FuzzyQuery that will match terms with an edit distance of at most <code>maxEdits
    /// </code> to <code>term</code>. If a <code>prefixLength</code> &gt; 0 is specified, a common
    /// prefix of that length is also required.
    /// </summary>
    /// <param name = "term">the term to search for</param>
    /// <param name = "maxEdits">must be {@code >= 0} and {@code <  =  } { @ link  ///LevenshteinAutomata # MAXIMUM_SUPPORTED_DISTANCE } . </param>
    /// <param name = "prefixLength">length of common (non-fuzzy) prefix</param>
    /// <param name = "maxExpansions">the maximum number of terms to match. If this number is greater than
    ///     {@link IndexSearcher#getMaxClauseCount} when the query is rewritten, then the
    ///     maxClauseCount will be used instead.</param>
    /// <param name = "transpositions">true if transpositions should be treated as a primitive edit operation.
    ///     If this is false, comparisons will implement the classic Levenshtein algorithm.</param>
    /// <param name = "rewriteMethod">the rewrite method to use to build the final query</param>
    public FuzzyQuery(Term term, int maxEdits, int prefixLength, int maxExpansions, bool transpositions, Org.Apache.Lucene.Search.MultiTermQuery.RewriteMethod rewriteMethod) : base(term.Field(), rewriteMethod)
    {
        if (maxEdits < 0 || maxEdits > LevenshteinAutomata.MAXIMUM_SUPPORTED_DISTANCE)
        {
            throw new ArgumentException("maxEdits must be between 0 and " + LevenshteinAutomata.MAXIMUM_SUPPORTED_DISTANCE);
        }

        if (prefixLength < 0)
        {
            throw new ArgumentException("prefixLength cannot be negative.");
        }

        if (maxExpansions <= 0)
        {
            throw new ArgumentException("maxExpansions must be positive.");
        }

        this.term = term;
        this.maxEdits = maxEdits;
        this.prefixLength = prefixLength;
        this.transpositions = transpositions;
        this.maxExpansions = maxExpansions;
    }

    /// <summary>
    /// Calls {@link #FuzzyQuery(Term, int, int, int, boolean,
    /// org.apache.lucene.search.MultiTermQuery.RewriteMethod)} FuzzyQuery(term, maxEdits,
    /// prefixLength, maxExpansions, defaultRewriteMethod(maxExpansions))
    /// </summary>
    public FuzzyQuery(Term term, int maxEdits, int prefixLength, int maxExpansions, bool transpositions) : this(term, maxEdits, prefixLength, maxExpansions, transpositions, DefaultRewriteMethod(maxExpansions))
    {
    }

    /// <summary>
    /// Calls {@link #FuzzyQuery(Term, int, int, int, boolean) FuzzyQuery(term, maxEdits, prefixLength,
    /// defaultMaxExpansions, defaultTranspositions)}.
    /// </summary>
    public FuzzyQuery(Term term, int maxEdits, int prefixLength) : this(term, maxEdits, prefixLength, defaultMaxExpansions, defaultTranspositions)
    {
    }

    /// <summary>
    /// Calls {@link #FuzzyQuery(Term, int, int) FuzzyQuery(term, maxEdits, defaultPrefixLength)}.
    /// </summary>
    public FuzzyQuery(Term term, int maxEdits) : this(term, maxEdits, defaultPrefixLength)
    {
    }

    /// <summary>
    /// Calls {@link #FuzzyQuery(Term, int) FuzzyQuery(term, defaultMaxEdits)}.
    /// </summary>
    public FuzzyQuery(Term term) : this(term, defaultMaxEdits)
    {
    }

    /// <summary>
    /// </summary>
    /// <returns>the maximum number of edit distances allowed for this query to match.</returns>
    public virtual int GetMaxEdits()
    {
        return maxEdits;
    }

    /// <summary>
    /// Returns the non-fuzzy prefix length. This is the number of characters at the start of a term
    /// that must be identical (not fuzzy) to the query term if the query is to match that term.
    /// </summary>
    public virtual int GetPrefixLength()
    {
        return prefixLength;
    }

    /// <summary>
    /// Returns true if transpositions should be treated as a primitive edit operation. If this is
    /// false, comparisons will implement the classic Levenshtein algorithm.
    /// </summary>
    public virtual bool GetTranspositions()
    {
        return transpositions;
    }

    /// <summary>
    /// Returns the compiled automata used to match terms
    /// </summary>
    public virtual CompiledAutomaton GetAutomata()
    {
        return GetFuzzyAutomaton(term.Text(), maxEdits, prefixLength, transpositions);
    }

    /// <summary>
    /// Returns the {@link CompiledAutomaton} internally used by {@link FuzzyQuery} to match terms.
    /// This is a very low-level method and may no longer exist in case the implementation of
    /// fuzzy-matching changes in the future.
    /// </summary>
    /// <param name = "term">the term to search for</param>
    /// <param name = "maxEdits">must be {@code >= 0} and {@code <  =  } { @ link  ///LevenshteinAutomata # MAXIMUM_SUPPORTED_DISTANCE } . </param>
    /// <param name = "prefixLength">length of common (non-fuzzy) prefix</param>
    /// <param name = "transpositions">true if transpositions should be treated as a primitive edit operation.
    ///     If this is false, comparisons will implement the classic Levenshtein algorithm.</param>
    /// <returns>A {@link CompiledAutomaton} that matches terms that satisfy input parameters.</returns>
    /// <remarks>@lucene.internal</remarks>
    public static CompiledAutomaton GetFuzzyAutomaton(string term, int maxEdits, int prefixLength, bool transpositions)
    {
        FuzzyAutomatonBuilder builder = new FuzzyAutomatonBuilder(term, maxEdits, prefixLength, transpositions);
        return builder.BuildMaxEditAutomaton();
    }

    public override void Visit(QueryVisitor visitor)
    {
        if (visitor.AcceptField(field))
        {
            visitor.ConsumeTermsMatching(this, term.Field(), (() => GetAutomata().runAutomaton));
        }
    }

    protected override Org.Apache.Lucene.Index.TermsEnum GetTermsEnum(Terms terms, AttributeSource atts)
    {
        if (maxEdits == 0)
        {
            // can only match if it's exact
            return new SingleTermsEnum(terms.GetEnumerator(), term.Bytes());
        }

        return new FuzzyTermsEnum(terms, atts, GetTerm(), maxEdits, prefixLength, transpositions);
    }

    /// <summary>
    /// Returns the pattern term.
    /// </summary>
    public virtual Term GetTerm()
    {
        return term;
    }

    public override string ToString(string field)
    {
        StringBuilder buffer = new StringBuilder();
        if (!term.Field().Equals(field))
        {
            buffer.Append(term.Field());
            buffer.Append(":");
        }

        buffer.Append(term.Text());
        buffer.Append('~');
        buffer.Append(maxEdits);
        return buffer.ToString();
    }

    public override int GetHashCode()
    {
        int prime = 31;
        int result = base.GetHashCode();
        result = prime * result + maxEdits;
        result = prime * result + prefixLength;
        result = prime * result + maxExpansions;
        result = prime * result + (transpositions ? 0 : 1);
        result = prime * result + ((term == null) ? 0 : term.GetHashCode());
        return result;
    }

    public override bool Equals(object obj)
    {
        if (this == obj)
            return true;
        if (!base.Equals(obj))
            return false;
        if (GetType() != obj.GetType())
            return false;
        FuzzyQuery other = (FuzzyQuery)(obj);
        return maxEdits == other.maxEdits && prefixLength == other.prefixLength && maxExpansions == other.maxExpansions && transpositions == other.transpositions && Objects.Equals(term, other.term);
    }

    /// <summary>
    /// Helper function to convert from "minimumSimilarity" fractions to raw edit distances.
    /// </summary>
    /// <param name = "minimumSimilarity">scaled similarity</param>
    /// <param name = "termLen">length (in unicode codepoints) of the term.</param>
    /// <returns>equivalent number of maxEdits</returns>
    public static int FloatToEdits(float minimumSimilarity, int termLen)
    {
        if (minimumSimilarity >= 1F)
        {
            return (int)(Math.Min(minimumSimilarity, LevenshteinAutomata.MAXIMUM_SUPPORTED_DISTANCE));
        }
        else if (minimumSimilarity == 0.0F)
        {
            // 0 means exact, not infinite # of edits!
            return 0;
        }
        else
        {
            return Math.Min((int)(((1D - minimumSimilarity) * termLen)), LevenshteinAutomata.MAXIMUM_SUPPORTED_DISTANCE);
        }
    }
}