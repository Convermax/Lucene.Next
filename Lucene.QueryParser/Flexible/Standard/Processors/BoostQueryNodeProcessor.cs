using Lucene.QueryParsers.Flexible.Core.Config;
using Lucene.QueryParsers.Flexible.Core.Nodes;
using Lucene.QueryParsers.Flexible.Core.Processors;
using static Lucene.QueryParsers.Flexible.Standard.Config.StandardQueryConfigHandler;
using StringUtils = Lucene.QueryParsers.Flexible.Core.Util.StringUtils;

namespace Lucene.QueryParsers.Flexible.Standard.Processors;

/// <summary>
/// This processor iterates the query node tree looking for every <see cref="IFieldableNode"/> that has
/// <c>ConfigurationKeys.Boost</c> in its config. If there is, the boost is applied to that <see cref="IFieldableNode"/>.
/// </summary>
/// <remarks>See <c>ConfigurationKeys.Boost</c></remarks>
/// <seealso cref="QueryConfigHandler"/>
/// <seealso cref="IFieldableNode"/>
public class BoostQueryNodeProcessor : QueryNodeProcessorImpl
{
    protected override IQueryNode PostProcessNode(IQueryNode node)
    {
        if (node is IFieldableNode fieldNode && (node.Parent == null || !(node.Parent is IFieldableNode)))
        {
            QueryConfigHandler config = QueryConfigHandler;
            if (config != null)
            {
                ICharSequence field = fieldNode.Field;
                FieldConfig fieldConfig = config.GetFieldConfig(StringUtils.ToString(field));
                if (fieldConfig != null)
                {
                    float? boost = fieldConfig.Get(ConfigurationKeys.Boost);
                    if (boost != null)
                    {
                        return new BoostQueryNode(node, boost.Value);
                    }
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
