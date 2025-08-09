using Lucene.Index;
using Lucene.Search;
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
public class TestSpanMatches : MatchesTestBase
{
    protected override string[] GetDocuments()
    {
        return new string[]
        {
            "w1 w2 w3 w4 w5",
            "w1 w3 w2 w3 zz",
            "w1 xx w2 yy w4",
            "w1 w2 w1 w4 w2 w3",
            "a phrase sentence with many phrase sentence iterations of a phrase sentence",
            "nothing matches this document"
        };
    }

    public virtual void TestSpanQuery()
    {
        SpanQuery subq = SpanNearQuery.NewOrderedNearQuery(FIELD_WITH_OFFSETS).AddClause(new SpanTermQuery(new Term(FIELD_WITH_OFFSETS, "with"))).AddClause(new SpanTermQuery(new Term(FIELD_WITH_OFFSETS, "many"))).Build();
        Query q = SpanNearQuery.NewOrderedNearQuery(FIELD_WITH_OFFSETS).AddClause(new SpanTermQuery(new Term(FIELD_WITH_OFFSETS, "sentence"))).AddClause(new SpanOrQuery(subq, new SpanTermQuery(new Term(FIELD_WITH_OFFSETS, "iterations")))).Build();
        CheckMatches(q, FIELD_WITH_OFFSETS, new int[][] { new[] { 0 }, new[] { 1 }, new[] { 2 }, new[] { 3 }, new[] { 4, 2, 4, 9, 27, 6, 7, 35, 54 } });
        CheckLabelCount(q, FIELD_WITH_OFFSETS, new int[] { 0, 0, 0, 0, 1 });
        CheckTermMatches(q, FIELD_WITH_OFFSETS, new TermMatch[][][] { new TermMatch[][] { }, new TermMatch[][] { }, new TermMatch[][] { }, new TermMatch[][] { }, new[] { new[] { new TermMatch(2, 9, 17), new TermMatch(3, 18, 22), new TermMatch(4, 23, 27) }, new[] { new TermMatch(6, 35, 43), new TermMatch(7, 44, 54) } } });
    }
}