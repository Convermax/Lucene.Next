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
public class OrQuery : ComposedQuery, DistanceSubQuery
{
    public OrQuery(IList<SrndQuery> queries, bool infix, string opName) : base(queries, infix, opName)
    {
    }

    public override Query MakeLuceneQueryFieldNoBoost(string fieldName, BasicQueryFactory qf)
    {
        return SrndBooleanQuery.MakeBooleanQuery(MakeLuceneSubQueriesField(fieldName, qf), BooleanClause.Occur.SHOULD);
    }

    public virtual string DistanceSubQueryNotAllowed()
    {
        IEnumerator<SrndQuery> sqi = GetSubQueriesIterator();
        while (sqi.HasNext())
        {
            SrndQuery leq = sqi.Next();
            if (leq is DistanceSubQuery)
            {
                string m = ((DistanceSubQuery)(leq)).DistanceSubQueryNotAllowed();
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

    public virtual void AddSpanQueries(SpanNearClauseFactory sncf)
    {
        IEnumerator<SrndQuery> sqi = GetSubQueriesIterator();
        while (sqi.HasNext())
        {
            SrndQuery s = sqi.Next();
            ((DistanceSubQuery)(s)).AddSpanQueries(sncf);
        }
    }
}