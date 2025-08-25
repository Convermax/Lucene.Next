using Lucene.Index;
using Lucene.Queryparser.Flexible.Core;
using Lucene.Queryparser.Flexible.Core.Builders;
using Lucene.Queryparser.Flexible.Core.Nodes;
using Lucene.Queryparser.Flexible.Standard.Nodes;
using Lucene.Search;
using J2N;
using J2N.IO;
using J2N.Collections;
using J2N.Numerics;
using J2N.Text;
using J2N.Threading.Atomic;
using J2N.Threading;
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
using Xunit;
using Xunit.Abstractions;

namespace Lucene.Queryparser.Flexible.Standard.Builders;
public class MultiPhraseQueryNodeBuilder : StandardQueryBuilder
{
    public MultiPhraseQueryNodeBuilder()
    {
    }

    public virtual MultiPhraseQuery Build(QueryNode queryNode)
    {
        MultiPhraseQueryNode phraseNode = (MultiPhraseQueryNode)(queryNode);
        MultiPhraseQuery.Builder phraseQueryBuilder = new MultiPhraseQuery.Builder();
        IList<QueryNode> children = phraseNode.GetChildren();
        if (children != null)
        {
            TreeMap<int, IList<Term>> positionTermMap = new TreeMap();
            foreach (QueryNode child in children)
            {
                FieldQueryNode termNode = (FieldQueryNode)(child);
                TermQuery termQuery = (TermQuery)(termNode.GetTag(QueryTreeBuilder.QUERY_TREE_BUILDER_TAGID));
                IList<Term> termList = positionTermMap[termNode.GetPositionIncrement()];
                if (termList == null)
                {
                    termList = new LinkedList();
                    positionTermMap.Put(termNode.GetPositionIncrement(), termList);
                }

                termList.Add(termQuery.GetTerm());
            }

            foreach (KeyValuePair<int, IList<Term>> entry in positionTermMap.EntrySet())
            {
                IList<Term> termList = entry.GetValue();
                phraseQueryBuilder.Add(termList.ToArray(new Term[termList.Count]), entry.GetKey());
            }
        }

        return phraseQueryBuilder.Build();
    }

    Lucene.Search.Query Lucene.Queryparser.Flexible.Standard.Builders.StandardQueryBuilder.Build(Lucene.Queryparser.Flexible.Core.Nodes.QueryNode queryNode)
    {
        return Build(queryNode);
    }

    object Lucene.Queryparser.Flexible.Core.Builders.QueryBuilder.Build(Lucene.Queryparser.Flexible.Core.Nodes.QueryNode queryNode)
    {
        return Build(queryNode);
    }
}