using Lucene.Analysis;
using Lucene.QueryParsers.Flexible.Core;
using Lucene.QueryParsers.Flexible.Core.Nodes;
using Lucene.QueryParsers.Flexible.Core.Processors;
using static Lucene.QueryParsers.Flexible.Standard.Config.StandardQueryConfigHandler;
using Lucene.QueryParsers.Flexible.Standard.Nodes;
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

namespace Lucene.QueryParsers.Flexible.Standard.Processors;

/// <summary>
/// Processor for Regexp queries.
/// </summary>
public class RegexpQueryNodeProcessor : QueryNodeProcessorImpl
{
    protected override IQueryNode PreProcessNode(IQueryNode node)
    {
        return node;
    }

    protected override IQueryNode PostProcessNode(IQueryNode node)
    {
        if (node is RegexpQueryNode regexpNode)
        {
            Analyzer analyzer = GetQueryConfigHandler()[ConfigurationKeys.ANALYZER];
            if (analyzer != null)
            {
                string text = regexpNode.GetText().ToString();
                // because we call utf8ToString, this will only work with the default
                // TermToBytesRefAttribute
                text = analyzer.Normalize(regexpNode.GetFieldAsString(), text).Utf8ToString();
                regexpNode.SetText(text);
            }
        }

        return node;
    }

    protected override IList<IQueryNode> SetChildrenOrder(IList<IQueryNode> children)
    {
        return children;
    }
}
