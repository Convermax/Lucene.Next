using Lucene.Index;
using Lucene.QueryParsers.Flexible.Core;
using Lucene.QueryParsers.Flexible.Core.Builders;
using Lucene.QueryParsers.Flexible.Core.Nodes;
using Lucene.QueryParsers.Flexible.Standard.Nodes;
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
            TreeMap<int, IList<Term>> positionTermMap = new TreeMap();
            foreach (IQueryNode child in children)
            {
                FieldQueryNode termNode = (FieldQueryNode)(child);
                TermQuery termQuery = (TermQuery)(termNode.GetTag(QueryTreeBuilder.QUERY_TREE_BUILDER_TAGID));
                IList<Term> termList = positionTermMap.ComputeIfAbsent(termNode.GetPositionIncrement(), ((_) => new List()));
                termList.Add(termQuery.GetTerm());
            }

            foreach (KeyValuePair<int, IList<Term>> entry in positionTermMap.EntrySet())
            {
                IList<Term> termList = entry.GetValue();
                phraseQueryBuilder.Add(termList.ToArray<Term[]>(), entry.GetKey());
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
