using Lucene.QueryParsers.Flexible.Core;
using Lucene.QueryParsers.Flexible.Core.Builders;
using Lucene.QueryParsers.Flexible.Core.Messages;
using Lucene.QueryParsers.Flexible.Core.Nodes;
using Lucene.QueryParsers.Flexible.Messages;
using Lucene.Search;
using static Lucene.Search.IndexSearcher;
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
/// Builds a BooleanQuery of SHOULD clauses, possibly with some minimum number to match.
/// </summary>
public class AnyQueryNodeBuilder : StandardQueryBuilder
{
    public AnyQueryNodeBuilder()
    {
    }

    public virtual BooleanQuery Build(QueryNode queryNode)
    {
        AnyQueryNode andNode = (AnyQueryNode)(queryNode);
        BooleanQuery.Builder bQuery = new BooleanQuery.Builder();
        IList<QueryNode> children = andNode.GetChildren();
        if (children != null)
        {
            foreach (QueryNode child in children)
            {
                object obj = child.GetTag(QueryTreeBuilder.QUERY_TREE_BUILDER_TAGID);
                if (obj != null)
                {
                    Query query = (Query)(obj);
                    try
                    {
                        bQuery.Add(query, BooleanClause.Occur.SHOULD);
                    }
                    catch (TooManyClauses ex)
                    {
                        throw new QueryNodeException(new MessageImpl(QueryParserMessages.EMPTY_MESSAGE), ex);
                    }
                }
            }
        }

        bQuery.SetMinimumNumberShouldMatch(andNode.GetMinimumMatchingElements());
        return bQuery.Build();
    }

    Lucene.Search.Query Lucene.QueryParsers.Flexible.Standard.Builders.StandardQueryBuilder.Build(Lucene.QueryParsers.Flexible.Core.Nodes.QueryNode queryNode)
    {
        return Build(queryNode);
    }

    object Lucene.QueryParsers.Flexible.Core.Builders.QueryBuilder.Build(Lucene.QueryParsers.Flexible.Core.Nodes.QueryNode queryNode)
    {
        return Build(queryNode);
    }
}
