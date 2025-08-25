using Lucene.Index;
using Lucene.Queryparser.Flexible.Core;
using Lucene.Queryparser.Flexible.Core.Nodes;
using Lucene.Queryparser.Flexible.Standard.Nodes;
using Lucene.Queryparser.Flexible.Standard.Processors;
using Lucene.Search;
using Lucene.Util.Automaton;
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
public class RegexpQueryNodeBuilder : StandardQueryBuilder
{
    public RegexpQueryNodeBuilder()
    {
    }

    public virtual RegexpQuery Build(QueryNode queryNode)
    {
        RegexpQueryNode regexpNode = (RegexpQueryNode)(queryNode);
        MultiTermQuery.RewriteMethod method = (MultiTermQuery.RewriteMethod)(queryNode.GetTag(MultiTermRewriteMethodProcessor.TAG_ID));
        if (method == null)
        {
            method = MultiTermQuery.CONSTANT_SCORE_BLENDED_REWRITE;
        }

        // TODO: make the maxStates configurable w/ a reasonable default (QueryParserBase uses 10000)
        return new RegexpQuery(new Term(regexpNode.GetFieldAsString(), regexpNode.TextToBytesRef()), RegExp.ALL, 0, ((name) => null), Operations.DEFAULT_DETERMINIZE_WORK_LIMIT, method);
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