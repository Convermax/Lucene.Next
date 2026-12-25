using Lucene.Queries.Spans;
using Lucene.QueryParsers.Flexible.Core.Config;
using Lucene.QueryParsers.Flexible.Core.Nodes;
using Lucene.QueryParsers.Flexible.Core.Parser;
using Lucene.QueryParsers.Flexible.Core.Processors;
using Lucene.QueryParsers.Flexible.Standard.Parser;
using Lucene.Tests.Util;

namespace Lucene.QueryParsers.Flexible.Spans;

public class TestSpanQueryParserSimpleSample : LuceneTestCase
{
    public virtual void TestBasicDemo()
    {
        ISyntaxParser queryParser = new StandardSyntaxParser();
        // convert the CharSequence into a QueryNode tree
        IQueryNode queryTree = queryParser.Parse(CharBuffer.Wrap("body:text"), null);
        // create a config handler with a attribute used in
        // UniqueFieldQueryNodeProcessor
        QueryConfigHandler spanQueryConfigHandler = new SpansQueryConfigHandler();
        spanQueryConfigHandler.Set(SpansQueryConfigHandler.UniqueField, "index");
        // set up the processor pipeline with the ConfigHandler
        // and create the pipeline for this simple demo
        QueryNodeProcessorPipeline spanProcessorPipeline = new QueryNodeProcessorPipeline(spanQueryConfigHandler);
        // @see SpansValidatorQueryNodeProcessor
        spanProcessorPipeline.Add(new SpansValidatorQueryNodeProcessor());
        // @see UniqueFieldQueryNodeProcessor
        spanProcessorPipeline.Add(new UniqueFieldQueryNodeProcessor());
        // print to show out the QueryNode tree before being processed
        if (Verbose)
            Console.WriteLine(queryTree);
        // Process the QueryTree using our new Processors
        queryTree = spanProcessorPipeline.Process(queryTree);
        // print to show out the QueryNode tree after being processed
        if (Verbose)
            Console.WriteLine(queryTree);
        // create a instance off the Builder
        SpansQueryTreeBuilder spansQueryTreeBuilder = new SpansQueryTreeBuilder();
        // convert QueryNode tree to span query Objects
        SpanQuery spanquery = spansQueryTreeBuilder.Build(queryTree);
        AssertTrue(spanquery is SpanTermQuery);
        AssertEquals(spanquery.ToString(), "index:text");
    }
}
