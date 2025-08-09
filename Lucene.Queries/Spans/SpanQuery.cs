using Lucene.Index;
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

namespace Lucene.Queries.Spans;
public abstract class SpanQuery : Query
{
    /// <summary>
    /// Returns the name of the field matched by this query.
    /// </summary>
    public abstract string GetField();
    public abstract override SpanWeight CreateWeight(IndexSearcher searcher, ScoreMode scoreMode, float boost);
    /// <summary>
    /// Build a map of terms to {@link TermStates}, for use in constructing SpanWeights
    /// </summary>
    /// <remarks>@lucene.internal</remarks>
    public static IDictionary<Term, TermStates> GetTermStates(params SpanWeight[] weights)
    {
        IDictionary<Term, TermStates> terms = new TreeMap<Term, TermStates>();
        foreach (SpanWeight w in weights)
        {
            w.ExtractTermStates(terms);
        }

        return terms;
    }

    /// <summary>
    /// Build a map of terms to {@link TermStates}, for use in constructing SpanWeights
    /// </summary>
    /// <remarks>@lucene.internal</remarks>
    public static IDictionary<Term, TermStates> GetTermStates(ICollection<SpanWeight> weights)
    {
        IDictionary<Term, TermStates> terms = new TreeMap<Term, TermStates>();
        foreach (SpanWeight w in weights)
        {
            w.ExtractTermStates(terms);
        }

        return terms;
    }
}