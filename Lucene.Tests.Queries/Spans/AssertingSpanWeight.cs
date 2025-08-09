using Lucene.Index;
using Lucene.Search;
using static Lucene.Search.Similarities.Similarity;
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
public class AssertingSpanWeight : SpanWeight
{
    internal readonly SpanWeight @in;
    /// <summary>
    /// Create an AssertingSpanWeight
    /// </summary>
    /// <param name = "in">the SpanWeight to wrap</param>
    /// <exception cref = "IOException">on error</exception>
    public AssertingSpanWeight(IndexSearcher searcher, SpanWeight @in) : base((SpanQuery)(@in.GetQuery()), searcher, null, 1F)
    {
        this.@in = @in;
    }

    public override void ExtractTermStates(IDictionary<Term, TermStates> contexts)
    {
        @in.ExtractTermStates(contexts);
    }

    public override Spans GetSpans(LeafReaderContext context, Postings requiredPostings)
    {
        Spans spans = @in.GetSpans(context, requiredPostings);
        if (spans == null)
            return null;
        return new AssertingSpans(spans);
    }

    public override Lucene.Search.Similarities.Similarity.SimScorer GetSimScorer()
    {
        return @in.GetSimScorer();
    }

    public override ScorerSupplier ScorerSupplier(LeafReaderContext context)
    {
        return @in.ScorerSupplier(context);
    }

    public override bool IsCacheable(LeafReaderContext ctx)
    {
        return @in.IsCacheable(ctx);
    }

    public override Explanation Explain(LeafReaderContext context, int doc)
    {
        return @in.Explain(context, doc);
    }
}