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

/// <summary>
/// This builder basically reads the <see cref="Query"/> object set on the <see cref="BoostQueryNode"/> child
/// using <c>QueryTreeBuilder.QUERY_TREE_BUILDER_TAGID</c> and applies the boost value defined in
/// the <see cref="BoostQueryNode"/>.
/// </summary>
public class BoostQueryNodeBuilder : IStandardQueryBuilder
{
    public BoostQueryNodeBuilder()
    {
    }

    public virtual Query Build(IQueryNode queryNode)
    {
        BoostQueryNode boostNode = (BoostQueryNode)(queryNode);
        IQueryNode child = boostNode.GetChild();
        if (child == null)
        {
            return null;
        }

        Query query = (Query)(child.GetTag(QueryTreeBuilder.QUERY_TREE_BUILDER_TAGID));
        return new BoostQuery(query, boostNode.GetValue());
    }

    object Lucene.QueryParsers.Flexible.Core.Builders.IQueryBuilder.Build(Lucene.QueryParsers.Flexible.Core.Nodes.IQueryNode queryNode)
    {
        return Build(queryNode);
    }
}
