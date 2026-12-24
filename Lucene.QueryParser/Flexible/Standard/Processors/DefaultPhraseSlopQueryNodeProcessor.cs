using Lucene.QueryParsers.Flexible.Core;
using Lucene.QueryParsers.Flexible.Core.Config;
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

public class DefaultPhraseSlopQueryNodeProcessor : QueryNodeProcessorImpl
{
    private bool processChildren = true;
    private int defaultPhraseSlop;
    public DefaultPhraseSlopQueryNodeProcessor()
    {
    }

    public override QueryNode Process(QueryNode queryTree)
    {
        QueryConfigHandler queryConfig = GetQueryConfigHandler();
        if (queryConfig != null)
        {
            int defaultPhraseSlop = queryConfig[ConfigurationKeys.PHRASE_SLOP];
            if (defaultPhraseSlop != null)
            {
                this.defaultPhraseSlop = defaultPhraseSlop;
                return base.Process(queryTree);
            }
        }

        return queryTree;
    }

    protected override QueryNode PostProcessNode(QueryNode node)
    {
        if (node is TokenizedPhraseQueryNode || node is MultiPhraseQueryNode)
        {
            return new SlopQueryNode(node, this.defaultPhraseSlop);
        }

        return node;
    }

    protected override QueryNode PreProcessNode(QueryNode node)
    {
        if (node is SlopQueryNode)
        {
            this.processChildren = false;
        }

        return node;
    }

    protected override void ProcessChildren(QueryNode queryTree)
    {
        if (this.processChildren)
        {
            base.ProcessChildren(queryTree);
        }
        else
        {
            this.processChildren = true;
        }
    }

    protected override IList<QueryNode> SetChildrenOrder(IList<QueryNode> children)
    {
        return children;
    }
}
