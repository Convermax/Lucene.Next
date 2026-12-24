using Lucene.QueryParsers.Flexible.Core.Nodes;
using Lucene.QueryParsers.Flexible.Core.Processors;
using static Lucene.QueryParsers.Flexible.Standard.Config.StandardQueryConfigHandler;
using Lucene.QueryParsers.Flexible.Standard.Nodes;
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

namespace Lucene.QueryParsers.Flexible.Standard.Processors;

/// <summary>
/// This processor instates the default <c>Lucene.Search.MultiTermQuery.RewriteMethod</c>, <c>MultiTermQuery.CONSTANT_SCORE_BLENDED_REWRITE</c>, for multi-term query nodes.
/// </summary>
public class MultiTermRewriteMethodProcessor : QueryNodeProcessorImpl
{
    public static readonly string TAG_ID = "MultiTermRewriteMethodConfiguration";
    protected override QueryNode PostProcessNode(QueryNode node)
    {
        // set setMultiTermRewriteMethod for WildcardQueryNode and
        // PrefixWildcardQueryNode
        if (node is WildcardQueryNode || node is AbstractRangeQueryNode || node is RegexpQueryNode)
        {
            MultiTermQuery.RewriteMethod rewriteMethod = GetQueryConfigHandler()[ConfigurationKeys.MULTI_TERM_REWRITE_METHOD];
            if (rewriteMethod == null)
            {
                // This should not happen, this configuration is set in the
                // StandardQueryConfigHandler
                throw new ArgumentException("StandardQueryConfigHandler.ConfigurationKeys.MULTI_TERM_REWRITE_METHOD should be set on the QueryConfigHandler");
            }

            // use a TAG to take the value to the Builder
            node.SetTag(MultiTermRewriteMethodProcessor.TAG_ID, rewriteMethod);
        }

        return node;
    }

    protected override QueryNode PreProcessNode(QueryNode node)
    {
        return node;
    }

    protected override IList<QueryNode> SetChildrenOrder(IList<QueryNode> children)
    {
        return children;
    }
}
