using Lucene.Search;

namespace Lucene.QueryParsers.Surround.Query;

internal class SrndBooleanQuery
{
    public static void AddQueriesToBoolean(BooleanQuery.Builder bq, IList<Lucene.Search.Query> queries, BooleanClause.Occur occur)
    {
        for (int i = 0; i < queries.Count; i++)
        {
            bq.Add(queries[i], occur);
        }
    }

    public static Lucene.Search.Query MakeBooleanQuery(IList<Lucene.Search.Query> queries, BooleanClause.Occur occur)
    {
        if (queries.Count <= 1)
        {
            throw new InvalidOperationException("Too few subqueries: " + queries.Count);
        }

        BooleanQuery.Builder bq = new BooleanQuery.Builder();
        AddQueriesToBoolean(bq, queries.SubList(0, queries.Count), occur);
        return bq.Build();
    }
}
