using Lucene.QueryParsers.Flexible.Core.Nodes;
using Lucene.QueryParsers.Flexible.Core.Parser;
using Lucene.QueryParsers.Flexible.Core.Util;
using Lucene.Tests.Util;

namespace Lucene.QueryParsers.Flexible.Core.Builders;

public class TestQueryTreeBuilder : LuceneTestCase
{
    public virtual void TestSetFieldBuilder()
    {
        QueryTreeBuilder qtb = new QueryTreeBuilder();
        qtb.SetBuilder("field", new DummyBuilder());
        object result = qtb.Build(new FieldQueryNode("field", new UnescapedCharSequence("foo"), 0, 0));
        AssertEquals("OK", result);
        // LUCENE-4890
        qtb = new QueryTreeBuilder();
        qtb.SetBuilder(typeof(IDummyQueryNodeInterface), new DummyBuilder());
        result = qtb.Build(new DummyQueryNode());
        AssertEquals("OK", result);
    }

    private interface IDummyQueryNodeInterface : IQueryNode
    {
    }

    private abstract class AbstractDummyQueryNode : QueryNodeImpl, IDummyQueryNodeInterface
    {
    }

    private class DummyQueryNode : AbstractDummyQueryNode
    {
        public override string ToQueryString(IEscapeQuerySyntax escapeSyntaxParser)
        {
            return "DummyQueryNode";
        }
    }

    private class DummyBuilder : IQueryBuilder
    {
        public virtual object Build(IQueryNode queryNode)
        {
            return "OK";
        }
    }
}
