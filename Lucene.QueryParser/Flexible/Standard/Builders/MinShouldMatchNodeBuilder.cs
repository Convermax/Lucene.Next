using Lucene.Queryparser.Flexible.Core.Builders;
using Lucene.Queryparser.Flexible.Core.Nodes;
using Lucene.Queryparser.Flexible.Standard.Nodes;
using Lucene.Search;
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

namespace Lucene.Queryparser.Flexible.Standard.Builders;

public class MinShouldMatchNodeBuilder : QueryBuilder
{
    public virtual Query Build(QueryNode queryNode)
    {
        MinShouldMatchNode mmNode = (MinShouldMatchNode)(queryNode);
        IList<QueryNode> children = queryNode.GetChildren();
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

    object Lucene.Queryparser.Flexible.Core.Builders.QueryBuilder.Build(Lucene.Queryparser.Flexible.Core.Nodes.QueryNode queryNode)
    {
        return Build(queryNode);
    }
}
