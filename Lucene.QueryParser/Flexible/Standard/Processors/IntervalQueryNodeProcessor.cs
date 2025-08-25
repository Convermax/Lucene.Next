using Lucene.Analysis;
using Lucene.Queryparser.Flexible.Core;
using Lucene.Queryparser.Flexible.Core.Config;
using Lucene.Queryparser.Flexible.Core.Messages;
using Lucene.Queryparser.Flexible.Core.Nodes;
using Lucene.Queryparser.Flexible.Core.Processors;
using Lucene.Queryparser.Flexible.Messages;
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
public class IntervalQueryNodeProcessor : QueryNodeProcessorImpl
{
    private Analyzer analyzer;
    public override QueryNode Process(QueryNode queryTree)
    {
        this.analyzer = GetQueryConfigHandler()[ConfigurationKeys.ANALYZER];
        return base.Process(queryTree);
    }

    protected override QueryNode PreProcessNode(QueryNode node)
    {
        if (node is IntervalQueryNode)
        {
            var intervalQueryNode = (IntervalQueryNode)(node);
            if (this.analyzer == null)
            {
                throw new QueryNodeException(new MessageImpl(QueryParserMessages.ANALYZER_REQUIRED, intervalQueryNode.ToString()));
            }

            intervalQueryNode.SetAnalyzer(this.analyzer);
        }

        return node;
    }

    protected override QueryNode PostProcessNode(QueryNode node)
    {
        return node;
    }

    protected override IList<QueryNode> SetChildrenOrder(IList<QueryNode> children)
    {
        return children;
    }
}