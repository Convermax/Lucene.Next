using Lucene.QueryParsers.Flexible.Core.Nodes;
using Lucene.QueryParsers.Flexible.Standard.Nodes;
using Lucene.QueryParsers.Flexible.Standard.Processors;
using Lucene.Search;
using StringUtils = Lucene.QueryParsers.Flexible.Core.Util.StringUtils;

namespace Lucene.QueryParsers.Flexible.Standard.Builders;

/// <summary>
/// Builds a <see cref="TermRangeQuery"/> object from a <see cref="TermRangeQueryNode"/> object.
/// </summary>
public class TermRangeQueryNodeBuilder : IStandardQueryBuilder
{
    public TermRangeQueryNodeBuilder()
    {
    }

    public virtual TermRangeQuery Build(IQueryNode queryNode)
    {
        TermRangeQueryNode rangeNode = (TermRangeQueryNode)(queryNode);
        FieldQueryNode upper = rangeNode.UpperBound;
        FieldQueryNode lower = rangeNode.LowerBound;
        string field = StringUtils.ToString(rangeNode.Field);
        string lowerText = lower.TextAsString;
        string upperText = upper.TextAsString;
        if (lowerText.Length == 0)
        {
            lowerText = null;
        }

        if (upperText.Length == 0)
        {
            upperText = null;
        }

        RewriteMethod method = (RewriteMethod)(queryNode.GetTag(MultiTermRewriteMethodProcessor.TagId));
        if (method == null)
        {
            method = MultiTermQuery.ConstantScoreBlendedRewrite;
        }

        return TermRangeQuery.NewStringRange(field, lowerText, upperText, rangeNode.IsLowerInclusive, rangeNode.IsUpperInclusive, method);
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
