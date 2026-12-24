using Lucene.Index;
using Lucene.QueryParsers.Flexible.Core;
using Lucene.QueryParsers.Flexible.Core.Nodes;
using Lucene.QueryParsers.Flexible.Standard.Nodes;
using Lucene.QueryParsers.Flexible.Standard.Processors;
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
/// Builds a <see cref="PrefixQuery"/> object from a <see cref="PrefixWildcardQueryNode"/> object.
/// </summary>
public class PrefixWildcardQueryNodeBuilder : StandardQueryBuilder
{
    public PrefixWildcardQueryNodeBuilder()
    {
    }

    public virtual PrefixQuery Build(QueryNode queryNode)
    {
        PrefixWildcardQueryNode wildcardNode = (PrefixWildcardQueryNode)(queryNode);
        MultiTermQuery.RewriteMethod method = (MultiTermQuery.RewriteMethod)(queryNode.GetTag(MultiTermRewriteMethodProcessor.TAG_ID));
        if (method == null)
        {
            method = MultiTermQuery.CONSTANT_SCORE_BLENDED_REWRITE;
        }

        string text = wildcardNode.GetText().SubSequence(0, wildcardNode.GetText().length() - 1).ToString();
        return new PrefixQuery(new Term(wildcardNode.GetFieldAsString(), text), method);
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
