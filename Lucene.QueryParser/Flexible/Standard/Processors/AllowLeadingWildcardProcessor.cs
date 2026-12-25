using Lucene.QueryParsers.Flexible.Core;
using Lucene.QueryParsers.Flexible.Core.Config;
using Lucene.QueryParsers.Flexible.Core.Messages;
using Lucene.QueryParsers.Flexible.Core.Nodes;
using Lucene.QueryParsers.Flexible.Core.Processors;
using Lucene.QueryParsers.Flexible.Core.Util;
using Lucene.QueryParsers.Flexible.Messages;
using Lucene.QueryParsers.Flexible.Standard.Nodes;
using Lucene.QueryParsers.Flexible.Standard.Parser;
using static Lucene.QueryParsers.Flexible.Standard.Config.StandardQueryConfigHandler;

namespace Lucene.QueryParsers.Flexible.Standard.Processors;

/// <summary>
/// This processor verifies if <c>ConfigurationKeys.AllowLeadingWildcard</c> is defined in the
/// <see cref="QueryConfigHandler"/>. If it is and leading wildcard is not allowed, it looks for every
/// <see cref="WildcardQueryNode"/> contained in the query node tree and throws an exception if any of them
/// has a leading wildcard ('*' or '?').
/// </summary>
/// <remarks>See <c>ConfigurationKeys.AllowLeadingWildcard</c></remarks>
public class AllowLeadingWildcardProcessor : QueryNodeProcessorImpl
{
    public AllowLeadingWildcardProcessor()
    {
    }

    public override IQueryNode Process(IQueryNode queryTree)
    {
        bool? allowsLeadingWildcard = QueryConfigHandler.Get(ConfigurationKeys.AllowLeadingWildcard);
        if (allowsLeadingWildcard != null)
        {
            if (!allowsLeadingWildcard.Value)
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
            if (wildcardNode.Text.Length != 0)
            {
                // Validate if the wildcard was escaped
                if (UnescapedCharSequence.WasEscaped(wildcardNode.Text, 0))
                    return node;
                switch (wildcardNode.Text.CharAt(0))
                {
                    case '*':
                    case '?':
                        throw new QueryNodeException(new MessageImpl(QueryParserMessages.LeadingWildcardNotAllowed, node.ToQueryString(new EscapeQuerySyntaxImpl())));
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
