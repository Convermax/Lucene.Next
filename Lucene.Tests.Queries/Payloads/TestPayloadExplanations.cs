using Lucene.Index;
using Lucene.Queries.Spans;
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

namespace Lucene.Queries.Payloads;
public class TestPayloadExplanations : BaseExplanationTestCase
{
    private static readonly PayloadFunction[] functions = new PayloadFunction[]
    {
        new AveragePayloadFunction(),
        new MinPayloadFunction(),
        new MaxPayloadFunction()
    };
    /// <summary>
    /// macro for payloadscorequery
    /// </summary>
    private SpanQuery Pt(string s, PayloadFunction fn)
    {
        return new PayloadScoreQuery(new SpanTermQuery(new Term(FIELD, s)), fn, PayloadDecoder.FLOAT_DECODER, Random().NextBoolean());
    }

    public virtual void TestPT1()
    {
        foreach (PayloadFunction fn in functions)
        {
            Qtest(Pt("w1", fn), new int[] { 0, 1, 2, 3 });
        }
    }

    public virtual void TestPT4()
    {
        foreach (PayloadFunction fn in functions)
        {
            Qtest(Pt("xx", fn), new int[] { 2, 3 });
        }
    }

    public virtual void TestAllFunctions(SpanQuery query, int[] expected)
    {
        foreach (PayloadFunction fn in functions)
        {
            Qtest(new PayloadScoreQuery(query, fn, PayloadDecoder.FLOAT_DECODER, Random().NextBoolean()), expected);
        }
    }

    public virtual void TestSimpleTerm()
    {
        SpanTermQuery q = new SpanTermQuery(new Term(FIELD, "w2"));
        TestAllFunctions(q, new int[] { 0, 1, 2, 3 });
    }

    public virtual void TestOrTerm()
    {
        SpanOrQuery q = new SpanOrQuery(new SpanTermQuery(new Term(FIELD, "xx")), new SpanTermQuery(new Term(FIELD, "yy")));
        TestAllFunctions(q, new int[] { 2, 3 });
    }

    public virtual void TestOrderedNearQuery()
    {
        SpanNearQuery q = new SpanNearQuery(new SpanQuery[] { new SpanTermQuery(new Term(FIELD, "w3")), new SpanTermQuery(new Term(FIELD, "w2")) }, 1, true);
        TestAllFunctions(q, new int[] { 1, 3 });
    }

    public virtual void TestUnorderedNearQuery()
    {
        SpanNearQuery q = new SpanNearQuery(new SpanQuery[] { new SpanTermQuery(new Term(FIELD, "w2")), new SpanTermQuery(new Term(FIELD, "w3")) }, 1, false);
        TestAllFunctions(q, new int[] { 0, 1, 2, 3 });
    }
}