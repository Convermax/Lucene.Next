using Lucene.QueryParsers.Flexible.Core.Builders;
using Lucene.QueryParsers.Flexible.Core.Nodes;
using Lucene.QueryParsers.Flexible.Standard.Nodes;
using Lucene.Search;

namespace Lucene.QueryParsers.Flexible.Standard.Builders;

/// <summary>
/// Builder for <see cref="SynonymQueryNode"/>.
/// </summary>
public class SynonymQueryNodeBuilder : IStandardQueryBuilder
{
    /// <summary>
    /// Sole constructor.
    /// </summary>
    public SynonymQueryNodeBuilder()
    {
    }

    public virtual Query Build(IQueryNode queryNode)
    {
        // TODO: use SynonymQuery instead
        SynonymQueryNode node = (SynonymQueryNode)(queryNode);
        BooleanQuery.Builder builder = new BooleanQuery.Builder();
        foreach (IQueryNode child in node.GetChildren())
        {
            object obj = child.GetTag(QueryTreeBuilder.QueryTreeBuilderTagid);
            if (obj != null)
            {
                Query query = (Query)(obj);
                builder.Add(query, Occur.Should);
            }
        }

        return builder.Build();
    }

    object Lucene.QueryParsers.Flexible.Core.Builders.IQueryBuilder.Build(Lucene.QueryParsers.Flexible.Core.Nodes.IQueryNode queryNode)
    {
        return Build(queryNode);
    }
}
