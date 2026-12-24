using Lucene.Search;

namespace Lucene.QueryParsers.Surround.Query;

internal class DistanceRewriteQuery : RewriteQuery<DistanceQuery>
{
    internal DistanceRewriteQuery(DistanceQuery srndQuery, string fieldName, BasicQueryFactory qf) : base(srndQuery, fieldName, qf)
    {
    }

    public override Lucene.Search.Query Rewrite(IndexSearcher indexSearcher)
    {
        return srndQuery.GetSpanNearQuery(indexSearcher.GetIndexReader(), fieldName, qf);
    }

    public override void Visit(QueryVisitor visitor)
    {
        // TODO implement this
        visitor.VisitLeaf(this);
    }
}
