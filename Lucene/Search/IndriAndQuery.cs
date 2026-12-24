namespace Lucene.Search;

/// <summary>
/// A Query that matches documents matching combinations of subqueries.
/// </summary>
public class IndriAndQuery : IndriQuery
{
    public IndriAndQuery(IList<BooleanClause> clauses) : base(clauses)
    {
    }

    public override Weight CreateWeight(IndexSearcher searcher, ScoreMode scoreMode, float boost)
    {
        IndriAndQuery query = this;
        return new IndriAndWeight(query, searcher, ScoreMode.TOP_SCORES, boost);
    }
}
