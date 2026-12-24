using Lucene.Index;
using Lucene.QueryParsers.Flexible.Core;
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
/// Builds a <see cref="TermQuery"/> object from a <see cref="FieldQueryNode"/> object.
/// </summary>
public class FieldQueryNodeBuilder : StandardQueryBuilder
{
    public FieldQueryNodeBuilder()
    {
    }

    public virtual TermQuery Build(QueryNode queryNode)
    {
        FieldQueryNode fieldNode = (FieldQueryNode)(queryNode);
        return new TermQuery(new Term(fieldNode.GetFieldAsString(), fieldNode.GetTextAsString()));
    }

    Lucene.Search.Query Lucene.QueryParsers.Flexible.Standard.Builders.StandardQueryBuilder.Build(Lucene.QueryParsers.Flexible.Core.Nodes.QueryNode queryNode)
    {
        return Build(queryNode);
    }

    object Lucene.QueryParsers.Flexible.Core.Builders.QueryBuilder.Build(Lucene.QueryParsers.Flexible.Core.Nodes.QueryNode queryNode)
    {
        return Build(queryNode);
    }
}
