using Lucene.Queryparser.Flexible.Core;
using Lucene.Queryparser.Flexible.Core.Builders;
using Lucene.Queryparser.Flexible.Core.Messages;
using Lucene.Queryparser.Flexible.Core.Nodes;
using Lucene.Queryparser.Flexible.Messages;
using Lucene.Queryparser.Flexible.Standard.Parser;
using Lucene.Search;
using static Lucene.Search.IndexSearcher;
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
        if (node is ModifierQueryNode)
        {
            ModifierQueryNode mNode = ((ModifierQueryNode)(node));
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

    Lucene.Search.Query Lucene.Queryparser.Flexible.Standard.Builders.StandardQueryBuilder.Build(Lucene.Queryparser.Flexible.Core.Nodes.QueryNode queryNode)
    {
        return Build(queryNode);
    }

    object Lucene.Queryparser.Flexible.Core.Builders.QueryBuilder.Build(Lucene.Queryparser.Flexible.Core.Nodes.QueryNode queryNode)
    {
        return Build(queryNode);
    }
}