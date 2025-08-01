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
public sealed class FieldMaskingSpanQuery : SpanQuery
{
    private readonly SpanQuery maskedQuery;
    private readonly string field;
    public FieldMaskingSpanQuery(SpanQuery maskedQuery, string maskedField)
    {
        this.maskedQuery = Objects.RequireNonNull(maskedQuery);
        this.field = Objects.RequireNonNull(maskedField);
    }

    public override string GetField()
    {
        return field;
    }

    public SpanQuery GetMaskedQuery()
    {
        return maskedQuery;
    }

    public override SpanWeight CreateWeight(IndexSearcher searcher, ScoreMode scoreMode, float boost)
    {
        return maskedQuery.CreateWeight(searcher, scoreMode, boost);
    }

    public override Query Rewrite(IndexSearcher indexSearcher)
    {
        SpanQuery rewritten = (SpanQuery)(maskedQuery.Rewrite(indexSearcher));
        if (rewritten != maskedQuery)
        {
            return new FieldMaskingSpanQuery(rewritten, field);
        }

        return base.Rewrite(indexSearcher);
    }

    public override void Visit(QueryVisitor visitor)
    {
        if (visitor.AcceptField(field))
        {
            maskedQuery.Visit(visitor.GetSubVisitor(BooleanClause.Occur.MUST, this));
        }
    }

    public override string ToString(string field)
    {
        StringBuilder buffer = new StringBuilder();
        buffer.Append("mask(");
        buffer.Append(maskedQuery.ToString(field));
        buffer.Append(")");
        buffer.Append(" as ");
        buffer.Append(this.field);
        return buffer.ToString();
    }

    public override bool Equals(object other)
    {
        return SameClassAs(other) && EqualsTo(GetType().Cast<FieldMaskingSpanQuery>(other));
    }

    private bool EqualsTo(FieldMaskingSpanQuery other)
    {
        return GetField().Equals(other.GetField()) && GetMaskedQuery().Equals(other.GetMaskedQuery());
    }

    public override int GetHashCode()
    {
        return ClassHash() ^ GetMaskedQuery().GetHashCode() ^ GetField().GetHashCode();
    }
}