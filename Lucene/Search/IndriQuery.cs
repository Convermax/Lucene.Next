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

namespace Lucene.Search;
public abstract class IndriQuery : Query, IEnumerable<BooleanClause>
{
    private IList<BooleanClause> clauses;
    public IndriQuery(IList<BooleanClause> clauses)
    {
        this.clauses = clauses;
    }

    public abstract override Weight CreateWeight(IndexSearcher searcher, ScoreMode scoreMode, float boost);
    public override string ToString(string field)
    {
        StringBuilder buffer = new StringBuilder();
        int i = 0;
        foreach (BooleanClause c in this)
        {
            buffer.Append(c.occur.ToString());
            Query subQuery = c.query;
            if (subQuery is BooleanQuery)
            {
                // wrap sub-bools in parens
                buffer.Append("(");
                buffer.Append(subQuery.ToString(field));
                buffer.Append(")");
            }
            else
            {
                buffer.Append(subQuery.ToString(field));
            }

            if (i != clauses.Count - 1)
            {
                buffer.Append(" ");
            }

            i += 1;
        }

        return buffer.ToString();
    }

    public override bool Equals(Query o)
    {
        return SameClassAs(o) && EqualsTo((IndriQuery)(o));
    }

    public override void Visit(QueryVisitor visitor)
    {
        visitor.VisitLeaf(this);
    }

    private bool EqualsTo(IndriQuery other)
    {
        return Objects.Equals(clauses, other.clauses);
    }

    public override int GetHashCode()
    {
        int hashCode = Objects.Hash(clauses.Select(v=>v.GetHashCode()));
        if (hashCode == 0)
        {
            hashCode = 1;
        }

        return hashCode;
    }

    public virtual IEnumerator<BooleanClause> GetEnumerator()
    {
        return clauses.GetEnumerator();
    }

    public virtual IList<BooleanClause> GetClauses()
    {
        return this.clauses;
    }

    System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator()
    {
        return GetEnumerator();
    }
}