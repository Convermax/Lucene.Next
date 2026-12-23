using Lucene.Index;
using Lucene.Queries.Spans;
using Lucene.Search;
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

namespace Lucene.Queryparser.Surround.Query;
public class DistanceQuery : ComposedQuery, DistanceSubQuery
{
    public DistanceQuery(IList<SrndQuery> queries, bool infix, int opDistance, string opName, bool ordered) : base(queries, infix, opName)
    {
        this.opDistance = opDistance;
        /* the distance indicated in the operator */
        this.ordered = ordered;
    }

    private int opDistance;
    public virtual int GetOpDistance()
    {
        return opDistance;
    }

    private bool ordered;
    public virtual bool SubQueriesOrdered()
    {
        return ordered;
    }

    public virtual string DistanceSubQueryNotAllowed()
    {
        IEnumerator<object> sqi = GetSubQueriesIterator();
        while (sqi.MoveNext())
        {
            object leq = sqi.Current;
            if (leq is DistanceSubQuery dsq)
            {
                string m = dsq.DistanceSubQueryNotAllowed();
                if (m != null)
                {
                    return m;
                }
            }
            else
            {
                return "Operator " + GetOperatorName() + " does not allow subquery " + leq.ToString();
            }
        }

        return null; /* subqueries acceptable */
    }

    public virtual void AddSpanQueries(SpanNearClauseFactory sncf)
    {
        Lucene.Search.Query snq = GetSpanNearQuery(sncf.GetIndexReader(), sncf.GetFieldName(), sncf.GetBasicQueryFactory());
        sncf.AddSpanQuery(snq);
    }

    public virtual Lucene.Search.Query GetSpanNearQuery(IndexReader reader, string fieldName, BasicQueryFactory qf)
    {
        SpanQuery[] spanClauses = new SpanQuery[GetNrSubQueries()];
        IEnumerator<object> sqi = GetSubQueriesIterator();
        int qi = 0;
        while (sqi.MoveNext())
        {
            SpanNearClauseFactory sncf = new SpanNearClauseFactory(reader, fieldName, qf);
            ((DistanceSubQuery)(sqi.Current)).AddSpanQueries(sncf);
            if (sncf.Size() == 0)
            {
                /* distance operator requires all sub queries */
                while (sqi.MoveNext())
                {
                    /* produce evt. error messages but ignore results */
                    ((DistanceSubQuery)(sqi.Current)).AddSpanQueries(sncf);
                    sncf.Clear();
                }

                return MatchNoDocsQuery.INSTANCE;
            }

            spanClauses[qi] = sncf.MakeSpanClause();
            qi++;
        }

        return new SpanNearQuery(spanClauses, GetOpDistance() - 1, SubQueriesOrdered());
    }

    public override Lucene.Search.Query MakeLuceneQueryFieldNoBoost(string fieldName, BasicQueryFactory qf)
    {
        return new DistanceRewriteQuery(this, fieldName, qf);
    }
}
