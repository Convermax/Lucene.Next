using Lucene.QueryParsers.Flexible.Core;
using Lucene.QueryParsers.Flexible.Core.Messages;
using Lucene.QueryParsers.Flexible.Core.Nodes;
using Lucene.QueryParsers.Flexible.Messages;
using Lucene.QueryParsers.Flexible.Standard.Parser;
using Lucene.Search;

namespace Lucene.QueryParsers.Flexible.Standard.Builders;

/// <summary>
/// Builds a <see cref="MatchAllDocsQuery"/> object from a <see cref="MatchAllDocsQueryNode"/> object.
/// </summary>
public class MatchAllDocsQueryNodeBuilder : IStandardQueryBuilder
{
    public MatchAllDocsQueryNodeBuilder()
    {
    }

    public virtual MatchAllDocsQuery Build(IQueryNode queryNode)
    {
        // validates node
        if (!(queryNode is MatchAllDocsQueryNode))
        {
            throw new QueryNodeException(new MessageImpl(QueryParserMessages.LuceneQueryConversionError, queryNode.ToQueryString(new EscapeQuerySyntaxImpl()), queryNode.GetType().GetName()));
        }

        return MatchAllDocsQuery.Instance;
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
