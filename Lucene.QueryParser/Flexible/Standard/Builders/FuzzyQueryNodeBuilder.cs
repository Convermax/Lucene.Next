using Lucene.Index;
using Lucene.QueryParsers.Flexible.Core.Nodes;
using Lucene.Search;

namespace Lucene.QueryParsers.Flexible.Standard.Builders;

/// <summary>
/// Builds a <see cref="FuzzyQuery"/> object from a <see cref="FuzzyQueryNode"/> object.
/// </summary>
public class FuzzyQueryNodeBuilder : IStandardQueryBuilder
{
    public FuzzyQueryNodeBuilder()
    {
    }

    public virtual FuzzyQuery Build(IQueryNode queryNode)
    {
        FuzzyQueryNode fuzzyNode = (FuzzyQueryNode)(queryNode);
        string text = fuzzyNode.TextAsString;
        int numEdits = FuzzyQuery.FloatToEdits(fuzzyNode.Similarity, text.CodePointCount(0, text.Length));
        return new FuzzyQuery(new Term(fuzzyNode.FieldAsString, fuzzyNode.TextAsString), numEdits, fuzzyNode.PrefixLength);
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
