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
public class PrefixWildcardQueryNodeBuilder : IStandardQueryBuilder
{
    public PrefixWildcardQueryNodeBuilder()
    {
    }

    public virtual PrefixQuery Build(IQueryNode queryNode)
    {
        PrefixWildcardQueryNode wildcardNode = (PrefixWildcardQueryNode)(queryNode);
        RewriteMethod method = (RewriteMethod)(queryNode.GetTag(MultiTermRewriteMethodProcessor.TagId));
        if (method == null)
        {
            method = MultiTermQuery.ConstantScoreBlendedRewrite;
        }

        string text = wildcardNode.Text.SubSequence(0, wildcardNode.Text.length() - 1).ToString();
        return new PrefixQuery(new Term(wildcardNode.FieldAsString, text), method);
    }

    Lucene.Search.Query Lucene.QueryParsers.Flexible.Standard.Builders.IStandardQueryBuilder.Build(Lucene.QueryParsers.Flexible.Core.Nodes.IQueryNode queryNode)
    {
        return Build(queryNode);
    }

    object Lucene.QueryParsers.Flexible.Core.Builders.IQueryBuilder.Build(Lucene.QueryParsers.Flexible.Core.Nodes.IQueryNode queryNode)
    {
        return Build(queryNode);
    }
}
