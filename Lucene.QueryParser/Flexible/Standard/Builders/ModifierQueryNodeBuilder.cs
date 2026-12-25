using Lucene.QueryParsers.Flexible.Core.Builders;
using Lucene.QueryParsers.Flexible.Core.Nodes;
using Lucene.Search;

namespace Lucene.QueryParsers.Flexible.Standard.Builders;

/// <summary>
/// Builds no object, it only returns the <see cref="Query"/> object set on the <see cref="ModifierQueryNode"/>
/// object using a <c>QueryTreeBuilder.QueryTreeBuilderTagid</c> tag.
/// </summary>
public class ModifierQueryNodeBuilder : IStandardQueryBuilder
{
    public ModifierQueryNodeBuilder()
    {
    }

    public virtual Query Build(IQueryNode queryNode)
    {
        ModifierQueryNode modifierNode = (ModifierQueryNode)(queryNode);
        return (Query)((modifierNode).Child.GetTag(QueryTreeBuilder.QueryTreeBuilderTagid));
    }

    object Lucene.QueryParsers.Flexible.Core.Builders.IQueryBuilder.Build(Lucene.QueryParsers.Flexible.Core.Nodes.IQueryNode queryNode)
    {
        return Build(queryNode);
    }
}
