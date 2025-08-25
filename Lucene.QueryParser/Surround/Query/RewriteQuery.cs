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
internal abstract class RewriteQuery<SQ> : Lucene.Search.Query
{
    protected readonly SQ srndQuery;
    protected readonly string fieldName;
    protected readonly BasicQueryFactory qf;
    internal RewriteQuery(SQ srndQuery, string fieldName, BasicQueryFactory qf)
    {
        this.srndQuery = Objects.RequireNonNull(srndQuery);
        this.fieldName = Objects.RequireNonNull(fieldName);
        this.qf = Objects.RequireNonNull(qf);
    }

    public abstract override Lucene.Search.Query Rewrite(IndexSearcher indexSearcher);
    public override string ToString(string field)
    {
        return GetType().GetName() + (field.IsEmpty() ? "" : "(unused: " + field + ")") + "(" + fieldName + ", " + srndQuery.ToString() + ", " + qf.ToString() + ")";
    }

    public override int GetHashCode()
    {
        return ClassHash() ^ fieldName.GetHashCode() ^ qf.GetHashCode() ^ srndQuery.GetHashCode();
    }

    public override bool Equals(object other)
    {
        return SameClassAs(other) && EqualsTo(GetType().Cast<RewriteQuery<SQ>>(other));
    }

    private bool EqualsTo(RewriteQuery<SQ> other)
    {
        return fieldName.Equals(other.fieldName) && qf.Equals(other.qf) && srndQuery.Equals(other.srndQuery);
    }
}