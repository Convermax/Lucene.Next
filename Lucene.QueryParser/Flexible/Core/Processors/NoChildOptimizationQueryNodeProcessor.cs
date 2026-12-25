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

/// <summary>
/// <para>
/// A <see cref="NoChildOptimizationQueryNodeProcessor"/> removes every BooleanQueryNode, BoostQueryNode,
/// TokenizedPhraseQueryNode or ModifierQueryNode that do not have a valid children.
/// </para>
/// <para>
/// Example: When the children of these nodes are removed for any reason then the nodes may become
/// invalid.
/// </para>
/// </summary>
public class NoChildOptimizationQueryNodeProcessor : QueryNodeProcessorImpl
{
    public NoChildOptimizationQueryNodeProcessor()
    {
    }

    protected override IQueryNode PostProcessNode(IQueryNode node)
    {
        if (node is BooleanQueryNode || node is BoostQueryNode || node is TokenizedPhraseQueryNode || node is ModifierQueryNode)
        {
            IList<IQueryNode> children = node.GetChildren();
            if (children != null && children.Count > 0)
            {
                foreach (IQueryNode child in children)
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

    protected override IQueryNode PreProcessNode(IQueryNode node)
    {
        return node;
    }

    protected override IList<IQueryNode> SetChildrenOrder(IList<IQueryNode> children)
    {
        return children;
    }
}
