using Lucene.QueryParsers.Flexible.Core;
using Lucene.QueryParsers.Flexible.Core.Nodes;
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

namespace Lucene.QueryParsers.Flexible.Core.Processors;

public class NoChildOptimizationQueryNodeProcessor : QueryNodeProcessorImpl
{
    public NoChildOptimizationQueryNodeProcessor()
    {
    }

    protected override QueryNode PostProcessNode(QueryNode node)
    {
        if (node is BooleanQueryNode || node is BoostQueryNode || node is TokenizedPhraseQueryNode || node is ModifierQueryNode)
        {
            IList<QueryNode> children = node.GetChildren();
            if (children != null && children.Count > 0)
            {
                foreach (QueryNode child in children)
                {
                    if (!(child is DeletedQueryNode))
                    {
                        return node;
                    }
                }
            }

            return new MatchNoDocsQueryNode();
        }

        return node;
    }

    protected override QueryNode PreProcessNode(QueryNode node)
    {
        return node;
    }

    protected override IList<QueryNode> SetChildrenOrder(IList<QueryNode> children)
    {
        return children;
    }
}
