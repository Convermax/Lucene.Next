using Lucene.Index;
using Lucene.Queries.Spans;
using Lucene.Tests.Search;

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
        return new PayloadScoreQuery(new SpanTermQuery(new Term(FieldName, s)), fn, IPayloadDecoder.FloatDecoder, Random().NextBoolean());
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
            Qtest(new PayloadScoreQuery(query, fn, IPayloadDecoder.FloatDecoder, Random().NextBoolean()), expected);
        }
    }

    public virtual void TestSimpleTerm()
    {
        SpanTermQuery q = new SpanTermQuery(new Term(FieldName, "w2"));
        TestAllFunctions(q, new int[] { 0, 1, 2, 3 });
    }

    public virtual void TestOrTerm()
    {
        SpanOrQuery q = new SpanOrQuery(new SpanTermQuery(new Term(FieldName, "xx")), new SpanTermQuery(new Term(FieldName, "yy")));
        TestAllFunctions(q, new int[] { 2, 3 });
    }

    public virtual void TestOrderedNearQuery()
    {
        SpanNearQuery q = new SpanNearQuery(new SpanQuery[] { new SpanTermQuery(new Term(FieldName, "w3")), new SpanTermQuery(new Term(FieldName, "w2")) }, 1, true);
        TestAllFunctions(q, new int[] { 1, 3 });
    }

    public virtual void TestUnorderedNearQuery()
    {
        SpanNearQuery q = new SpanNearQuery(new SpanQuery[] { new SpanTermQuery(new Term(FieldName, "w2")), new SpanTermQuery(new Term(FieldName, "w3")) }, 1, false);
        TestAllFunctions(q, new int[] { 0, 1, 2, 3 });
    }
}
