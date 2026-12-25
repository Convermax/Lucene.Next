using Lucene.Queries.Spans;
using Lucene.QueryParsers.Flexible.Core.Builders;
using Lucene.QueryParsers.Flexible.Core.Nodes;
using Lucene.QueryParsers.Flexible.Standard.Builders;
using Lucene.Search;

namespace Lucene.QueryParsers.Flexible.Spans;

public class SpanOrQueryNodeBuilder : IStandardQueryBuilder
{
    public virtual SpanOrQuery Build(IQueryNode node)
    {
        // validates node
        BooleanQueryNode booleanNode = (BooleanQueryNode)(node);
        IList<IQueryNode> children = booleanNode.GetChildren();
        SpanQuery[] spanQueries = new SpanQuery[children.Count];
        int i = 0;
        foreach (IQueryNode child in children)
        {
            spanQueries[i++] = (SpanQuery)(child.GetTag(QueryTreeBuilder.QueryTreeBuilderTagid));
        }

        return new SpanOrQuery(spanQueries);
    }

    Query IStandardQueryBuilder.Build(IQueryNode queryNode)
    {
        return Build(queryNode);
    }

    object IQueryBuilder.Build(IQueryNode queryNode)
    {
        return Build(queryNode);
    }
}
