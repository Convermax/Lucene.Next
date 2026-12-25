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

public class SpanOrQueryNodeBuilder : IStandardQueryBuilder
{
    public virtual SpanOrQuery Build(IQueryNode node)
    {
        // validates node
        BooleanQueryNode booleanNode = (BooleanQueryNode)(node);
        IList<IQueryNode> children = booleanNode.GetChildren();
        SpanQuery[] spanQueries = new SpanQuery[children.Count];
        int i = 0;
        foreach (IQueryNode child in children)
        {
            spanQueries[i++] = (SpanQuery)(child.GetTag(QueryTreeBuilder.QUERY_TREE_BUILDER_TAGID));
        }

        return new SpanOrQuery(spanQueries);
    }

    Lucene.Search.Query Lucene.QueryParsers.Flexible.Standard.Builders.IStandardQueryBuilder.Build(Lucene.QueryParsers.Flexible.Core.Nodes.IQueryNode queryNode)
    {
        return Build(queryNode);
    }

    object Lucene.QueryParsers.Flexible.Core.Builders.IQueryBuilder.Build(Lucene.QueryParsers.Flexible.Core.Nodes.IQueryNode queryNode)
    {
        return Build(queryNode);
    }
}
