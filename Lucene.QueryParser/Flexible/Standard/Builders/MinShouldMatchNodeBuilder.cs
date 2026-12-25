using Lucene.QueryParsers.Flexible.Core.Builders;
using Lucene.QueryParsers.Flexible.Core.Nodes;
using Lucene.QueryParsers.Flexible.Standard.Nodes;
using Lucene.Search;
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

namespace Lucene.QueryParsers.Flexible.Standard.Builders;

/// <summary>
/// Builds a <see cref="BooleanQuery"/> from a <see cref="MinShouldMatchNode"/>.
/// </summary>
public class MinShouldMatchNodeBuilder : IQueryBuilder
{
    public virtual Query Build(IQueryNode queryNode)
    {
        MinShouldMatchNode mmNode = (MinShouldMatchNode)(queryNode);
        IList<IQueryNode> children = queryNode.GetChildren();
        if (children.Count != 1)
        {
            throw new Exception("Unexpected number of node children: " + children.Count);
        }

        Query q = (Query)(mmNode.groupQueryNode.GetTag(QueryTreeBuilder.QUERY_TREE_BUILDER_TAGID));
        BooleanQuery booleanQuery = (BooleanQuery)(q);
        BooleanQuery.Builder builder = new BooleanQuery.Builder();
        builder.SetMinimumNumberShouldMatch(mmNode.minShouldMatch);
        booleanQuery.Clauses().ForEach(builder.Add());
        return builder.Build();
    }

    object Lucene.QueryParsers.Flexible.Core.Builders.IQueryBuilder.Build(Lucene.QueryParsers.Flexible.Core.Nodes.IQueryNode queryNode)
    {
        return Build(queryNode);
    }
}
