using Lucene.Queries.Spans;
using Lucene.Queryparser.Flexible.Core;
using Lucene.Queryparser.Flexible.Core.Nodes;
using Lucene.Queryparser.Flexible.Core.Parser;
using Lucene.Queryparser.Flexible.Core.Processors;
using Lucene.Queryparser.Flexible.Standard.Parser;
using Lucene.Queryparser.Flexible.Standard.Processors;
using Lucene.Search;
using Lucene.Tests.Util;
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

namespace Lucene.Queryparser.Flexible.Spans;

public class TestSpanQueryParser : LuceneTestCase
{
    private QueryNodeProcessorPipeline spanProcessorPipeline;
    private SpansQueryConfigHandler spanQueryConfigHandler;
    private SpansQueryTreeBuilder spansQueryTreeBuilder;
    private SyntaxParser queryParser = new StandardSyntaxParser();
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
        this.spanProcessorPipeline.SetQueryConfigHandler(this.spanQueryConfigHandler);
        this.spanProcessorPipeline.Add(new WildcardQueryNodeProcessor());
        this.spanProcessorPipeline.Add(new SpansValidatorQueryNodeProcessor());
        this.spanProcessorPipeline.Add(new UniqueFieldQueryNodeProcessor());
    }

    public virtual SpanQuery GetSpanQuery(CharSequence query)
    {
        return GetSpanQuery("", query);
    }

    public virtual SpanQuery GetSpanQuery(string uniqueField, CharSequence query)
    {
        this.spanQueryConfigHandler[SpansQueryConfigHandler.UNIQUE_FIELD] = uniqueField;
        QueryNode queryTree = this.queryParser.Parse(query, "defaultField");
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
