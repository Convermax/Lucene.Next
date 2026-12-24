using Lucene.QueryParsers.Flexible.Core;
using Lucene.QueryParsers.Flexible.Core.Nodes;
using Lucene.QueryParsers.Flexible.Core.Util;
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
/// Builds a <see cref="TermRangeQuery"/> object from a <see cref="TermRangeQueryNode"/> object.
/// </summary>
public class TermRangeQueryNodeBuilder : StandardQueryBuilder
{
    public TermRangeQueryNodeBuilder()
    {
    }

    public virtual TermRangeQuery Build(QueryNode queryNode)
    {
        TermRangeQueryNode rangeNode = (TermRangeQueryNode)(queryNode);
        FieldQueryNode upper = rangeNode.GetUpperBound();
        FieldQueryNode lower = rangeNode.GetLowerBound();
        string field = StringUtils.ToString(rangeNode.GetField());
        string lowerText = lower.GetTextAsString();
        string upperText = upper.GetTextAsString();
        if (lowerText.Length() == 0)
        {
            lowerText = null;
        }

        if (upperText.Length() == 0)
        {
            upperText = null;
        }

        MultiTermQuery.RewriteMethod method = (MultiTermQuery.RewriteMethod)(queryNode.GetTag(MultiTermRewriteMethodProcessor.TAG_ID));
        if (method == null)
        {
            method = MultiTermQuery.CONSTANT_SCORE_BLENDED_REWRITE;
        }

        return TermRangeQuery.NewStringRange(field, lowerText, upperText, rangeNode.IsLowerInclusive(), rangeNode.IsUpperInclusive(), method);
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
