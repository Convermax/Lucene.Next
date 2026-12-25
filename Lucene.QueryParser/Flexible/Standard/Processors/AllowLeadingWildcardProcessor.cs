using Lucene.QueryParsers.Flexible.Core;
using Lucene.QueryParsers.Flexible.Core.Config;
using Lucene.QueryParsers.Flexible.Core.Messages;
using Lucene.QueryParsers.Flexible.Core.Nodes;
using Lucene.QueryParsers.Flexible.Core.Processors;
using Lucene.QueryParsers.Flexible.Core.Util;
using Lucene.QueryParsers.Flexible.Messages;
using static Lucene.QueryParsers.Flexible.Standard.Config.StandardQueryConfigHandler;
using Lucene.QueryParsers.Flexible.Standard.Nodes;
using Lucene.QueryParsers.Flexible.Standard.Parser;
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
/// This processor verifies if <c>ConfigurationKeys.ALLOW_LEADING_WILDCARD</c> is defined in the
/// <see cref="QueryConfigHandler"/>. If it is and leading wildcard is not allowed, it looks for every
/// <see cref="WildcardQueryNode"/> contained in the query node tree and throws an exception if any of them
/// has a leading wildcard ('*' or '?').
/// </summary>
/// <remarks>See <c>ConfigurationKeys.ALLOW_LEADING_WILDCARD</c></remarks>
public class AllowLeadingWildcardProcessor : QueryNodeProcessorImpl
{
    public AllowLeadingWildcardProcessor()
    {
    }

    public override IQueryNode Process(IQueryNode queryTree)
    {
        bool allowsLeadingWildcard = GetQueryConfigHandler()[ConfigurationKeys.ALLOW_LEADING_WILDCARD];
        if (allowsLeadingWildcard != null)
        {
            if (!allowsLeadingWildcard)
            {
                return base.Process(queryTree);
            }
        }

        return queryTree;
    }

    protected override IQueryNode PostProcessNode(IQueryNode node)
    {
        if (node is WildcardQueryNode wildcardNode)
        {
            if (!wildcardNode.GetText().IsEmpty())
            {
                // Validate if the wildcard was escaped
                if (UnescapedCharSequence.WasEscaped(wildcardNode.GetText(), 0))
                    return node;
                switch (wildcardNode.GetText().CharAt(0))
                {
                    case '*':
                    case '?':
                        throw new QueryNodeException(new MessageImpl(QueryParserMessages.LEADING_WILDCARD_NOT_ALLOWED, node.ToQueryString(new EscapeQuerySyntaxImpl())));
                }
            }
        }

        return node;
    }

    protected override IQueryNode PreProcessNode(IQueryNode node)
    {
        return node;
    }

    protected override IList<IQueryNode> SetChildrenOrder(IList<IQueryNode> children)
    {
        return children;
    }
}
