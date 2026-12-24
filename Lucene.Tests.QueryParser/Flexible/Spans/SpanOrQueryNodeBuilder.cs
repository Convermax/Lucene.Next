using Lucene.Queries.Spans;
using Lucene.Queryparser.Flexible.Core;
using Lucene.Queryparser.Flexible.Core.Builders;
using Lucene.Queryparser.Flexible.Core.Nodes;
using Lucene.Queryparser.Flexible.Standard.Builders;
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

public class SpanOrQueryNodeBuilder : StandardQueryBuilder
{
    public virtual SpanOrQuery Build(QueryNode node)
    {
        // validates node
        BooleanQueryNode booleanNode = (BooleanQueryNode)(node);
        IList<QueryNode> children = booleanNode.GetChildren();
        SpanQuery[] spanQueries = new SpanQuery[children.Count];
        int i = 0;
        foreach (QueryNode child in children)
        {
            spanQueries[i++] = (SpanQuery)(child.GetTag(QueryTreeBuilder.QUERY_TREE_BUILDER_TAGID));
        }

        return new SpanOrQuery(spanQueries);
    }

    Lucene.Search.Query Lucene.Queryparser.Flexible.Standard.Builders.StandardQueryBuilder.Build(Lucene.Queryparser.Flexible.Core.Nodes.QueryNode queryNode)
    {
        return Build(queryNode);
    }

    object Lucene.Queryparser.Flexible.Core.Builders.QueryBuilder.Build(Lucene.Queryparser.Flexible.Core.Nodes.QueryNode queryNode)
    {
        return Build(queryNode);
    }
}
