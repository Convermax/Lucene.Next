using Lucene.Search;

namespace Lucene.QueryParsers.Surround.Query;

/// <summary>
/// Factory for prohibited clauses
/// </summary>
public class NotQuery : ComposedQuery
{
    public NotQuery(IList<SrndQuery> queries, string opName) : base(queries, true, opName)
    {
    }

    public override Lucene.Search.Query MakeLuceneQueryFieldNoBoost(string fieldName, BasicQueryFactory qf)
    {
        IList<Lucene.Search.Query> luceneSubQueries = MakeLuceneSubQueriesField(fieldName, qf);
        BooleanQuery.Builder bq = new BooleanQuery.Builder();
        bq.Add(luceneSubQueries[0], BooleanClause.Occur.MUST);
        SrndBooleanQuery.AddQueriesToBoolean(bq, luceneSubQueries.SubList(1, luceneSubQueries.Count), BooleanClause.Occur.MUST_NOT);
        return bq.Build();
    }
}
