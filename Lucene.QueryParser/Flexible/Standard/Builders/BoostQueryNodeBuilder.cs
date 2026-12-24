using Lucene.QueryParsers.Flexible.Core;
using Lucene.QueryParsers.Flexible.Core.Builders;
using Lucene.QueryParsers.Flexible.Core.Nodes;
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

public class BoostQueryNodeBuilder : StandardQueryBuilder
{
    public BoostQueryNodeBuilder()
    {
    }

    public virtual Query Build(QueryNode queryNode)
    {
        BoostQueryNode boostNode = (BoostQueryNode)(queryNode);
        QueryNode child = boostNode.GetChild();
        if (child == null)
        {
            return null;
        }

        Query query = (Query)(child.GetTag(QueryTreeBuilder.QUERY_TREE_BUILDER_TAGID));
        return new BoostQuery(query, boostNode.GetValue());
    }

    object Lucene.QueryParsers.Flexible.Core.Builders.QueryBuilder.Build(Lucene.QueryParsers.Flexible.Core.Nodes.QueryNode queryNode)
    {
        return Build(queryNode);
    }
}
