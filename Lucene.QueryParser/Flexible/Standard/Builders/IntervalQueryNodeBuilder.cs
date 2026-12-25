using Lucene.QueryParsers.Flexible.Core.Nodes;
using Lucene.QueryParsers.Flexible.Standard.Nodes;
using Lucene.Search;

namespace Lucene.QueryParsers.Flexible.Standard.Builders;

/// <summary>
/// Builds a <see cref="Query"/> from an <see cref="IntervalQueryNode"/>.
/// </summary>
public class IntervalQueryNodeBuilder : IStandardQueryBuilder
{
    public virtual Query Build(IQueryNode queryNode)
    {
        return ((IntervalQueryNode)(queryNode)).Query;
    }

    object Lucene.QueryParsers.Flexible.Core.Builders.IQueryBuilder.Build(Lucene.QueryParsers.Flexible.Core.Nodes.IQueryNode queryNode)
    {
        return Build(queryNode);
    }
}
