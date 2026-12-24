using Lucene.Queryparser.Flexible.Core.Nodes;
using Lucene.Queryparser.Flexible.Core.Processors;
using static Lucene.Queryparser.Flexible.Standard.Config.StandardQueryConfigHandler;
using Lucene.Queryparser.Flexible.Standard.Nodes;
using Lucene.Search;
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

namespace Lucene.Queryparser.Flexible.Standard.Processors;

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
