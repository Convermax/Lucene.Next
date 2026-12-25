using Lucene.QueryParsers.Flexible.Core.Builders;
using Lucene.QueryParsers.Flexible.Core.Nodes;
using Lucene.QueryParsers.Flexible.Standard.Nodes;
using Lucene.Search;

namespace Lucene.QueryParsers.Flexible.Standard.Builders;

/// <summary>
/// Builds a <see cref="BooleanQuery"/> from a <see cref="MinShouldMatchNode"/>.
/// </summary>
public class MinShouldMatchNodeBuilder : IQueryBuilder
{
    public virtual Query Build(IQueryNode queryNode)
    {
        MinShouldMatchNode mmNode = (MinShouldMatchNode)(queryNode);
        IList<IQueryNode> children = queryNode.GetChildren();
        if (children.Count != 1)
        {
            throw new Exception("Unexpected number of node children: " + children.Count);
        }

        Query q = (Query)(mmNode.GroupQueryNode.GetTag(QueryTreeBuilder.QueryTreeBuilderTagid));
        BooleanQuery booleanQuery = (BooleanQuery)(q);
        BooleanQuery.Builder builder = new BooleanQuery.Builder();
        builder.SetMinimumNumberShouldMatch(mmNode.MinShouldMatch);
        foreach (BooleanClause clause in booleanQuery.Clauses)
        {
            builder.Add(clause);
        }
        return builder.Build();
    }

    object Lucene.QueryParsers.Flexible.Core.Builders.IQueryBuilder.Build(Lucene.QueryParsers.Flexible.Core.Nodes.IQueryNode queryNode)
    {
        return Build(queryNode);
    }
}
