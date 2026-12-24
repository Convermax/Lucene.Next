using Lucene.Queryparser.Flexible.Core;
using Lucene.Queryparser.Flexible.Core.Builders;
using Lucene.Queryparser.Flexible.Core.Nodes;
using Lucene.Queryparser.Flexible.Standard.Nodes;
using static Lucene.Search.BooleanClause;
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

public class SynonymQueryNodeBuilder : StandardQueryBuilder
{
    /// <summary>
    /// Sole constructor.
    /// </summary>
    public SynonymQueryNodeBuilder()
    {
    }

    public virtual Query Build(QueryNode queryNode)
    {
        // TODO: use SynonymQuery instead
        SynonymQueryNode node = (SynonymQueryNode)(queryNode);
        BooleanQuery.Builder builder = new BooleanQuery.Builder();
        foreach (QueryNode child in node.GetChildren())
        {
            object obj = child.GetTag(QueryTreeBuilder.QUERY_TREE_BUILDER_TAGID);
            if (obj != null)
            {
                Query query = (Query)(obj);
                builder.Add(query, Occur.SHOULD);
            }
        }

        return builder.Build();
    }

    object Lucene.Queryparser.Flexible.Core.Builders.QueryBuilder.Build(Lucene.Queryparser.Flexible.Core.Nodes.QueryNode queryNode)
    {
        return Build(queryNode);
    }
}
