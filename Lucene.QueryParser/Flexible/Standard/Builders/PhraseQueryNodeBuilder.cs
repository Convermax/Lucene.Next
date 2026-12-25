using Lucene.QueryParsers.Flexible.Core;
using Lucene.QueryParsers.Flexible.Core.Builders;
using Lucene.QueryParsers.Flexible.Core.Nodes;
using Lucene.Search;
using System;
using System.Collections.Generic;
using System.Numerics;
using System.Net;
using System.Collections.ObjectModel;
using System.Collections.Concurrent;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Diagnostics;

namespace Lucene.QueryParsers.Flexible.Standard.Builders;

/// <summary>
/// Builds a <see cref="PhraseQuery"/> object from a <see cref="TokenizedPhraseQueryNode"/> object.
/// </summary>
public class PhraseQueryNodeBuilder : IStandardQueryBuilder
{
    public PhraseQueryNodeBuilder()
    {
    }

    public virtual Query Build(IQueryNode queryNode)
    {
        TokenizedPhraseQueryNode phraseNode = (TokenizedPhraseQueryNode)(queryNode);
        PhraseQuery.Builder builder = new PhraseQuery.Builder();
        IList<IQueryNode> children = phraseNode.GetChildren();
        if (children != null)
        {
            foreach (IQueryNode child in children)
            {
                TermQuery termQuery = (TermQuery)(child.GetTag(QueryTreeBuilder.QUERY_TREE_BUILDER_TAGID));
                FieldQueryNode termNode = (FieldQueryNode)(child);
                builder.Add(termQuery.GetTerm(), termNode.GetPositionIncrement());
            }
        }

        return builder.Build();
    }

    object Lucene.QueryParsers.Flexible.Core.Builders.IQueryBuilder.Build(Lucene.QueryParsers.Flexible.Core.Nodes.IQueryNode queryNode)
    {
        return Build(queryNode);
    }
}
