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

    public virtual SpanQuery GetSpanQuery(string query)
    {
        return GetSpanQuery("", query);
    }

    public virtual SpanQuery GetSpanQuery(string uniqueField, string query)
    {
        this.spanQueryConfigHandler.Set(SpansQueryConfigHandler.UniqueField, uniqueField);
        IQueryNode queryTree = this.queryParser.Parse(query, "defaultField");
        queryTree = this.spanProcessorPipeline.Process(queryTree);
        return this.spansQueryTreeBuilder.Build(queryTree);
    }

    public virtual void TestTermSpans()
    {
        AssertEquals(GetSpanQuery("field:term").ToString(), "term");
        AssertEquals(GetSpanQuery("term").ToString(), "term");
        AssertTrue(GetSpanQuery("field:term") is SpanTermQuery);
        AssertTrue(GetSpanQuery("term") is SpanTermQuery);
    }

    public virtual void TestUniqueField()
    {
        AssertEquals(GetSpanQuery("field", "term").ToString(), "field:term");
        AssertEquals(GetSpanQuery("field", "field:term").ToString(), "field:term");
        AssertEquals(GetSpanQuery("field", "anotherField:term").ToString(), "field:term");
    }

    public virtual void TestOrSpans()
    {
        AssertEquals(GetSpanQuery("term1 term2").ToString(), "spanOr([term1, term2])");
        AssertEquals(GetSpanQuery("term1 OR term2").ToString(), "spanOr([term1, term2])");
        AssertTrue(GetSpanQuery("term1 term2") is SpanOrQuery);
        AssertTrue(GetSpanQuery("term1 term2") is SpanOrQuery);
    }

    public virtual void TestQueryValidator()
    {
        ExpectThrows(typeof(QueryNodeException), (() =>
        {
            // wildcard queries should not be supported
            GetSpanQuery("term*");
        }));
        ExpectThrows(typeof(QueryNodeException), (() =>
        {
            // range queries should not be supported
            GetSpanQuery("[a TO z]");
        }));
        ExpectThrows(typeof(QueryNodeException), (() =>
        {
            // boost queries should not be supported
            GetSpanQuery("a~0.5");
        }));
        ExpectThrows(typeof(QueryNodeException), (() =>
        {
            // fuzzy queries should not be supported
            GetSpanQuery("a^0.5");
        }));
        ExpectThrows(typeof(QueryNodeException), (() =>
        {
            // quoted queries should not be supported
            GetSpanQuery("\"a b\"");
        }));
        ExpectThrows(typeof(QueryNodeException), (() =>
        {
            // parenthesized queries should not be supported
            GetSpanQuery("(a b)");
        }));
        ExpectThrows(typeof(QueryNodeException), (() =>
        {
            // AND queries should not be supported
            GetSpanQuery("a AND b");
        }));
    }
}
