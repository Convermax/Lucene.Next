using Lucene.Queries.Spans;
using Lucene.Queryparser.Flexible.Core;
using Lucene.Queryparser.Flexible.Core.Builders;
using Lucene.Queryparser.Flexible.Core.Nodes;
using Lucene.Queryparser.Flexible.Standard.Builders;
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

public class SpansQueryTreeBuilder : QueryTreeBuilder, StandardQueryBuilder
{
    public SpansQueryTreeBuilder()
    {
        SetBuilder(typeof(BooleanQueryNode), new SpanOrQueryNodeBuilder());
        SetBuilder(typeof(FieldQueryNode), new SpanTermQueryNodeBuilder());
    }

    public override SpanQuery Build(QueryNode queryTree)
    {
        return (SpanQuery)(base.Build(queryTree));
    }

    Lucene.Search.Query Lucene.Queryparser.Flexible.Standard.Builders.StandardQueryBuilder.Build(Lucene.Queryparser.Flexible.Core.Nodes.QueryNode queryNode)
    {
        return Build(queryNode);
    }
}
