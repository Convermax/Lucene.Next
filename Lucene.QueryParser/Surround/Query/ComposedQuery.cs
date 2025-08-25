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
public abstract class ComposedQuery : SrndQuery
{
    public ComposedQuery(IList<SrndQuery> qs, bool operatorInfix, string opName)
    {
        Recompose(qs);
        this.operatorInfix = operatorInfix;
        this.opName = opName;
    }

    protected virtual void Recompose(IList<SrndQuery> queries)
    {
        if (queries.Count < 2)
            throw new InvalidOperationException("Too few subqueries");
        this.queries = queries;
    }

    protected string opName;
    public virtual string GetOperatorName()
    {
        return opName;
    }

    protected IList<SrndQuery> queries;
    public virtual IEnumerator<SrndQuery> GetSubQueriesIterator()
    {
        return queries.GetEnumerator();
    }

    public virtual int GetNrSubQueries()
    {
        return queries.Count;
    }

    public virtual SrndQuery GetSubQuery(int qn)
    {
        return queries[qn];
    }

    private bool operatorInfix;
    public virtual bool IsOperatorInfix()
    {
        return operatorInfix;
    }

    public virtual IList<Lucene.Search.Query> MakeLuceneSubQueriesField(string fn, BasicQueryFactory qf)
    {
        IList<Lucene.Search.Query> luceneSubQueries = new List<Lucene.Search.Query>();
        IEnumerator<SrndQuery> sqi = GetSubQueriesIterator();
        while (sqi.MoveNext())
        {
            luceneSubQueries.Add((sqi.Current).MakeLuceneQueryField(fn, qf));
        }

        return luceneSubQueries;
    }

    public override string ToString()
    {
        StringBuilder r = new StringBuilder();
        if (IsOperatorInfix())
        {
            InfixToString(r);
        }
        else
        {
            PrefixToString(r);
        }

        WeightToString(r);
        return r.ToString();
    }

    /* Override for different spacing */
    protected virtual string GetPrefixSeparator()
    {
        return ", ";
    }

    protected virtual string GetBracketOpen()
    {
        return "(";
    }

    protected virtual string GetBracketClose()
    {
        return ")";
    }

    protected virtual void InfixToString(StringBuilder r)
    {
        /* Brackets are possibly redundant in the result. */
        IEnumerator<SrndQuery> sqi = GetSubQueriesIterator();
        r.Append(GetBracketOpen());
        if (sqi.MoveNext())
        {
            r.Append(sqi.Current.ToString());
            while (sqi.MoveNext())
            {
                r.Append(" ");
                r.Append(GetOperatorName());
                /* infix operator */
                r.Append(" ");
                r.Append(sqi.Current.ToString());
            }
        }

        r.Append(GetBracketClose());
    }

    protected virtual void PrefixToString(StringBuilder r)
    {
        IEnumerator<SrndQuery> sqi = GetSubQueriesIterator();
        r.Append(GetOperatorName());
        /* prefix operator */
        r.Append(GetBracketOpen());
        if (sqi.MoveNext())
        {
            r.Append(sqi.Current.ToString());
            while (sqi.MoveNext())
            {
                r.Append(GetPrefixSeparator());
                r.Append(sqi.Current.ToString());
            }
        }

        r.Append(GetBracketClose());
    }

    public override bool IsFieldsSubQueryAcceptable()
    {
        /* at least one subquery should be acceptable */
        IEnumerator<SrndQuery> sqi = GetSubQueriesIterator();
        while (sqi.MoveNext())
        {
            if ((sqi.Current).IsFieldsSubQueryAcceptable())
            {
                return true;
            }
        }

        return false;
    }
}