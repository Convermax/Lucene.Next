using Lucene.Analysis;
using Lucene.Queryparser.Flexible.Core;
using Lucene.Queryparser.Flexible.Core.Config;
using Lucene.Queryparser.Flexible.Core.Nodes;
using Lucene.Queryparser.Flexible.Core.Processors;
using Lucene.Queryparser.Flexible.Standard.Config;
using static Lucene.Queryparser.Flexible.Standard.Config.StandardQueryConfigHandler;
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

namespace Lucene.Queryparser.Flexible.Standard.Processors;
public class FuzzyQueryNodeProcessor : QueryNodeProcessorImpl
{
    protected override QueryNode PostProcessNode(QueryNode node)
    {
        return node;
    }

    protected override QueryNode PreProcessNode(QueryNode node)
    {
        if (node is FuzzyQueryNode)
        {
            FuzzyQueryNode fuzzyNode = (FuzzyQueryNode)(node);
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

    protected override IList<QueryNode> SetChildrenOrder(IList<QueryNode> children)
    {
        return children;
    }
}