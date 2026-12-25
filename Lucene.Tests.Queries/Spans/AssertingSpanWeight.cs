using Lucene.Search.Similarities;
using Lucene.Index;
using Lucene.Search;

namespace Lucene.Queries.Spans;

public class AssertingSpanWeight : SpanWeight
{
    internal readonly SpanWeight @in;
    /// <summary>
    /// Create an AssertingSpanWeight
    /// </summary>
    /// <param name = "in">the SpanWeight to wrap</param>
    /// <exception cref = "IOException">on error</exception>
    public AssertingSpanWeight(IndexSearcher searcher, SpanWeight @in) : base((SpanQuery)@in.Query, searcher, null, 1F)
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

    public override Similarity.SimScorer SimScorer => @in.SimScorer;

    public override ScorerSupplier GetScorerSupplier(LeafReaderContext context)
    {
        return @in.GetScorerSupplier(context);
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
