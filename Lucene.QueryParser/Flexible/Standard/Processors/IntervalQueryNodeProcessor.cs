using Lucene.Analysis;
using Lucene.QueryParsers.Flexible.Core;
using Lucene.QueryParsers.Flexible.Core.Config;
using Lucene.QueryParsers.Flexible.Core.Messages;
using Lucene.QueryParsers.Flexible.Core.Nodes;
using Lucene.QueryParsers.Flexible.Core.Processors;
using Lucene.QueryParsers.Flexible.Messages;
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
/// This processor makes sure that <c>ConfigurationKeys.ANALYZER</c> is defined in the <see cref="QueryConfigHandler"/> and injects this analyzer into <c>Lucene.QueryParsers.Flexible.Standard.Nodes.IntervalQueryNode</c>s.
/// </summary>
/// <remarks>See <c>ConfigurationKeys.ANALYZER</c></remarks>
public class IntervalQueryNodeProcessor : QueryNodeProcessorImpl
{
    private Analyzer analyzer;
    public override IQueryNode Process(IQueryNode queryTree)
    {
        this.analyzer = GetQueryConfigHandler()[ConfigurationKeys.ANALYZER];
        return base.Process(queryTree);
    }

    protected override IQueryNode PreProcessNode(IQueryNode node)
    {
        if (node is IntervalQueryNode intervalQueryNode)
        {
            if (this.analyzer == null)
            {
                throw new QueryNodeException(new MessageImpl(QueryParserMessages.ANALYZER_REQUIRED, intervalQueryNode.ToString()));
            }

            intervalQueryNode.SetAnalyzer(this.analyzer);
        }

        return node;
    }

    protected override IQueryNode PostProcessNode(IQueryNode node)
    {
        return node;
    }

    protected override IList<IQueryNode> SetChildrenOrder(IList<IQueryNode> children)
    {
        return children;
    }
}
