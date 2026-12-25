using System.Text;
using Lucene.Index;

namespace Lucene.QueryParsers.Surround.Query;

/// <summary>
/// Base class for queries that expand to sets of simple terms.
/// </summary>
public abstract class SimpleTerm : SrndQuery, IDistanceSubQuery
{
    public SimpleTerm(bool q)
    {
        quoted = q;
    }

    private bool quoted;
    internal virtual bool IsQuoted => quoted;

    public virtual string Quote => "\"";

    public virtual string FieldOperator => "/";

    public abstract string ToStringUnquoted();
    protected virtual void SuffixToString(StringBuilder r)
    {
    }

    public override string ToString()
    {
        StringBuilder r = new StringBuilder();
        if (IsQuoted)
        {
            r.Append(Quote);
        }

        r.Append(ToStringUnquoted());
        if (IsQuoted)
        {
            r.Append(Quote);
        }

        SuffixToString(r);
        WeightToString(r);
        return r.ToString();
    }

    public abstract void VisitMatchingTerms(IndexReader reader, string fieldName, IMatchingTermVisitor mtv);
    /// <summary>
    /// Callback to visit each matching term during "rewrite" in <c>VisitMatchingTerm(Term)</c>
    /// </summary>
    public interface IMatchingTermVisitor
    {
        void VisitMatchingTerm(Term t);
    }

    public virtual string DistanceSubQueryNotAllowed => null;

    public virtual void AddSpanQueries(SpanNearClauseFactory sncf)
    {
        VisitMatchingTerms(sncf.IndexReader, sncf.FieldName, new AnonymousMatchingTermVisitor(this, sncf));
    }

    private sealed class AnonymousMatchingTermVisitor : IMatchingTermVisitor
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
            sncf.AddTermWeighted(term, this.pclass.Weight);
        }
    }

    public override Lucene.Search.Query MakeLuceneQueryFieldNoBoost(string fieldName, BasicQueryFactory qf)
    {
        return new SimpleTermRewriteQuery(this, fieldName, qf);
    }
}
