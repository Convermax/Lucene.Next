using Lucene.Index;
using Lucene.Queries.Spans;
using Lucene.QueryParsers.Flexible.Core.Builders;
using Lucene.QueryParsers.Flexible.Core.Nodes;
using Lucene.QueryParsers.Flexible.Standard.Builders;
using Lucene.Search;

namespace Lucene.QueryParsers.Flexible.Spans;

public class SpanTermQueryNodeBuilder : IStandardQueryBuilder
{
    public virtual SpanTermQuery Build(IQueryNode node)
    {
        FieldQueryNode fieldQueryNode = (FieldQueryNode)(node);
        return new SpanTermQuery(new Term(fieldQueryNode.FieldAsString, fieldQueryNode.TextAsString));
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
