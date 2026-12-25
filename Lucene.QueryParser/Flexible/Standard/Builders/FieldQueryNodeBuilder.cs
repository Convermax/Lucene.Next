using Lucene.Index;
using Lucene.QueryParsers.Flexible.Core.Nodes;
using Lucene.Search;

namespace Lucene.QueryParsers.Flexible.Standard.Builders;

/// <summary>
/// Builds a <see cref="TermQuery"/> object from a <see cref="FieldQueryNode"/> object.
/// </summary>
public class FieldQueryNodeBuilder : IStandardQueryBuilder
{
    public FieldQueryNodeBuilder()
    {
    }

    public virtual TermQuery Build(IQueryNode queryNode)
    {
        FieldQueryNode fieldNode = (FieldQueryNode)(queryNode);
        return new TermQuery(new Term(fieldNode.FieldAsString, fieldNode.TextAsString));
    }

    Lucene.Search.Query Lucene.QueryParsers.Flexible.Standard.Builders.IStandardQueryBuilder.Build(Lucene.QueryParsers.Flexible.Core.Nodes.IQueryNode queryNode)
    {
        return Build(queryNode);
    }

    object Lucene.QueryParsers.Flexible.Core.Builders.IQueryBuilder.Build(Lucene.QueryParsers.Flexible.Core.Nodes.IQueryNode queryNode)
    {
        return Build(queryNode);
    }
}
