using Lucene.Search;

namespace Lucene.QueryParsers.Surround.Query;

public class AndQuery : ComposedQuery
{
    public AndQuery(IList<SrndQuery> queries, bool inf, string opName) : base(queries, inf, opName)
    {
    }

    public override Lucene.Search.Query MakeLuceneQueryFieldNoBoost(string fieldName, BasicQueryFactory qf)
    {
        return SrndBooleanQuery.MakeBooleanQuery(MakeLuceneSubQueriesField(fieldName, qf), BooleanClause.Occur.MUST);
    }
}
