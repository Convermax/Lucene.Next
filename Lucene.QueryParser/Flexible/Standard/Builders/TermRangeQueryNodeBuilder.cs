using Lucene.Queryparser.Flexible.Core;
using Lucene.Queryparser.Flexible.Core.Nodes;
using Lucene.Queryparser.Flexible.Core.Util;
using Lucene.Queryparser.Flexible.Standard.Nodes;
using Lucene.Queryparser.Flexible.Standard.Processors;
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

public class TermRangeQueryNodeBuilder : StandardQueryBuilder
{
    public TermRangeQueryNodeBuilder()
    {
    }

    public virtual TermRangeQuery Build(QueryNode queryNode)
    {
        TermRangeQueryNode rangeNode = (TermRangeQueryNode)(queryNode);
        FieldQueryNode upper = rangeNode.GetUpperBound();
        FieldQueryNode lower = rangeNode.GetLowerBound();
        string field = StringUtils.ToString(rangeNode.GetField());
        string lowerText = lower.GetTextAsString();
        string upperText = upper.GetTextAsString();
        if (lowerText.Length() == 0)
        {
            lowerText = null;
        }

        if (upperText.Length() == 0)
        {
            upperText = null;
        }

        MultiTermQuery.RewriteMethod method = (MultiTermQuery.RewriteMethod)(queryNode.GetTag(MultiTermRewriteMethodProcessor.TAG_ID));
        if (method == null)
        {
            method = MultiTermQuery.CONSTANT_SCORE_BLENDED_REWRITE;
        }

        return TermRangeQuery.NewStringRange(field, lowerText, upperText, rangeNode.IsLowerInclusive(), rangeNode.IsUpperInclusive(), method);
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
