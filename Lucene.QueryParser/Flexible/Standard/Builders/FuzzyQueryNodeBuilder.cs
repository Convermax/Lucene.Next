using Lucene.Index;
using Lucene.Queryparser.Flexible.Core;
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

public class FuzzyQueryNodeBuilder : StandardQueryBuilder
{
    public FuzzyQueryNodeBuilder()
    {
    }

    public virtual FuzzyQuery Build(QueryNode queryNode)
    {
        FuzzyQueryNode fuzzyNode = (FuzzyQueryNode)(queryNode);
        string text = fuzzyNode.GetTextAsString();
        int numEdits = FuzzyQuery.FloatToEdits(fuzzyNode.GetSimilarity(), text.CodePointCount(0, text.Length()));
        return new FuzzyQuery(new Term(fuzzyNode.GetFieldAsString(), fuzzyNode.GetTextAsString()), numEdits, fuzzyNode.GetPrefixLength());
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
