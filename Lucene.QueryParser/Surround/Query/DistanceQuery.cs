using Lucene.Index;
using Lucene.Queries.Spans;
using Lucene.Search;

namespace Lucene.QueryParsers.Surround.Query;

/// <summary>
/// Factory for NEAR queries
/// </summary>
public class DistanceQuery : ComposedQuery, IDistanceSubQuery
{
    public DistanceQuery(IList<SrndQuery> queries, bool infix, int opDistance, string opName, bool ordered) : base(queries, infix, opName)
    {
        this.opDistance = opDistance;
        /* the distance indicated in the operator */
        this.ordered = ordered;
    }

    private int opDistance;
    public virtual int OpDistance => opDistance;

    private bool ordered;
    public virtual bool SubQueriesOrdered => ordered;

    public virtual string DistanceSubQueryNotAllowed
    {
        get
        {
            IEnumerator<object> sqi = GetSubQueriesIterator();
            while (sqi.MoveNext())
            {
                object leq = sqi.Current;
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
                    return "Operator " + OperatorName + " does not allow subquery " + leq.ToString();
                }
            }

            return null; /* subqueries acceptable */
        }
    }

    public virtual void AddSpanQueries(SpanNearClauseFactory sncf)
    {
        Lucene.Search.Query snq = GetSpanNearQuery(sncf.IndexReader, sncf.FieldName, sncf.BasicQueryFactory);
        sncf.AddSpanQuery(snq);
    }

    public virtual Lucene.Search.Query GetSpanNearQuery(IndexReader reader, string fieldName, BasicQueryFactory qf)
    {
        SpanQuery[] spanClauses = new SpanQuery[NrSubQueries];
        IEnumerator<object> sqi = GetSubQueriesIterator();
        int qi = 0;
        while (sqi.MoveNext())
        {
            SpanNearClauseFactory sncf = new SpanNearClauseFactory(reader, fieldName, qf);
            ((IDistanceSubQuery)sqi.Current).AddSpanQueries(sncf);
            if (sncf.Count == 0)
            {
                /* distance operator requires all sub queries */
                while (sqi.MoveNext())
                {
                    /* produce evt. error messages but ignore results */
                    ((IDistanceSubQuery)sqi.Current).AddSpanQueries(sncf);
                    sncf.Clear();
                }

                return MatchNoDocsQuery.Instance;
            }

            spanClauses[qi] = sncf.MakeSpanClause();
            qi++;
        }

        return new SpanNearQuery(spanClauses, OpDistance - 1, SubQueriesOrdered);
    }

    public override Lucene.Search.Query MakeLuceneQueryFieldNoBoost(string fieldName, BasicQueryFactory qf)
    {
        return new DistanceRewriteQuery(this, fieldName, qf);
    }
}
