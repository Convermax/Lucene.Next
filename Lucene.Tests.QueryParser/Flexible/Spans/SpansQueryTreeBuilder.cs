using Lucene.Queries.Spans;
using Lucene.QueryParsers.Flexible.Core;
using Lucene.QueryParsers.Flexible.Core.Builders;
using Lucene.QueryParsers.Flexible.Core.Nodes;
using Lucene.QueryParsers.Flexible.Standard.Builders;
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

namespace Lucene.QueryParsers.Flexible.Spans;

public class SpansQueryTreeBuilder : QueryTreeBuilder, IStandardQueryBuilder
{
    public SpansQueryTreeBuilder()
    {
        SetBuilder(typeof(BooleanQueryNode), new SpanOrQueryNodeBuilder());
        SetBuilder(typeof(FieldQueryNode), new SpanTermQueryNodeBuilder());
    }

    public override SpanQuery Build(IQueryNode queryTree)
    {
        return (SpanQuery)(base.Build(queryTree));
    }

    Lucene.Search.Query Lucene.QueryParsers.Flexible.Standard.Builders.IStandardQueryBuilder.Build(Lucene.QueryParsers.Flexible.Core.Nodes.IQueryNode queryNode)
    {
        return Build(queryNode);
    }
}
