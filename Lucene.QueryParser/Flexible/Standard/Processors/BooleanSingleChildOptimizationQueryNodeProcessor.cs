using Lucene.QueryParsers.Flexible.Core.Nodes;
using Lucene.QueryParsers.Flexible.Core.Processors;
using Lucene.QueryParsers.Flexible.Standard.Nodes;
using Modifier = Lucene.QueryParsers.Flexible.Core.Nodes.Modifier;

namespace Lucene.QueryParsers.Flexible.Standard.Processors;

/// <summary>
/// This processor removes every <see cref="BooleanQueryNode"/> that contains only one child and returns
/// this child. If this child is <see cref="ModifierQueryNode"/> that was defined by the user. A modifier
/// is not defined by the user when it's a <see cref="BooleanModifierNode"/>
/// </summary>
/// <seealso cref="ModifierQueryNode"/>
public class BooleanSingleChildOptimizationQueryNodeProcessor : QueryNodeProcessorImpl
{
    public BooleanSingleChildOptimizationQueryNodeProcessor()
    {
    }

    protected override IQueryNode PostProcessNode(IQueryNode node)
    {
        if (node is BooleanQueryNode)
        {
            IList<IQueryNode> children = node.GetChildren();
            if (children != null && children.Count == 1)
            {
                IQueryNode child = children[0];
                if (child is ModifierQueryNode modNode)
                {
                    if (modNode is BooleanModifierNode || modNode.Modifier == Modifier.ModNone)
                    {
                        return child;
                    }
                }
                else
                {
                    return child;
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
