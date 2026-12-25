using Lucene.Index;
using Lucene.QueryParsers.Flexible.Core.Nodes;
using Lucene.QueryParsers.Flexible.Standard.Nodes;
using Lucene.QueryParsers.Flexible.Standard.Processors;
using Lucene.Search;
using Lucene.Util.Automaton;

namespace Lucene.QueryParsers.Flexible.Standard.Builders;

/// <summary>
/// Builds a <see cref="RegexpQuery"/> object from a <see cref="RegexpQueryNode"/> object.
/// </summary>
public class RegexpQueryNodeBuilder : IStandardQueryBuilder
{
    public RegexpQueryNodeBuilder()
    {
    }

    public virtual RegexpQuery Build(IQueryNode queryNode)
    {
        RegexpQueryNode regexpNode = (RegexpQueryNode)(queryNode);
        RewriteMethod method = (RewriteMethod)(queryNode.GetTag(MultiTermRewriteMethodProcessor.TagId));
        if (method == null)
        {
            method = MultiTermQuery.ConstantScoreBlendedRewrite;
        }

        return new RegexpQuery(new Term(regexpNode.FieldAsString, regexpNode.TextToBytesRef()), RegExp.All, 0, ((_) => null), method);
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
