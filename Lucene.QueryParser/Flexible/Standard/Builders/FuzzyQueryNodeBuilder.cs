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
/// Builds a <see cref="FuzzyQuery"/> object from a <see cref="FuzzyQueryNode"/> object.
/// </summary>
public class FuzzyQueryNodeBuilder : IStandardQueryBuilder
{
    public FuzzyQueryNodeBuilder()
    {
    }

    public virtual FuzzyQuery Build(IQueryNode queryNode)
    {
        FuzzyQueryNode fuzzyNode = (FuzzyQueryNode)(queryNode);
        string text = fuzzyNode.GetTextAsString();
        int numEdits = FuzzyQuery.FloatToEdits(fuzzyNode.GetSimilarity(), text.CodePointCount(0, text.Length()));
        return new FuzzyQuery(new Term(fuzzyNode.GetFieldAsString(), fuzzyNode.GetTextAsString()), numEdits, fuzzyNode.GetPrefixLength());
    }

    Lucene.Search.Query Lucene.QueryParsers.Flexible.Standard.Builders.IStandardQueryBuilder.Build(Lucene.QueryParsers.Flexible.Core.Nodes.IQueryNode queryNode)
    {
        return Build(queryNode);
    }

    object Lucene.QueryParsers.Flexible.Core.Builders.IQueryBuilder.Build(Lucene.QueryParsers.Flexible.Core.Nodes.IQueryNode queryNode)
    {
        return Build(queryNode);
    }
}
