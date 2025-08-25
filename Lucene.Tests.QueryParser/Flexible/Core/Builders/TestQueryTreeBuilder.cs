using Lucene.Queryparser.Flexible.Core;
using Lucene.Queryparser.Flexible.Core.Nodes;
using Lucene.Queryparser.Flexible.Core.Parser;
using Lucene.Queryparser.Flexible.Core.Util;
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

namespace Lucene.Queryparser.Flexible.Core.Builders;
public class TestQueryTreeBuilder : LuceneTestCase
{
    [Test]
    public virtual void TestSetFieldBuilder()
    {
        QueryTreeBuilder qtb = new QueryTreeBuilder();
        qtb.SetBuilder("field", new DummyBuilder());
        object result = qtb.Build(new FieldQueryNode(new UnescapedCharSequence("field"), "foo", 0, 0));
        AssertEquals("OK", result);
        // LUCENE-4890
        qtb = new QueryTreeBuilder();
        qtb.SetBuilder(typeof(DummyQueryNodeInterface), new DummyBuilder());
        result = qtb.Build(new DummyQueryNode());
        AssertEquals("OK", result);
    }

    private interface DummyQueryNodeInterface : QueryNode
    {
    }

    private abstract class AbstractDummyQueryNode : QueryNodeImpl, DummyQueryNodeInterface
    {
    }

    private class DummyQueryNode : AbstractDummyQueryNode
    {
        public override CharSequence ToQueryString(EscapeQuerySyntax escapeSyntaxParser)
        {
            return "DummyQueryNode";
        }
    }

    private class DummyBuilder : QueryBuilder
    {
        public virtual object Build(QueryNode queryNode)
        {
            return "OK";
        }
    }
}