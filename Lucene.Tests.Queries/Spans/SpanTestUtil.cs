using Lucene.Index;
using Lucene.Tests.Search;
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
public class SpanTestUtil: DummyAssert
{
    /// <summary>
    /// Adds additional asserts to a spanquery. Highly recommended if you want tests to actually be
    /// debuggable.
    /// </summary>
    public static SpanQuery SpanQuery(SpanQuery query)
    {
        QueryUtils.Check(query);
        return new AssertingSpanQuery(query);
    }

    /// <summary>
    /// Makes a new SpanTermQuery (with additional asserts).
    /// </summary>
    public static SpanQuery SpanTermQuery(string field, string term)
    {
        return SpanQuery(new SpanTermQuery(new Term(field, term)));
    }

    /// <summary>
    /// Makes a new SpanOrQuery (with additional asserts) from the provided {@code terms}.
    /// </summary>
    public static SpanQuery SpanOrQuery(string field, params string[] terms)
    {
        SpanQuery[] subqueries = new SpanQuery[terms.Length];
        for (int i = 0; i < terms.Length; i++)
        {
            subqueries[i] = SpanTermQuery(field, terms[i]);
        }

        return SpanOrQuery(subqueries);
    }

    /// <summary>
    /// Makes a new SpanOrQuery (with additional asserts).
    /// </summary>
    public static SpanQuery SpanOrQuery(params SpanQuery[] subqueries)
    {
        return SpanQuery(new SpanOrQuery(subqueries));
    }

    /// <summary>
    /// Makes a new SpanNotQuery (with additional asserts).
    /// </summary>
    public static SpanQuery SpanNotQuery(SpanQuery include, SpanQuery exclude)
    {
        return SpanQuery(new SpanNotQuery(include, exclude));
    }

    /// <summary>
    /// Makes a new SpanNotQuery (with additional asserts).
    /// </summary>
    public static SpanQuery SpanNotQuery(SpanQuery include, SpanQuery exclude, int pre, int post)
    {
        return SpanQuery(new SpanNotQuery(include, exclude, pre, post));
    }

    /// <summary>
    /// Makes a new SpanFirstQuery (with additional asserts).
    /// </summary>
    public static SpanQuery SpanFirstQuery(SpanQuery query, int end)
    {
        return SpanQuery(new SpanFirstQuery(query, end));
    }

    /// <summary>
    /// Makes a new SpanPositionRangeQuery (with additional asserts).
    /// </summary>
    public static SpanQuery SpanPositionRangeQuery(SpanQuery query, int start, int end)
    {
        return SpanQuery(new SpanPositionRangeQuery(query, start, end));
    }

    /// <summary>
    /// Makes a new SpanContainingQuery (with additional asserts).
    /// </summary>
    public static SpanQuery SpanContainingQuery(SpanQuery big, SpanQuery little)
    {
        return SpanQuery(new SpanContainingQuery(big, little));
    }

    /// <summary>
    /// Makes a new SpanWithinQuery (with additional asserts).
    /// </summary>
    public static SpanQuery SpanWithinQuery(SpanQuery big, SpanQuery little)
    {
        return SpanQuery(new SpanWithinQuery(big, little));
    }

    /// <summary>
    /// Makes a new ordered SpanNearQuery (with additional asserts) from the provided {@code terms}
    /// </summary>
    public static SpanQuery SpanNearOrderedQuery(string field, int slop, params string[] terms)
    {
        SpanQuery[] subqueries = new SpanQuery[terms.Length];
        for (int i = 0; i < terms.Length; i++)
        {
            subqueries[i] = SpanTermQuery(field, terms[i]);
        }

        return SpanNearOrderedQuery(slop, subqueries);
    }

    /// <summary>
    /// Makes a new ordered SpanNearQuery (with additional asserts)
    /// </summary>
    public static SpanQuery SpanNearOrderedQuery(int slop, params SpanQuery[] subqueries)
    {
        return SpanQuery(new SpanNearQuery(subqueries, slop, true));
    }

    /// <summary>
    /// Makes a new unordered SpanNearQuery (with additional asserts) from the provided {@code terms}
    /// </summary>
    public static SpanQuery SpanNearUnorderedQuery(string field, int slop, params string[] terms)
    {
        SpanNearQuery.Builder builder = SpanNearQuery.NewUnorderedNearQuery(field);
        builder.SetSlop(slop);
        foreach (string term in terms)
        {
            builder.AddClause(new SpanTermQuery(new Term(field, term)));
        }

        return SpanQuery(builder.Build());
    }

    /// <summary>
    /// Makes a new unordered SpanNearQuery (with additional asserts)
    /// </summary>
    public static SpanQuery SpanNearUnorderedQuery(int slop, params SpanQuery[] subqueries)
    {
        return SpanQuery(new SpanNearQuery(subqueries, slop, false));
    }

    /// <summary>
    /// Assert the next iteration from {@code spans} is a match from {@code start} to {@code end} in
    /// {@code doc}.
    /// </summary>
    public static void AssertNext(Spans spans, int doc, int start, int end)
    {
        if (spans.DocID() >= doc)
        {
            AssertEquals("docId", doc, spans.DocID());
        }
        else
        {
            // nextDoc needed before testing start/end
            if (spans.DocID() >= 0)
            {
                AssertEquals("nextStartPosition of previous doc", Spans.NO_MORE_POSITIONS, spans.NextStartPosition());
                AssertEquals("endPosition of previous doc", Spans.NO_MORE_POSITIONS, spans.EndPosition());
            }

            AssertEquals("nextDoc", doc, spans.NextDoc());
            if (doc != Spans.NO_MORE_DOCS)
            {
                AssertEquals("first startPosition", -1, spans.StartPosition());
                AssertEquals("first endPosition", -1, spans.EndPosition());
            }
        }

        if (doc != Spans.NO_MORE_DOCS)
        {
            AssertEquals("nextStartPosition", start, spans.NextStartPosition());
            AssertEquals("startPosition", start, spans.StartPosition());
            AssertEquals("endPosition", end, spans.EndPosition());
        }
    }

    /// <summary>
    /// Assert that {@code spans} is exhausted.
    /// </summary>
    public static void AssertFinished(Spans spans)
    {
        if (spans != null)
        {
            // null Spans is empty
            // start and end positions will be ignored
            AssertNext(spans, Spans.NO_MORE_DOCS, -2, -2);
        }
    }
}