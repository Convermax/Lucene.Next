using Lucene.Queryparser.Flexible.Core;
using Lucene.Queryparser.Flexible.Core.Messages;
using Lucene.Queryparser.Flexible.Core.Nodes;
using Lucene.Queryparser.Flexible.Messages;
using Lucene.Queryparser.Flexible.Standard.Parser;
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

public class MatchAllDocsQueryNodeBuilder : StandardQueryBuilder
{
    public MatchAllDocsQueryNodeBuilder()
    {
    }

    public virtual MatchAllDocsQuery Build(QueryNode queryNode)
    {
        // validates node
        if (!(queryNode is MatchAllDocsQueryNode))
        {
            throw new QueryNodeException(new MessageImpl(QueryParserMessages.LUCENE_QUERY_CONVERSION_ERROR, queryNode.ToQueryString(new EscapeQuerySyntaxImpl()), queryNode.GetType().GetName()));
        }

        return MatchAllDocsQuery.INSTANCE;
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
