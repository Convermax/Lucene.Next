using Lucene.QueryParsers.Flexible.Core;
using Lucene.QueryParsers.Flexible.Core.Builders;
using Lucene.QueryParsers.Flexible.Core.Messages;
using Lucene.QueryParsers.Flexible.Core.Nodes;
using Lucene.QueryParsers.Flexible.Messages;
using Lucene.QueryParsers.Flexible.Standard.Parser;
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
/// Builds a <see cref="BooleanQuery"/> object from a <see cref="BooleanQueryNode"/> object. Every children in
/// the <see cref="BooleanQueryNode"/> object must be already tagged using <c>QueryTreeBuilder.QUERY_TREE_BUILDER_TAGID</c> with a <see cref="Query"/> object. <br/>
/// <br/>
/// It takes in consideration if the children is a <see cref="ModifierQueryNode"/> to define the <see cref="BooleanClause"/>.
/// </summary>
public class BooleanQueryNodeBuilder : StandardQueryBuilder
{
    public BooleanQueryNodeBuilder()
    {
    }

    public virtual BooleanQuery Build(QueryNode queryNode)
    {
        BooleanQueryNode booleanNode = (BooleanQueryNode)(queryNode);
        BooleanQuery.Builder bQuery = new BooleanQuery.Builder();
        IList<QueryNode> children = booleanNode.GetChildren();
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
                        bQuery.Add(query, GetModifierValue(child));
                    }
                    catch (TooManyClauses ex)
                    {
                        throw new QueryNodeException(new MessageImpl(QueryParserMessages.TOO_MANY_BOOLEAN_CLAUSES, IndexSearcher.GetMaxClauseCount(), queryNode.ToQueryString(new EscapeQuerySyntaxImpl())), ex);
                    }
                }
            }
        }

        return bQuery.Build();
    }

    private static BooleanClause.Occur GetModifierValue(QueryNode node)
    {
        if (node is ModifierQueryNode mNode)
        {
            switch (mNode.GetModifier())
            {
                case MOD_REQ:
                    return BooleanClause.Occur.MUST;
                case MOD_NOT:
                    return BooleanClause.Occur.MUST_NOT;
                case MOD_NONE:
                    return BooleanClause.Occur.SHOULD;
            }
        }

        return BooleanClause.Occur.SHOULD;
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
