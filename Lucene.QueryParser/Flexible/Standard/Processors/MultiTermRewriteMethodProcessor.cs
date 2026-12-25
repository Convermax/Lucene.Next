using Lucene.QueryParsers.Flexible.Core.Nodes;
using Lucene.QueryParsers.Flexible.Core.Processors;
using Lucene.QueryParsers.Flexible.Standard.Nodes;
using Lucene.Search;
using static Lucene.QueryParsers.Flexible.Standard.Config.StandardQueryConfigHandler;

namespace Lucene.QueryParsers.Flexible.Standard.Processors;

/// <summary>
/// This processor instates the default <see cref="RewriteMethod"/>, <see cref="MultiTermQuery.ConstantScoreBlendedRewrite"/>, for multi-term query nodes.
/// </summary>
public class MultiTermRewriteMethodProcessor : QueryNodeProcessorImpl
{
    public static readonly string TagId = "MultiTermRewriteMethodConfiguration";

    protected override IQueryNode PostProcessNode(IQueryNode node)
    {
        // set setMultiTermRewriteMethod for WildcardQueryNode and
        // PrefixWildcardQueryNode
        if (node is WildcardQueryNode || node is IRangeQueryNode || node is RegexpQueryNode)
        {
            RewriteMethod rewriteMethod = QueryConfigHandler.Get(ConfigurationKeys.MultiTermRewriteMethod);
            if (rewriteMethod == null)
            {
                // This should not happen, this configuration is set in the
                // StandardQueryConfigHandler
                throw new ArgumentException("StandardQueryConfigHandler.ConfigurationKeys.MULTI_TERM_REWRITE_METHOD should be set on the QueryConfigHandler");
            }

            // use a TAG to take the value to the Builder
            node.SetTag(MultiTermRewriteMethodProcessor.TagId, rewriteMethod);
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
