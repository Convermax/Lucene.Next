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
/// Builds no object, it only returns the <see cref="Query"/> object set on the <see cref="GroupQueryNode"/>
/// object using a <c>QueryTreeBuilder.QUERY_TREE_BUILDER_TAGID</c> tag.
/// </summary>
public class GroupQueryNodeBuilder : IStandardQueryBuilder
{
    public GroupQueryNodeBuilder()
    {
    }

    public virtual Query Build(IQueryNode queryNode)
    {
        GroupQueryNode groupNode = (GroupQueryNode)(queryNode);
        return (Query)((groupNode).GetChild().GetTag(QueryTreeBuilder.QUERY_TREE_BUILDER_TAGID));
    }

    object Lucene.QueryParsers.Flexible.Core.Builders.IQueryBuilder.Build(Lucene.QueryParsers.Flexible.Core.Nodes.IQueryNode queryNode)
    {
        return Build(queryNode);
    }
}
