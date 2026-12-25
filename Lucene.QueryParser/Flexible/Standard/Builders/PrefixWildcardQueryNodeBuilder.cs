using Lucene.Index;
using Lucene.QueryParsers.Flexible.Core.Nodes;
using Lucene.QueryParsers.Flexible.Standard.Nodes;
using Lucene.QueryParsers.Flexible.Standard.Processors;
using Lucene.Search;

namespace Lucene.QueryParsers.Flexible.Standard.Builders;

/// <summary>
/// Builds a <see cref="PrefixQuery"/> object from a <see cref="PrefixWildcardQueryNode"/> object.
/// </summary>
public class PrefixWildcardQueryNodeBuilder : IStandardQueryBuilder
{
    public PrefixWildcardQueryNodeBuilder()
    {
    }

    public virtual PrefixQuery Build(IQueryNode queryNode)
    {
        PrefixWildcardQueryNode wildcardNode = (PrefixWildcardQueryNode)(queryNode);
        RewriteMethod method = (RewriteMethod)(queryNode.GetTag(MultiTermRewriteMethodProcessor.TagId));
        if (method == null)
        {
            method = MultiTermQuery.ConstantScoreBlendedRewrite;
        }

        string text = wildcardNode.Text.Subsequence(0, wildcardNode.Text.Length - 1).ToString();
        return new PrefixQuery(new Term(wildcardNode.FieldAsString, text), method);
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
