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
public class SpanNearClauseFactory
{
    public SpanNearClauseFactory(IndexReader reader, string fieldName, BasicQueryFactory qf)
    {
        this.reader = reader;
        this.fieldName = fieldName;
        this.weightBySpanQuery = new Dictionary<SpanQuery, float>();
        this.qf = qf;
    }

    private IndexReader reader;
    private string fieldName;
    private Dictionary<SpanQuery, float> weightBySpanQuery;
    private BasicQueryFactory qf;
    public virtual IndexReader GetIndexReader()
    {
        return reader;
    }

    public virtual string GetFieldName()
    {
        return fieldName;
    }

    public virtual BasicQueryFactory GetBasicQueryFactory()
    {
        return qf;
    }

    public virtual int Size()
    {
        return weightBySpanQuery.Count;
    }

    public virtual void Clear()
    {
        weightBySpanQuery.Clear();
    }

    protected virtual void AddSpanQueryWeighted(SpanQuery sq, float weight)
    {
        float? w = weightBySpanQuery.GetValueOrDefaultNullable(sq);
        if (w != null)
            w = w + weight;
        else
            w = weight;
        weightBySpanQuery.Put(sq, w.Value);
    }

    public virtual void AddTermWeighted(Term t, float weight)
    {
        SpanTermQuery stq = qf.NewSpanTermQuery(t);
        /* CHECKME: wrap in Hashable...? */
        AddSpanQueryWeighted(stq, weight);
    }

    public virtual void AddSpanQuery(Lucene.Search.Query q)
    {
        if (q.GetType() == typeof(MatchNoDocsQuery))
            return;
        if (Asserts.Enabled && !(q is SpanQuery))
            throw new InvalidOperationException("Expected SpanQuery: " + q.ToString(GetFieldName()));
        float boost = 1F;
        AddSpanQueryWeighted((SpanQuery)q, boost);
    }

    public virtual SpanQuery MakeSpanClause()
    {
        SpanQuery[] spanQueries = new SpanQuery[Size()];
        IEnumerator<SpanQuery> sqi = weightBySpanQuery.KeySet().GetEnumerator();
        int i = 0;
        while (sqi.MoveNext())
        {
            SpanQuery sq = sqi.Current;
            spanQueries[i++] = sq;
        }

        if (spanQueries.Length == 1)
            return spanQueries[0];
        else
            return new SpanOrQuery(spanQueries);
    }
}