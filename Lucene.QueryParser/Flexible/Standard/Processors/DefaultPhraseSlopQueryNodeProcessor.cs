using Lucene.Queryparser.Flexible.Core;
using Lucene.Queryparser.Flexible.Core.Config;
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
