using Lucene.QueryParsers.Flexible.Core;
using Lucene.QueryParsers.Flexible.Core.Builders;
using Lucene.QueryParsers.Flexible.Core.Nodes;
using Lucene.QueryParsers.Flexible.Standard.Nodes;
using static Lucene.Search.BooleanClause;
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
/// Builder for <see cref="SynonymQueryNode"/>.
/// </summary>
public class SynonymQueryNodeBuilder : StandardQueryBuilder
{
    /// <summary>
    /// Sole constructor.
    /// </summary>
    public SynonymQueryNodeBuilder()
    {
    }

    public virtual Query Build(QueryNode queryNode)
    {
        // TODO: use SynonymQuery instead
        SynonymQueryNode node = (SynonymQueryNode)(queryNode);
        BooleanQuery.Builder builder = new BooleanQuery.Builder();
        foreach (QueryNode child in node.GetChildren())
        {
            object obj = child.GetTag(QueryTreeBuilder.QUERY_TREE_BUILDER_TAGID);
            if (obj != null)
            {
                Query query = (Query)(obj);
                builder.Add(query, Occur.SHOULD);
            }
        }

        return builder.Build();
    }

    object Lucene.QueryParsers.Flexible.Core.Builders.QueryBuilder.Build(Lucene.QueryParsers.Flexible.Core.Nodes.QueryNode queryNode)
    {
        return Build(queryNode);
    }
}
