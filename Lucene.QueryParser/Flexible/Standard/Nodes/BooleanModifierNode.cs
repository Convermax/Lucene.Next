using Lucene.QueryParsers.Flexible.Core.Nodes;
using Lucene.QueryParsers.Flexible.Standard.Processors;
using Modifier = Lucene.QueryParsers.Flexible.Core.Nodes.Modifier;

namespace Lucene.QueryParsers.Flexible.Standard.Nodes;

/// <summary>
/// A <see cref="BooleanModifierNode"/> has the same behaviour as <see cref="ModifierQueryNode"/>, it only
/// indicates that this modifier was added by <see cref="BooleanQuery2ModifierNodeProcessor"/> and not by
/// the user.
/// </summary>
/// <seealso cref="ModifierQueryNode"/>
public class BooleanModifierNode : ModifierQueryNode
{
    public BooleanModifierNode(IQueryNode node, Modifier mod) : base(node, mod)
    {
    }
}
