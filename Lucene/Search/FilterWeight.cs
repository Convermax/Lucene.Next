using Lucene.Index;

namespace Lucene.Search;

/// <summary>
/// A <c>FilterWeight</c> contains another <c>Weight</c> and implements all abstract methods by
/// calling the contained weight's method.
/// </summary>
/// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
public abstract class FilterWeight : Weight
{
    protected readonly Weight @in;
    /// <summary>
    /// Default constructor.
    /// </summary>
    protected FilterWeight(Weight weight) : this(weight.GetQuery(), weight)
    {
    }

    /// <summary>
    /// Alternative constructor. Use this variant only if the <c>weight</c> was not obtained via
    /// the <see cref="Query.CreateWeight(IndexSearcher, ScoreMode, float)"/> method of the <c>query</c> object.
    /// </summary>
    protected FilterWeight(Query query, Weight weight) : base(query)
    {
        this.@in = weight;
    }

    public override bool IsCacheable(LeafReaderContext ctx)
    {
        return @in.IsCacheable(ctx);
    }

    public override Explanation Explain(LeafReaderContext context, int doc)
    {
        return @in.Explain(context, doc);
    }

    public override IMatches Matches(LeafReaderContext context, int doc)
    {
        return @in.Matches(context, doc);
    }

    public override ScorerSupplier ScorerSupplier(LeafReaderContext context)
    {
        return @in.ScorerSupplier(context);
    }

    public override int Count(LeafReaderContext context)
    {
        return @in.Count(context);
    }
}
