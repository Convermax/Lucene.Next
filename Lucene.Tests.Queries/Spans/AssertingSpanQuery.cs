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

namespace Lucene.Queries.Spans;
public class AssertingSpanQuery : SpanQuery
{
    private readonly SpanQuery @in;
    public AssertingSpanQuery(SpanQuery @in)
    {
        this.@in = @in;
    }

    public override string GetField()
    {
        return @in.GetField();
    }

    public override string ToString(string field)
    {
        return "AssertingSpanQuery(" + @in.ToString(field) + ")";
    }

    public override SpanWeight CreateWeight(IndexSearcher searcher, ScoreMode scoreMode, float boost)
    {
        SpanWeight weight = @in.CreateWeight(searcher, scoreMode, boost);
        return new AssertingSpanWeight(searcher, weight);
    }

    public override Query Rewrite(IndexSearcher indexSearcher)
    {
        Query q = @in.Rewrite(indexSearcher);
        if (q == @in)
        {
            return base.Rewrite(indexSearcher);
        }
        else if (q is SpanQuery)
        {
            return new AssertingSpanQuery((SpanQuery)(q));
        }
        else
        {
            return q;
        }
    }

    public override void Visit(QueryVisitor visitor)
    {
        @in.Visit(visitor);
    }

    public virtual Query Clone()
    {
        return new AssertingSpanQuery(@in);
    }

    public override bool Equals(object o)
    {
        return SameClassAs(o) && EqualsTo(GetType().Cast<AssertingSpanQuery>(o));
    }

    private bool EqualsTo(AssertingSpanQuery other)
    {
        return Objects.Equals(@in, other.@in);
    }

    public override int GetHashCode()
    {
        return (@in == null) ? 0 : @in.GetHashCode();
    }
}