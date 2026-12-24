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

public class BoostQueryNodeBuilder : StandardQueryBuilder
{
    public BoostQueryNodeBuilder()
    {
    }

    public virtual Query Build(QueryNode queryNode)
    {
        BoostQueryNode boostNode = (BoostQueryNode)(queryNode);
        QueryNode child = boostNode.GetChild();
        if (child == null)
        {
            return null;
        }

        Query query = (Query)(child.GetTag(QueryTreeBuilder.QUERY_TREE_BUILDER_TAGID));
        return new BoostQuery(query, boostNode.GetValue());
    }

    object Lucene.Queryparser.Flexible.Core.Builders.QueryBuilder.Build(Lucene.Queryparser.Flexible.Core.Nodes.QueryNode queryNode)
    {
        return Build(queryNode);
    }
}
