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
/// This builder basically reads the <see cref="Query"/> object set on the <see cref="SlopQueryNode"/> child
/// using <c>QueryTreeBuilder.QUERY_TREE_BUILDER_TAGID</c> and applies the slop value defined in the
/// <see cref="SlopQueryNode"/>.
/// </summary>
public class SlopQueryNodeBuilder : IStandardQueryBuilder
{
    public SlopQueryNodeBuilder()
    {
    }

    public virtual Query Build(IQueryNode queryNode)
    {
        SlopQueryNode phraseSlopNode = (SlopQueryNode)(queryNode);
        Query query = (Query)(phraseSlopNode.GetChild().GetTag(QueryTreeBuilder.QUERY_TREE_BUILDER_TAGID));
        if (query is PhraseQuery pq)
        {
            PhraseQuery.Builder builder = new PhraseQuery.Builder();
            builder.SetSlop(phraseSlopNode.GetValue());
            org.apache.lucene.index.Term[] terms = pq.GetTerms();
            int[] positions = pq.GetPositions();
            for (int i = 0; i < terms.Length; ++i)
            {
                builder.Add(terms[i], positions[i]);
            }

            query = builder.Build();
        }
        else
        {
            MultiPhraseQuery mpq = (MultiPhraseQuery)(query);
            int slop = phraseSlopNode.GetValue();
            if (slop != mpq.GetSlop())
            {
                query = new MultiPhraseQuery.Builder(mpq).SetSlop(slop).Build();
            }
        }

        return query;
    }

    object Lucene.QueryParsers.Flexible.Core.Builders.IQueryBuilder.Build(Lucene.QueryParsers.Flexible.Core.Nodes.IQueryNode queryNode)
    {
        return Build(queryNode);
    }
}
