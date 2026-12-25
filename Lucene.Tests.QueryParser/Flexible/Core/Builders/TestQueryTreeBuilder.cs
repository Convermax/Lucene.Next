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
        qtb.SetBuilder(CharBuffer.Wrap("field"), new DummyBuilder());
        object result = qtb.Build(new FieldQueryNode(new UnescapedCharSequence(CharBuffer.Wrap("field")), CharBuffer.Wrap("foo"), 0, 0));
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
        public override ICharSequence ToQueryString(IEscapeQuerySyntax escapeSyntaxParser)
        {
            return CharBuffer.Wrap("DummyQueryNode");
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
