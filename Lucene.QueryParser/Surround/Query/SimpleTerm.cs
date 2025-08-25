using Lucene.Index;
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
public abstract class SimpleTerm : SrndQuery, DistanceSubQuery
{
    public SimpleTerm(bool q)
    {
        quoted = q;
    }

    private bool quoted;
    internal virtual bool IsQuoted()
    {
        return quoted;
    }

    public virtual string GetQuote()
    {
        return "\"";
    }

    public virtual string GetFieldOperator()
    {
        return "/";
    }

    public abstract string ToStringUnquoted();
    protected virtual void SuffixToString(StringBuilder r)
    {
    }

    public override string ToString()
    {
        StringBuilder r = new StringBuilder();
        if (IsQuoted())
        {
            r.Append(GetQuote());
        }

        r.Append(ToStringUnquoted());
        if (IsQuoted())
        {
            r.Append(GetQuote());
        }

        SuffixToString(r);
        WeightToString(r);
        return r.ToString();
    }

    public abstract void VisitMatchingTerms(IndexReader reader, string fieldName, MatchingTermVisitor mtv);
    /// <summary>
    /// Callback to visit each matching term during "rewrite" in {@link #visitMatchingTerm(Term)}
    /// </summary>
    public interface MatchingTermVisitor
    {
        void VisitMatchingTerm(Term t);
    }

    public virtual string DistanceSubQueryNotAllowed()
    {
        return null;
    }

    public virtual void AddSpanQueries(SpanNearClauseFactory sncf)
    {
        VisitMatchingTerms(sncf.GetIndexReader(), sncf.GetFieldName(), new AnonymousMatchingTermVisitor(this, sncf));
    }

    private sealed class AnonymousMatchingTermVisitor : MatchingTermVisitor
    {
        private SimpleTerm pclass;
        private SpanNearClauseFactory sncf;

        public AnonymousMatchingTermVisitor(SimpleTerm pclass, SpanNearClauseFactory sncf)
        {
            this.pclass = pclass;
            this.sncf = sncf;
        }

        public void VisitMatchingTerm(Term term)
        {
            sncf.AddTermWeighted(term, this.pclass.GetWeight());
        }
    }

    public override Lucene.Search.Query MakeLuceneQueryFieldNoBoost(string fieldName, BasicQueryFactory qf)
    {
        return new SimpleTermRewriteQuery(this, fieldName, qf);
    }
}