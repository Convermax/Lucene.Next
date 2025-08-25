using Lucene.Analysis;
using Lucene.Queryparser.Flexible.Core;
using Lucene.Queryparser.Flexible.Core.Nodes;
using Lucene.Queryparser.Flexible.Core.Processors;
using static Lucene.Queryparser.Flexible.Standard.Config.StandardQueryConfigHandler;
using Lucene.Queryparser.Flexible.Standard.Nodes;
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
public class RegexpQueryNodeProcessor : QueryNodeProcessorImpl
{
    protected override QueryNode PreProcessNode(QueryNode node)
    {
        return node;
    }

    protected override QueryNode PostProcessNode(QueryNode node)
    {
        if (node is RegexpQueryNode)
        {
            RegexpQueryNode regexpNode = (RegexpQueryNode)(node);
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

    protected override IList<QueryNode> SetChildrenOrder(IList<QueryNode> children)
    {
        return children;
    }
}