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

/// <summary>
/// This processor verifies if <c>ConfigurationKeys.PHRASE_SLOP</c> is defined in the <see cref="QueryConfigHandler"/>. If it is, it looks for every <see cref="TokenizedPhraseQueryNode"/> and <see cref="MultiPhraseQueryNode"/> that does not have any <see cref="SlopQueryNode"/> applied to it and creates an
/// <see cref="SlopQueryNode"/> and apply to it. The new <see cref="SlopQueryNode"/> has the same slop value
/// defined in the configuration.
/// </summary>
/// <remarks>See <c>ConfigurationKeys.PHRASE_SLOP</c></remarks>
/// <seealso cref="SlopQueryNode"/>
public class DefaultPhraseSlopQueryNodeProcessor : QueryNodeProcessorImpl
{
    private bool processChildren = true;
    private int defaultPhraseSlop;
    public DefaultPhraseSlopQueryNodeProcessor()
    {
    }

    public override IQueryNode Process(IQueryNode queryTree)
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

    protected override IQueryNode PostProcessNode(IQueryNode node)
    {
        if (node is TokenizedPhraseQueryNode || node is MultiPhraseQueryNode)
        {
            return new SlopQueryNode(node, this.defaultPhraseSlop);
        }

        return node;
    }

    protected override IQueryNode PreProcessNode(IQueryNode node)
    {
        if (node is SlopQueryNode)
        {
            this.processChildren = false;
        }

        return node;
    }

    protected override void ProcessChildren(IQueryNode queryTree)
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

    protected override IList<IQueryNode> SetChildrenOrder(IList<IQueryNode> children)
    {
        return children;
    }
}
