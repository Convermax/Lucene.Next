using Lucene.Index;
using Lucene.QueryParsers.Flexible.Core.Builders;
using Lucene.QueryParsers.Flexible.Core.Nodes;
using Lucene.QueryParsers.Flexible.Standard.Nodes;
using Lucene.Search;

namespace Lucene.QueryParsers.Flexible.Standard.Builders;

/// <summary>
/// Builds a <see cref="MultiPhraseQuery"/> object from a <see cref="MultiPhraseQueryNode"/> object.
/// </summary>
public class MultiPhraseQueryNodeBuilder : IStandardQueryBuilder
{
    public MultiPhraseQueryNodeBuilder()
    {
    }

    public virtual MultiPhraseQuery Build(IQueryNode queryNode)
    {
        MultiPhraseQueryNode phraseNode = (MultiPhraseQueryNode)(queryNode);
        MultiPhraseQuery.Builder phraseQueryBuilder = new MultiPhraseQuery.Builder();
        IList<IQueryNode> children = phraseNode.GetChildren();
        if (children != null)
        {
            TreeMap<int, IList<Term>> positionTermMap = new TreeMap<int, IList<Term>>();
            foreach (IQueryNode child in children)
            {
                FieldQueryNode termNode = (FieldQueryNode)(child);
                TermQuery termQuery = (TermQuery)(termNode.GetTag(QueryTreeBuilder.QueryTreeBuilderTagid));
                IList<Term> termList = positionTermMap.ComputeIfAbsent(termNode.PositionIncrement, _ => new List<Term>());
                termList.Add(termQuery.Term);
            }

            foreach (KeyValuePair<int, IList<Term>> entry in positionTermMap)
            {
                IList<Term> termList = entry.Value;
                phraseQueryBuilder.Add(termList.ToArray(), entry.Key);
            }
        }

        return phraseQueryBuilder.Build();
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
