using Lucene.Index;
using Lucene.QueryParsers.Flexible.Core;
using Lucene.QueryParsers.Flexible.Core.Nodes;
using Lucene.QueryParsers.Flexible.Standard.Nodes;
using Lucene.QueryParsers.Flexible.Standard.Processors;
using Lucene.Search;
using Lucene.Util.Automaton;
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
/// Builds a <see cref="RegexpQuery"/> object from a <see cref="RegexpQueryNode"/> object.
/// </summary>
public class RegexpQueryNodeBuilder : StandardQueryBuilder
{
    public RegexpQueryNodeBuilder()
    {
    }

    public virtual RegexpQuery Build(QueryNode queryNode)
    {
        RegexpQueryNode regexpNode = (RegexpQueryNode)(queryNode);
        MultiTermQuery.RewriteMethod method = (MultiTermQuery.RewriteMethod)(queryNode.GetTag(MultiTermRewriteMethodProcessor.TAG_ID));
        if (method == null)
        {
            method = MultiTermQuery.CONSTANT_SCORE_BLENDED_REWRITE;
        }

        return new RegexpQuery(new Term(regexpNode.GetFieldAsString(), regexpNode.TextToBytesRef()), RegExp.ALL, 0, ((_) => null), method);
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
