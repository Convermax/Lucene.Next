using Lucene.Search;

namespace Lucene.QueryParsers.Surround.Query;

/// <summary>
/// Factory for disjunctions
/// </summary>
public class OrQuery : ComposedQuery, IDistanceSubQuery
{
    public OrQuery(IList<SrndQuery> queries, bool infix, string opName) : base(queries, infix, opName)
    {
    }

    public override Lucene.Search.Query MakeLuceneQueryFieldNoBoost(string fieldName, BasicQueryFactory qf)
    {
        return SrndBooleanQuery.MakeBooleanQuery(MakeLuceneSubQueriesField(fieldName, qf), Occur.Should);
    }

    public virtual string DistanceSubQueryNotAllowed
    {
        get
        {
            IEnumerator<SrndQuery> sqi = GetSubQueriesIterator();
            while (sqi.MoveNext())
            {
                SrndQuery leq = sqi.Current;
                if (leq is IDistanceSubQuery dsq)
                {
                    string m = dsq.DistanceSubQueryNotAllowed;
                    if (m != null)
                    {
                        return m;
                    }
                }
                else
                {
                    return "subquery not allowed: " + leq.ToString();
                }
            }

            return null;
        }
    }

    public virtual void AddSpanQueries(SpanNearClauseFactory sncf)
    {
        IEnumerator<SrndQuery> sqi = GetSubQueriesIterator();
        while (sqi.MoveNext())
        {
            SrndQuery s = sqi.Current;
            ((IDistanceSubQuery)s).AddSpanQueries(sncf);
        }
    }
}
