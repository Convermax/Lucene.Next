using Lucene.Queries.Spans;
using Lucene.QueryParsers.Flexible.Core.Builders;
using Lucene.QueryParsers.Flexible.Core.Nodes;
using Lucene.QueryParsers.Flexible.Standard.Builders;
using Lucene.Search;

namespace Lucene.QueryParsers.Flexible.Spans;

public class SpansQueryTreeBuilder : QueryTreeBuilder, IStandardQueryBuilder
{
    public SpansQueryTreeBuilder()
    {
        SetBuilder(typeof(BooleanQueryNode), new SpanOrQueryNodeBuilder());
        SetBuilder(typeof(FieldQueryNode), new SpanTermQueryNodeBuilder());
    }

    public override SpanQuery Build(IQueryNode queryTree)
    {
        return (SpanQuery)(base.Build(queryTree));
    }

    Query IStandardQueryBuilder.Build(IQueryNode queryNode)
    {
        return Build(queryNode);
    }
}
