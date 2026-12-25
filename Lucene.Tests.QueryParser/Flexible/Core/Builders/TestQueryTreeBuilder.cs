using Lucene.QueryParsers.Flexible.Core;
using Lucene.QueryParsers.Flexible.Core.Nodes;
using Lucene.QueryParsers.Flexible.Core.Parser;
using Lucene.QueryParsers.Flexible.Core.Util;
using Lucene.Tests.Util;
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

namespace Lucene.QueryParsers.Flexible.Core.Builders;

public class TestQueryTreeBuilder : LuceneTestCase
{
    public virtual void TestSetFieldBuilder()
    {
        QueryTreeBuilder qtb = new QueryTreeBuilder();
        qtb.SetBuilder("field", new DummyBuilder());
        object result = qtb.Build(new FieldQueryNode(new UnescapedCharSequence("field"), "foo", 0, 0));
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
        public override CharSequence ToQueryString(IEscapeQuerySyntax escapeSyntaxParser)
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
