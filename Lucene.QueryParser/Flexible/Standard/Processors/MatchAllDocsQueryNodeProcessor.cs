using Lucene.QueryParsers.Flexible.Core;
using Lucene.QueryParsers.Flexible.Core.Nodes;
using Lucene.QueryParsers.Flexible.Core.Processors;
using Lucene.QueryParsers.Flexible.Standard.Nodes;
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
/// This processor converts every <see cref="WildcardQueryNode"/> that is "*:*" to <see cref="MatchAllDocsQueryNode"/>.
/// </summary>
/// <seealso cref="MatchAllDocsQueryNode"/>
/// <seealso cref="MatchAllDocsQuery"/>
public class MatchAllDocsQueryNodeProcessor : QueryNodeProcessorImpl
{
    public MatchAllDocsQueryNodeProcessor()
    {
    }

    protected override IQueryNode PostProcessNode(IQueryNode node)
    {
        if (node is FieldQueryNode fqn)
        {
            if (fqn.GetField().ToString().Equals("*") && fqn.GetText().ToString().Equals("*"))
            {
                return new MatchAllDocsQueryNode();
            }
        }

        return node;
    }

    protected override IQueryNode PreProcessNode(IQueryNode node)
    {
        return node;
    }

    protected override IList<IQueryNode> SetChildrenOrder(IList<IQueryNode> children)
    {
        return children;
    }
}
