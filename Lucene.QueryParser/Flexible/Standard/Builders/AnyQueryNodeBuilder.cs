using Lucene.Queryparser.Flexible.Core;
using Lucene.Queryparser.Flexible.Core.Builders;
using Lucene.Queryparser.Flexible.Core.Messages;
using Lucene.Queryparser.Flexible.Core.Nodes;
using Lucene.Queryparser.Flexible.Messages;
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

    Lucene.Search.Query Lucene.Queryparser.Flexible.Standard.Builders.StandardQueryBuilder.Build(Lucene.Queryparser.Flexible.Core.Nodes.QueryNode queryNode)
    {
        return Build(queryNode);
    }

    object Lucene.Queryparser.Flexible.Core.Builders.QueryBuilder.Build(Lucene.Queryparser.Flexible.Core.Nodes.QueryNode queryNode)
    {
        return Build(queryNode);
    }
}
