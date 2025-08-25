using Lucene.Queryparser.Flexible.Core;
using Lucene.Queryparser.Flexible.Core.Builders;
using Lucene.Queryparser.Flexible.Core.Nodes;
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
public class SlopQueryNodeBuilder : StandardQueryBuilder
{
    public SlopQueryNodeBuilder()
    {
    }

    public virtual Query Build(QueryNode queryNode)
    {
        SlopQueryNode phraseSlopNode = (SlopQueryNode)(queryNode);
        Query query = (Query)(phraseSlopNode.GetChild().GetTag(QueryTreeBuilder.QUERY_TREE_BUILDER_TAGID));
        if (query is PhraseQuery)
        {
            PhraseQuery.Builder builder = new PhraseQuery.Builder();
            builder.SetSlop(phraseSlopNode.GetValue());
            PhraseQuery pq = (PhraseQuery)(query);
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

    object Lucene.Queryparser.Flexible.Core.Builders.QueryBuilder.Build(Lucene.Queryparser.Flexible.Core.Nodes.QueryNode queryNode)
    {
        return Build(queryNode);
    }
}