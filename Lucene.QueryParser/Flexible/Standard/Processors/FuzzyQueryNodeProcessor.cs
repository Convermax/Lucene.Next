using Lucene.Analysis;
using Lucene.QueryParsers.Flexible.Core;
using Lucene.QueryParsers.Flexible.Core.Config;
using Lucene.QueryParsers.Flexible.Core.Nodes;
using Lucene.QueryParsers.Flexible.Core.Processors;
using Lucene.QueryParsers.Flexible.Standard.Config;
using static Lucene.QueryParsers.Flexible.Standard.Config.StandardQueryConfigHandler;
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

namespace Lucene.QueryParsers.Flexible.Standard.Processors;

/// <summary>
/// This processor iterates the query node tree looking for every <see cref="FuzzyQueryNode"/>, when this
/// kind of node is found, it checks on the query configuration for <c>ConfigurationKeys.FUZZY_CONFIG</c>, gets the fuzzy prefix length and default similarity from it and
/// set to the fuzzy node. For more information about fuzzy prefix length check: <see cref="FuzzyQuery"/>.
/// </summary>
/// <remarks>See <c>ConfigurationKeys.FUZZY_CONFIG</c></remarks>
/// <seealso cref="FuzzyQuery"/>
/// <seealso cref="FuzzyQueryNode"/>
public class FuzzyQueryNodeProcessor : QueryNodeProcessorImpl
{
    protected override IQueryNode PostProcessNode(IQueryNode node)
    {
        return node;
    }

    protected override IQueryNode PreProcessNode(IQueryNode node)
    {
        if (node is FuzzyQueryNode fuzzyNode)
        {
            QueryConfigHandler config = GetQueryConfigHandler();
            Analyzer analyzer = GetQueryConfigHandler()[ConfigurationKeys.ANALYZER];
            if (analyzer != null)
            {
                // because we call utf8ToString, this will only work with the default
                // TermToBytesRefAttribute
                string text = fuzzyNode.GetTextAsString();
                text = analyzer.Normalize(fuzzyNode.GetFieldAsString(), text).Utf8ToString();
                fuzzyNode.SetText(text);
            }

            FuzzyConfig fuzzyConfig = null;
            if ((fuzzyConfig = config[ConfigurationKeys.FUZZY_CONFIG]) != null)
            {
                fuzzyNode.SetPrefixLength(fuzzyConfig.GetPrefixLength());
                if (fuzzyNode.GetSimilarity() < 0)
                {
                    fuzzyNode.SetSimilarity(fuzzyConfig.GetMinSimilarity());
                }
            }
            else if (fuzzyNode.GetSimilarity() < 0)
            {
                throw new ArgumentException("No FUZZY_CONFIG set in the config");
            }
        }

        return node;
    }

    protected override IList<IQueryNode> SetChildrenOrder(IList<IQueryNode> children)
    {
        return children;
    }
}
