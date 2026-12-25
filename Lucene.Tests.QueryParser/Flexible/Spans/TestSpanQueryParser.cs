using Lucene.Queries.Spans;
using Lucene.QueryParsers.Flexible.Core;
using Lucene.QueryParsers.Flexible.Core.Nodes;
using Lucene.QueryParsers.Flexible.Core.Parser;
using Lucene.QueryParsers.Flexible.Core.Processors;
using Lucene.QueryParsers.Flexible.Standard.Parser;
using Lucene.QueryParsers.Flexible.Standard.Processors;
using Lucene.Tests.Util;

namespace Lucene.QueryParsers.Flexible.Spans;

public class TestSpanQueryParser : LuceneTestCase
{
    private QueryNodeProcessorPipeline spanProcessorPipeline;
    private SpansQueryConfigHandler spanQueryConfigHandler;
    private SpansQueryTreeBuilder spansQueryTreeBuilder;
    private ISyntaxParser queryParser = new StandardSyntaxParser();
    public TestSpanQueryParser()
    {
    }

    public override void SetUp()
    {
        base.SetUp();
        this.spanProcessorPipeline = new QueryNodeProcessorPipeline();
        this.spanQueryConfigHandler = new SpansQueryConfigHandler();
        this.spansQueryTreeBuilder = new SpansQueryTreeBuilder();
        // set up the processor pipeline
        this.spanProcessorPipeline.QueryConfigHandler = this.spanQueryConfigHandler;
        this.spanProcessorPipeline.Add(new WildcardQueryNodeProcessor());
        this.spanProcessorPipeline.Add(new SpansValidatorQueryNodeProcessor());
        this.spanProcessorPipeline.Add(new UniqueFieldQueryNodeProcessor());
    }

    public virtual SpanQuery GetSpanQuery(ICharSequence query)
    {
        return GetSpanQuery("", query);
    }

    public virtual SpanQuery GetSpanQuery(string uniqueField, ICharSequence query)
    {
        this.spanQueryConfigHandler.Set(SpansQueryConfigHandler.UniqueField, uniqueField);
        IQueryNode queryTree = this.queryParser.Parse(query, CharBuffer.Wrap("defaultField"));
        queryTree = this.spanProcessorPipeline.Process(queryTree);
        return this.spansQueryTreeBuilder.Build(queryTree);
    }

    public virtual void TestTermSpans()
    {
        AssertEquals(GetSpanQuery(CharBuffer.Wrap("field:term")).ToString(), "term");
        AssertEquals(GetSpanQuery(CharBuffer.Wrap("term")).ToString(), "term");
        AssertTrue(GetSpanQuery(CharBuffer.Wrap("field:term")) is SpanTermQuery);
        AssertTrue(GetSpanQuery(CharBuffer.Wrap("term")) is SpanTermQuery);
    }

    public virtual void TestUniqueField()
    {
        AssertEquals(GetSpanQuery("field", CharBuffer.Wrap("term")).ToString(), "field:term");
        AssertEquals(GetSpanQuery("field", CharBuffer.Wrap("field:term")).ToString(), "field:term");
        AssertEquals(GetSpanQuery("field", CharBuffer.Wrap("anotherField:term")).ToString(), "field:term");
    }

    public virtual void TestOrSpans()
    {
        AssertEquals(GetSpanQuery(CharBuffer.Wrap("term1 term2")).ToString(), "spanOr([term1, term2])");
        AssertEquals(GetSpanQuery(CharBuffer.Wrap("term1 OR term2")).ToString(), "spanOr([term1, term2])");
        AssertTrue(GetSpanQuery(CharBuffer.Wrap("term1 term2")) is SpanOrQuery);
        AssertTrue(GetSpanQuery(CharBuffer.Wrap("term1 term2")) is SpanOrQuery);
    }

    public virtual void TestQueryValidator()
    {
        ExpectThrows(typeof(QueryNodeException), (() =>
        {
            // wildcard queries should not be supported
            GetSpanQuery(CharBuffer.Wrap("term*"));
        }));
        ExpectThrows(typeof(QueryNodeException), (() =>
        {
            // range queries should not be supported
            GetSpanQuery(CharBuffer.Wrap("[a TO z]"));
        }));
        ExpectThrows(typeof(QueryNodeException), (() =>
        {
            // boost queries should not be supported
            GetSpanQuery(CharBuffer.Wrap("a~0.5"));
        }));
        ExpectThrows(typeof(QueryNodeException), (() =>
        {
            // fuzzy queries should not be supported
            GetSpanQuery(CharBuffer.Wrap("a^0.5"));
        }));
        ExpectThrows(typeof(QueryNodeException), (() =>
        {
            // quoted queries should not be supported
            GetSpanQuery(CharBuffer.Wrap("\"a b\""));
        }));
        ExpectThrows(typeof(QueryNodeException), (() =>
        {
            // parenthesized queries should not be supported
            GetSpanQuery(CharBuffer.Wrap("(a b)"));
        }));
        ExpectThrows(typeof(QueryNodeException), (() =>
        {
            // AND queries should not be supported
            GetSpanQuery(CharBuffer.Wrap("a AND b"));
        }));
    }
}
